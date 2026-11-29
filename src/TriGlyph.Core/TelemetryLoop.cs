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

    /// <summary>What happened when the loop asked one source for a reading.</summary>
    public readonly struct SourceAttempt
    {
        public string Name { get; }
        public bool Succeeded { get; }

        /// <summary>Why it failed, or why a successful reading was rejected.</summary>
        public string Detail { get; }

        public SourceAttempt(string name, bool succeeded, string detail)
        {
            Name = name ?? "";
            Succeeded = succeeded;
            Detail = detail ?? "";
        }
    }

    public sealed class TelemetryTickResult
        {
            public bool Wrote { get; }
            public double? Celsius { get; }
            public string SourceName { get; }
            public string Message { get; }

            /// <summary>True when nothing trustworthy is currently on the panel.</summary>
            public bool IsStale { get; }

            /// <summary>
            /// Every source the loop asked this tick, in priority order, with what
            /// became of each. Failover becomes visible instead of inferred: the
            /// panel shows one number, the user can see which source produced it
            /// and which ones fell over on the way.
            /// </summary>
            public IReadOnlyList<SourceAttempt> Attempts { get; }

            /// <summary>The chosen source's caveat, if it has one. Null when clean.</summary>
            public string Caveat { get; }

            public TelemetryTickResult(
                bool wrote,
                double? celsius,
                string sourceName,
                string message,
                bool isStale,
                string caveat = null,
                IReadOnlyList<SourceAttempt> attempts = null)
            {
                Wrote = wrote;
                Celsius = celsius;
                SourceName = sourceName;
                Message = message;
                IsStale = isStale;
                Caveat = caveat;
                Attempts = attempts ?? (IReadOnlyList<SourceAttempt>)Array.Empty<SourceAttempt>();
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
            var attempts = new List<SourceAttempt>();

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
                                    attempts.Add(new SourceAttempt(source.Name, true, null));
                                    break;
                                }

                    string rejected = $"reading {celsius}C is not finite or outside the panel range; ignored";
                    lastError = $"{source.Name}: {rejected}";
                    attempts.Add(new SourceAttempt(source.Name, false, rejected));
                    celsius = 0;
                    continue;
                }

                lastError = $"{source.Name}: {error}";
                attempts.Add(new SourceAttempt(source.Name, false, error));
                celsius = 0;
            }

            if (chosenSource == null)
            {
                return new TelemetryTickResult(
                    false, null, null,
                    "no temperature source available (" + lastError + ")",
                    IsStaleNow(now), null, attempts);
            }

            double smoothed = _policy.Push(celsius);

            if (!TemperatureFrame.TryFromCelsius(smoothed, out TemperatureFrame frame))
            {
                return new TelemetryTickResult(
                    false, null, chosenSource,
                    $"reading {smoothed:0.#}C from {chosenSource} is outside the panel's " +
                    $"{TemperatureFrame.MinCelsius}-{TemperatureFrame.MaxCelsius}C range; not written",
                    IsStaleNow(now), chosenCaveat, attempts);
            }

            if (!_writesEnabled)
            {
                return new TelemetryTickResult(
                    false, frame.Celsius, chosenSource,
                    $"read {frame.Celsius}C from {chosenSource}; display write disabled until the device is confirmed",
                    IsStaleNow(now), chosenCaveat, attempts);
            }

            if (_writeOnlyOnChange && _hasDisplayed && _displayedCelsius == frame.Celsius)
            {
                // A valid, unchanged reading is still a fresh reading.
                _lastGoodReadingAt = now;
                return new TelemetryTickResult(
                    false, frame.Celsius, chosenSource,
                    $"panel already shows {frame.Celsius}C; unchanged",
                    IsStaleNow(now), chosenCaveat, attempts);
            }

            if (!_writer.TryWrite(frame, out string writeError))
            {
                return new TelemetryTickResult(
                    false, null, chosenSource,
                    "panel write failed: " + writeError,
                    IsStaleNow(now), chosenCaveat, attempts);
            }

            _hasDisplayed = true;
            _displayedCelsius = frame.Celsius;
            _lastGoodReadingAt = now;

            return new TelemetryTickResult(
                true, frame.Celsius, chosenSource,
                $"{frame.Celsius}C written from {chosenSource}",
                false, chosenCaveat, attempts);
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