using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Threading;
using TriGlyph.App.Interop;
using TriGlyph.App.Sources;
using TriGlyph.App.ViewModels;
using TriGlyph.Core;

namespace TriGlyph.App.Services
{
    /// <summary>
    /// Owns the timer, the device choice and the telemetry loop. Ticks happen on the
    /// dispatcher thread so results can be handed straight to the UI.
    /// </summary>
    public sealed class TelemetryHost
    {
        private AppSettings _settings;
        private readonly ManualTemperatureSource _manual = new ManualTemperatureSource();
        private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
        private readonly System.Threading.Timer _tickTimer;
        private int _tickInFlight;

        private TelemetryLoop _loop;
        private HidPanelWriter _writer;
        private List<ITemperatureSource> _sources;
        private LoopSettingsKey _appliedKey;

        public AppState State { get; } = new AppState();

        /// <summary>
        /// The structured event ring. Recent Activity (State.Log) is the human
        /// skim; this is the machine-readable twin the Log view renders and the
        /// diagnostics bundle serialises.
        /// </summary>
        public DiagnosticsLog Ring { get; } = new DiagnosticsLog();

        // Per-source health, keyed by name and pruned to the configured sources
        // whenever the loop identity changes, so a removed source cannot keep
        // showing a stale health row.
        private readonly SourceHealthTracker _health = new SourceHealthTracker();

        public DeviceMatch Match { get; private set; }
        public List<HidDeviceCandidate> Candidates { get; private set; } = new List<HidDeviceCandidate>();
        public HidReportDescriptor Descriptor { get; private set; }
        public byte[] RawDescriptor { get; private set; }

        public event Action<TelemetryTickResult> Ticked;

        public TelemetryHost(AppSettings settings)
        {
            _settings = settings ?? new AppSettings();
            _tickTimer = new System.Threading.Timer(
                TickCallback, null, Timeout.Infinite, Timeout.Infinite);
        }

        public void Start()
        {
            RefreshDevice();
            EnsureLoopCurrent();

            StartTimer(TimeSpan.Zero, TimeSpan.FromSeconds(_settings.RefreshSeconds));
        }

        public void Stop() => _tickTimer.Change(Timeout.Infinite, Timeout.Infinite);

        /// <summary>Call after settings change: new interval, sources or device.</summary>
        public void Reconfigure()
        {
            StartTimer(TimeSpan.FromSeconds(_settings.RefreshSeconds),
                       TimeSpan.FromSeconds(_settings.RefreshSeconds));
            EnsureLoopCurrent();
        }

        /// <summary>
        /// Replace settings after a disk reload. RefreshDevice is part of this:
        /// a changed PinnedDevicePath has to re-pin, which previously waited for
        /// a manual Rescan.
        /// </summary>
        public void UpdateSettings(AppSettings settings)
        {
            _settings = settings ?? new AppSettings();
            StartTimer(TimeSpan.FromSeconds(_settings.RefreshSeconds),
                       TimeSpan.FromSeconds(_settings.RefreshSeconds));
            RefreshDevice();
            EnsureLoopCurrent();
        }

        /// <summary>
        /// Rebuild the loop only when the loop-relevant identity actually
        /// changed. Rebuilding discards the smoothing window and the
        /// duplicate-suppression state, so a settings change that does not
        /// affect the loop (unit, smoothing mode, refresh rate - all of which a
        /// slider drag fires per event) must not reset it.
        /// </summary>
        private void EnsureLoopCurrent()
        {
            _sources = SourceFactory.Build(_settings, _manual);

            var policy = new TemperaturePolicy(
                _settings.Unit, _settings.Smoothing, _settings.EmaAlpha, TimeSpan.FromSeconds(10));

            string devicePath = Match?.Candidate?.Path;
            // Never auto-write to a structurally matched, unverified device.
            // Pinning the exact path in Settings restores exact-match confidence.
            bool writesEnabled = Match != null && Match.Candidate != null && !Match.RequiresConfirmation;

            var key = new LoopSettingsKey(_sources, _settings.WriteOnlyOnChange, devicePath, writesEnabled);
            if (_appliedKey != null && _appliedKey == key && _loop != null)
            {
                // Same loop identity: swap the policy instead of discarding the
                // loop. The smoothing window necessarily restarts (a new alpha has
                // no history) but the displayed-frame memory survives, so the
                // panel does not re-send an identical frame.
                _loop.SetPolicy(policy);
                return;
            }

            _writer = new HidPanelWriter(devicePath);
            _loop = new TelemetryLoop(_sources, _writer, policy, _settings.WriteOnlyOnChange, writesEnabled);
            _appliedKey = key;

            // A source that is no longer configured must not keep a stale row in
            // the health panel across loop rebuilds.
            _health.Prune(_sources.Select(s => s.Name));
            RefreshSourceHealthView();
        }

        public void RefreshDevice()
        {
            Candidates = HidEnumerator.Enumerate(out List<string> enumerationDiagnostics);

            // Enumeration failures used to be indistinguishable from "no HID
            // present" - a vendor tool holding the panel open looked exactly like
            // an unplugged one. They now name themselves in the log.
            foreach (string line in enumerationDiagnostics)
            {
                State.AppendLog("enumerate: " + line);
                Ring.Add(DateTimeOffset.Now, "enumerate", line);
            }

            RefreshRingView();

            Match = !string.IsNullOrEmpty(_settings.PinnedDevicePath)
                ? PinTo(_settings.PinnedDevicePath)
                : DeviceMatcher.Match(Candidates);

            State.Candidates.Clear();
            foreach (HidDeviceCandidate c in Candidates)
            {
                State.Candidates.Add(c.ToString());
            }

            if (Candidates.Count == 0 && enumerationDiagnostics.Count > 0)
            {
                State.Device = "not detected";
                State.MatchReason = "no interfaces could be read - see Recent Activity for why";
                State.IsConnected = false;
                return;
            }

            if (Match.Candidate == null)
            {
                State.Device = "not detected";
                State.MatchReason = Match.Reason;
                State.IsConnected = false;
            }
            else
            {
                State.Device = $"VID_{Match.Candidate.VendorId:X4}&PID_{Match.Candidate.ProductId:X4} " +
                               $"iface {Match.Candidate.InterfaceNumber}";
                State.MatchReason = Match.RequiresConfirmation
                    ? $"{Match.Confidence}: {Match.Reason} (unconfirmed - pin this device in Settings to enable display writes)"
                    : $"{Match.Confidence}: {Match.Reason}";
                State.IsConnected = true;
                ReadDescriptor();
            }

            // A new match (or the loss of one) changes the writer and whether
            // writes are enabled - recompute now rather than at the next Rescan.
            EnsureLoopCurrent();
        }

        private DeviceMatch PinTo(string path)
        {
            HidDeviceCandidate pinned = Candidates.Find(c => string.Equals(c.Path, path, StringComparison.OrdinalIgnoreCase));
            return pinned != null
                ? new DeviceMatch(pinned, MatchConfidence.Exact, "pinned in settings")
                : DeviceMatcher.Match(Candidates);
        }

        /// <summary>Pull and decode the panel's undocumented report descriptor.</summary>
        public void ReadDescriptor()
        {
            RawDescriptor = null;
            Descriptor = null;
            State.Reports.Clear();

            string path = Match?.Candidate?.Path;
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            if (!HidFeatureChannel.TryOpen(path, out HidFeatureChannel channel, out string error))
            {
                State.AppendLog("descriptor: could not open device - " + error);
                return;
            }

            using (channel)
            {
                if (!channel.TryReadReportDescriptor(out byte[] raw, out error))
                {
                    State.AppendLog("descriptor: " + error);
                    return;
                }

                RawDescriptor = raw;

                if (HidReportDescriptor.TryParse(raw, out HidReportDescriptor parsed, out error))
                {
                    Descriptor = parsed;
                    State.AppendLog($"descriptor: decoded {raw.Length} bytes - {parsed.Reports.Count} report(s)");
                }
                else
                {
                    State.AppendLog("descriptor: could not decode - " + error);
                }
            }

            if (Descriptor != null)
            {
                foreach (HidReportInfo r in Descriptor.Reports)
                {
                    State.Reports.Add(r.ToString());
                }
            }
        }

        public void SetManual(double celsius) => _manual.Set(celsius);

        public void ClearManual() => _manual.Clear();

        /// <summary>Send one arbitrary feature report from the console.</summary>
        public bool TrySendRaw(byte[] payload, out string error)
        {
            error = null;

            string path = Match?.Candidate?.Path;
            if (string.IsNullOrEmpty(path))
            {
                error = "no panel selected";
                return false;
            }

            if (!HidFeatureChannel.TryOpen(path, out HidFeatureChannel channel, out error))
            {
                return false;
            }

            using (channel)
            {
                return channel.TrySetFeature(payload, out error);
            }
        }

        public bool TryReadRaw(byte[] buffer, out string error)
        {
            string path = Match?.Candidate?.Path;
            if (string.IsNullOrEmpty(path))
            {
                error = "no panel selected";
                return false;
            }

            if (!HidFeatureChannel.TryOpen(path, out HidFeatureChannel channel, out error))
            {
                return false;
            }

            using (channel)
            {
                return channel.TryGetFeature(buffer, out error);
            }
        }

        /// <summary>
        /// The one-click descriptor export: the same evidence the env-gated dump
        /// produces, for the panel that is actually connected. Text comes from
        /// the Core formatter, so what the button writes is what the tests pin.
        /// </summary>
        public string BuildDescriptorExport()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("TriGlyph descriptor export ").Append(DateTimeOffset.Now.ToString("u")).Append("\n\n");

            HidDeviceCandidate candidate = Match?.Candidate;
            sb.Append(DescriptorDump.Format(
                candidate?.Path,
                candidate?.Product,
                candidate?.VendorId ?? 0,
                candidate?.ProductId ?? 0,
                RawDescriptor));

            if (Descriptor != null)
            {
                sb.Append("\n-- decoded inventory --\n");
                foreach (HidReportInfo report in Descriptor.Reports)
                {
                    sb.Append(report.ToString()).Append('\n');
                }
            }
            else if (RawDescriptor == null)
            {
                sb.Append("\n(no descriptor read yet - connect the panel and press Re-read)\n");
            }

            return sb.ToString();
        }

        public ReportConsolePolicy ConsolePolicy =>
            new ReportConsolePolicy(_settings.UnsafeWritesArmed);

        /// <summary>
        /// Structured kinds, so the Log view and the bundle can group: a plain
        /// successful tick, a caveat-bearing one, a failed write, and a stale
        /// recovery are different events even when the prose rhymes.
        /// </summary>
        private void RecordTick(TelemetryTickResult result, DateTimeOffset now)
        {
            string kind = !result.Wrote && !string.IsNullOrEmpty(result.Caveat)
                ? "caveat"
                : result.Wrote ? "tick" : result.IsStale ? "stale" : "no-write";

            Ring.Add(DateTimeOffset.Now, kind, result.Message);
            if (!string.IsNullOrEmpty(result.Caveat) && result.Wrote)
            {
                Ring.Add(DateTimeOffset.Now, "caveat", result.Caveat);
            }

            UpdateSourceHealth(result, now);
            RefreshRingView();
        }

        private void UpdateSourceHealth(TelemetryTickResult result, DateTimeOffset now)
        {
            foreach (SourceAttempt attempt in result.Attempts)
            {
                if (attempt.Succeeded)
                {
                    _health.MarkLive(attempt.Name, now, result.Caveat);
                }
                else
                {
                    _health.MarkFailed(attempt.Name, attempt.Detail);
                }
            }

            RefreshSourceHealthView();
        }

        private void RefreshSourceHealthView()
        {
            State.SourceHealth.Clear();
            foreach (string line in _health.DescribeAll())
            {
                State.SourceHealth.Add(line);
            }
        }

        private void RefreshRingView()
        {
            State.Ring.Clear();
            foreach (LogEntry entry in Ring.Recent(200))
            {
                State.Ring.Add(entry.ToString());
            }
        }

        /// <summary>
        /// Start the timer on the given due time / period. The tick itself runs on
        /// a thread-pool thread; only the UI-facing state mutation is marshalled
        /// back to the dispatcher, so a slow HID write cannot freeze the window.
        /// </summary>
        private void StartTimer(TimeSpan dueTime, TimeSpan period)
        {
            _tickTimer.Change(dueTime, period);
        }

        private void TickCallback(object state)
        {
            // A tick must not overlap itself: a slow source would otherwise stack
            // up extra reads. Skip the tick; the next interval catches up.
            if (Interlocked.Exchange(ref _tickInFlight, 1) != 0)
            {
                return;
            }

            try
            {
                TelemetryLoop loop = _loop;
                if (loop == null)
                {
                    return;
                }

                TelemetryTickResult result = loop.Tick(DateTimeOffset.Now);
                _dispatcher.InvokeAsync(() => ApplyTick(result));
            }
            finally
            {
                Interlocked.Exchange(ref _tickInFlight, 0);
            }
        }

        private void ApplyTick(TelemetryTickResult result)
        {
            DateTimeOffset now = DateTimeOffset.Now;

            // Convert in the host, not in the views: State.Display is already in
            // the display unit, Celsius stays raw for colour/threshold logic.
            State.Display = TemperatureUnits.Number(result.Celsius, _settings.Unit);
            State.UnitSuffix = TemperatureUnits.Suffix(_settings.Unit);
            State.Celsius = result.Celsius;
            State.Status = result.Message;
            State.Source = result.SourceName ?? "-";
            State.IsStale = result.IsStale;
            State.Caveat = result.Caveat ?? "";

            // Keep the "Recent Activity" log live on every tick, like the TEMP readout.
            State.AppendLog($"{DateTimeOffset.Now:HH:mm:ss}  {result.Message}");
            RecordTick(result, now);

            Ticked?.Invoke(result);
        }
    }
}