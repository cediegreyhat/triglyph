using System;
using System.Collections.Generic;

namespace TriGlyph.Core
{
    /// <summary>A place CPU temperature can be read from.</summary>
    public interface ITemperatureSource
        {
            string Name { get; }

            /// <summary>Read Celsius. Returns false with a reason rather than inventing a value.</summary>
            bool TryRead(out double celsius, out string error);

            /// <summary>
            /// Set when this source can read, but honestly less well than it looks:
            /// the ACPI zone measures the board, not the core. Null when nothing is
            /// wrong. Reaches the UI so a board number is never mistaken for a core
            /// number.
            /// </summary>
            string Caveat { get; }
        }

    /// <summary>The panel, from the loop's point of view.</summary>
    public interface IPanelWriter
    {
        bool TryWrite(TemperatureFrame frame, out string error);
    }

    public sealed class TelemetryTickResult
        {
            public bool Wrote { get; }
            public double? Celsius { get; }
            public string SourceName { get; }
            public string Message { get; }

            /// <summary>True when nothing trustworthy is currently on the panel.</summary>
            public bool IsStale { get; }

            /// <summary>The chosen source's caveat, if it has one. Null when clean.</summary>
            public string Caveat { get; }

            public TelemetryTickResult(bool wrote, double? celsius, string sourceName, string message, bool isStale, string caveat = null)
            {
                Wrote = wrote;
                Celsius = celsius;
                SourceName = sourceName;
                Message = message;
                IsStale = isStale;
                Caveat = caveat;
            }
        }

    /// <summary>
    /// One iteration of the read -> smooth -> encode -> write pipeline.
    ///
    /// Deliberately lives here rather than in the WPF layer: it is the part with real
    /// behaviour (failover, range rejection, staleness) and it can only be tested if it
    /// does not depend on Windows. The app supplies real adapters; tests supply fakes.
    /// </summary>
    public sealed class TelemetryLoop
    {
        private readonly IReadOnlyList<ITemperatureSource> _sources;
        private readonly IPanelWriter _writer;
        private TemperaturePolicy _policy;   // swappable via SetPolicy
        private readonly bool _writeOnlyOnChange;
        private readonly bool _writesEnabled;

        private bool _hasDisplayed;
        private int _displayedCelsius;
        private DateTimeOffset _lastGoodReadingAt;

        public TelemetryLoop(
            IReadOnlyList<ITemperatureSource> sources,
            IPanelWriter writer,
            TemperaturePolicy policy,
            bool writeOnlyOnChange = false,
            bool writesEnabled = true)
        {
            _sources = sources ?? (IReadOnlyList<ITemperatureSource>)new ITemperatureSource[0];
            _writer = writer ?? throw new ArgumentNullException(nameof(writer));
            _policy = policy ?? throw new ArgumentNullException(nameof(policy));
            _writeOnlyOnChange = writeOnlyOnChange;
            _writesEnabled = writesEnabled;
        }

        public TelemetryTickResult Tick(DateTimeOffset now)
        {
            double celsius = 0;
                        string chosenSource = null;
                        string chosenCaveat = null;
                        string lastError = "no sources configured";

                        foreach (ITemperatureSource source in _sources)
                        {
                            if (source == null)
                            {
                                continue;
                            }

                            if (source.TryRead(out celsius, out string error))
                            {
                                // Reject bad readings BEFORE they enter smoothing: a NaN would
                                // throw out of Tick, and an extreme value would poison the EMA
                                // and hide a healthy lower-priority source.
                                if (double.IsFinite(celsius) &&
                                    celsius >= TemperatureFrame.MinCelsius &&
                                    celsius <= TemperatureFrame.MaxCelsius)
                                {
                                    chosenSource = source.Name;
                                    chosenCaveat = source.Caveat;
                                    break;
                                }

                    lastError = $"{source.Name}: reading {celsius}C is not finite or outside the panel range; ignored";
                    celsius = 0;
                    continue;
                }

                lastError = $"{source.Name}: {error}";
                celsius = 0;
            }

            if (chosenSource == null)
            {
                return new TelemetryTickResult(
                    false, null, null,
                    "no temperature source available (" + lastError + ")",
                    IsStaleNow(now), chosenCaveat);
            }

            double smoothed = _policy.Push(celsius);

            if (!TemperatureFrame.TryFromCelsius(smoothed, out TemperatureFrame frame))
            {
                return new TelemetryTickResult(
                    false, null, chosenSource,
                    $"reading {smoothed:0.#}C from {chosenSource} is outside the panel's " +
                    $"{TemperatureFrame.MinCelsius}-{TemperatureFrame.MaxCelsius}C range; not written",
                    IsStaleNow(now), chosenCaveat);
            }

            if (!_writesEnabled)
            {
                return new TelemetryTickResult(
                    false, frame.Celsius, chosenSource,
                    $"read {frame.Celsius}C from {chosenSource}; display write disabled until the device is confirmed",
                    IsStaleNow(now), chosenCaveat);
            }

            if (_writeOnlyOnChange && _hasDisplayed && _displayedCelsius == frame.Celsius)
            {
                // A valid, unchanged reading is still a fresh reading.
                _lastGoodReadingAt = now;
                return new TelemetryTickResult(
                    false, frame.Celsius, chosenSource,
                    $"panel already shows {frame.Celsius}C; unchanged",
                    IsStaleNow(now), chosenCaveat);
            }

            if (!_writer.TryWrite(frame, out string writeError))
            {
                return new TelemetryTickResult(
                    false, null, chosenSource,
                    "panel write failed: " + writeError,
                    IsStaleNow(now), chosenCaveat);
            }

            _hasDisplayed = true;
            _displayedCelsius = frame.Celsius;
            _lastGoodReadingAt = now;

            return new TelemetryTickResult(
                true, frame.Celsius, chosenSource,
                $"{frame.Celsius}C written from {chosenSource}",
                false, chosenCaveat);
        }

        /// <summary>
        /// Swap the policy without rebuilding. The loop-relevant identity (sources,
        /// write mode, device) did not change - only how readings are smoothed or
        /// interpreted. Smoothing state necessarily restarts (a new alpha or mode
        /// has no history); the duplicate-suppression memory and the freshness
        /// clock survive, so the panel does not re-send an identical frame or
        /// cry stale because a slider moved.
        /// </summary>
        public void SetPolicy(TemperaturePolicy policy)
        {
            _policy = policy ?? throw new ArgumentNullException(nameof(policy));
            _policy.Reset();
        }

        public void Reset()
        {
            _hasDisplayed = false;
            _displayedCelsius = 0;
            _lastGoodReadingAt = default;
            _policy.Reset();
        }

        private bool IsStaleNow(DateTimeOffset now)
        {
            if (!_hasDisplayed)
            {
                return true;
            }

            return _policy.IsStale(_lastGoodReadingAt, now);
        }
    }
}