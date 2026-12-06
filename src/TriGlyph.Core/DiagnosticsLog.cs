using System;
using System.Collections.Generic;
using System.Text;

namespace TriGlyph.Core
{
    /// <summary>One recorded event: a timestamp, a kind, and prose.</summary>
    public readonly struct LogEntry
    {
        public DateTimeOffset When { get; }
        public string Kind { get; }
        public string Message { get; }

        public LogEntry(DateTimeOffset when, string kind, string message)
        {
            When = when;
            Kind = kind ?? "";
            Message = message ?? "";
        }

        public override string ToString() =>
            $"{When:HH:mm:ss}  {Kind,-9} {Message}";
    }

    /// <summary>
    /// A bounded ring of structured events: ticks, failovers, caveats, write
    /// failures, device decisions. Core owns it so the ring and the diagnostics
    /// bundle it renders are testable without a UI; the Log view is a thin
    /// renderer and the bundle button is a pure call.
    /// </summary>
    public sealed class DiagnosticsLog
    {
        private readonly List<LogEntry> _entries = new List<LogEntry>();
        private readonly object _gate = new object();

        public int Capacity { get; }
        public int Count
        {
            get
            {
                lock (_gate)
                {
                    return _entries.Count;
                }
            }
        }

        public DiagnosticsLog(int capacity = 500)
        {
            Capacity = capacity < 1 ? 1 : capacity;
        }

        public void Add(DateTimeOffset when, string kind, string message)
        {
            lock (_gate)
            {
                _entries.Add(new LogEntry(when, kind, message));
                while (_entries.Count > Capacity)
                {
                    _entries.RemoveAt(0);
                }
            }
        }

        /// <summary>Newest first, bounded - the shape a log view renders.</summary>
        public IReadOnlyList<LogEntry> Recent(int max)
        {
            lock (_gate)
            {
                int take = max < 0 ? 0 : max;
                int start = _entries.Count - take;
                if (start < 0)
                {
                    start = 0;
                    take = _entries.Count;
                }

                var slice = _entries.GetRange(start, take);
                slice.Reverse();
                return slice;
            }
        }

        /// <summary>
        /// The copy-paste bundle: everything an issue-filer needs, in the same
        /// shape as crash.log plus recent events and the current settings with
        /// secret-shaped keys stripped. Settings are passed as pre-formatted
        /// lines by the caller - Core does not know the settings type.
        /// </summary>
        public string RenderBundle(
            string appVersion,
            string deviceSummary,
            IReadOnlyList<string> settingsLines)
        {
            var sb = new StringBuilder();
            sb.Append("TriGlyph diagnostics bundle\n");
            sb.Append("version: ").Append(appVersion ?? "?").Append('\n');
            sb.Append("generated: ").Append(DateTimeOffset.Now.ToString("u")).Append('\n');
            sb.Append("device: ").Append(deviceSummary ?? "unknown").Append('\n');

            sb.Append("\n-- settings --\n");
            if (settingsLines == null || settingsLines.Count == 0)
            {
                sb.Append("(none)\n");
            }
            else
            {
                foreach (string line in settingsLines)
                {
                    if (LooksSecret(line))
                    {
                        int at = line.IndexOf('=');
                        sb.Append(at > 0 ? line.Substring(0, at + 1) + " <redacted>\n" : "<redacted>\n");
                        continue;
                    }

                    sb.Append(line).Append('\n');
                }
            }

            // Snapshot under the lock once, then render from the copy: the
            // header count and the rows below it must describe the same ring.
            IReadOnlyList<LogEntry> recent = Recent(int.MaxValue);
            sb.Append("\n-- recent events (newest first, ")
              .Append(recent.Count).Append(" recorded) --\n");
            foreach (LogEntry entry in recent)
            {
                sb.Append(entry.ToString()).Append('\n');
            }

            return sb.ToString();
        }

        /// <summary>
        /// A line that looks like it carries a secret. The current settings type
        /// has none, but a future one might, and a diagnostics bundle is the
        /// easiest thing in the world to paste into a public issue.
        /// </summary>
        public static bool LooksSecret(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return false;
            }

            string lower = line.ToLowerInvariant();
            return lower.Contains("token") || lower.Contains("password")
                || lower.Contains("secret") || lower.Contains("apikey")
                || lower.Contains("credential");
        }
    }
}