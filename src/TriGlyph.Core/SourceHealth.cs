using System;
using System.Collections.Generic;

namespace TriGlyph.Core
{
    /// <summary>
    /// One source's rolling health. The loop reports every attempt; this records
    /// what became of it, so the settings panel can show which source is live,
    /// which fell over, when it last succeeded, and any caveat it carries -
    /// instead of leaving the user to infer failover from a single number.
    /// </summary>
    public sealed class SourceHealth
    {
        public string Name { get; }
        public bool IsLive { get; private set; }
        public string LastError { get; private set; }
        public string Caveat { get; private set; }
        public DateTimeOffset? LastSuccessAt { get; private set; }

        public SourceHealth(string name)
        {
            Name = name ?? "";
        }

        public void MarkLive(DateTimeOffset at, string caveat)
        {
            IsLive = true;
            LastSuccessAt = at;
            Caveat = caveat;
            LastError = null;
        }

        public void MarkFailed(string detail)
        {
            IsLive = false;
            LastError = detail;
            Caveat = null;
        }

        public string Describe() =>
            $"{Name,-18} {(IsLive ? "live" : "failed"),-7} " +
            $"{(LastSuccessAt.HasValue ? LastSuccessAt.Value.ToString("HH:mm:ss") : "--:--:--")}" +
            $"{(string.IsNullOrEmpty(Caveat) ? "" : "  (" + Caveat + ")")}" +
            $"{(string.IsNullOrEmpty(LastError) ? "" : "  " + LastError)}";
    }

    /// <summary>
    /// Bounded, ordered health tracker for the configured temperature sources.
    /// Lives in Core so the pruning rule (a source removed from the priority
    /// list must not keep showing a stale health row) is testable without WPF.
    /// </summary>
    public sealed class SourceHealthTracker
    {
        private readonly object _gate = new object();
        private readonly List<SourceHealth> _items = new List<SourceHealth>();

        public SourceHealth MarkLive(string name, DateTimeOffset at, string caveat)
        {
            SourceHealth health = GetOrAdd(name);
            health.MarkLive(at, caveat);
            return health;
        }

        public SourceHealth MarkFailed(string name, string detail)
        {
            SourceHealth health = GetOrAdd(name);
            health.MarkFailed(detail);
            return health;
        }

        /// <summary>
        /// Drop entries whose source is no longer configured. Returns the names
        /// removed, in insertion order, for logging in tests.
        /// </summary>
        public IReadOnlyList<string> Prune(IEnumerable<string> keepNames)
        {
            var keep = new HashSet<string>(
                keepNames ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);

            lock (_gate)
            {
                var removed = new List<string>();
                for (int i = _items.Count - 1; i >= 0; i--)
                {
                    if (!keep.Contains(_items[i].Name))
                    {
                        removed.Add(_items[i].Name);
                        _items.RemoveAt(i);
                    }
                }

                removed.Reverse();
                return removed;
            }
        }

        /// <summary>Snapshot of the current rows, in insertion order.</summary>
        public IReadOnlyList<SourceHealth> Snapshot()
        {
            lock (_gate)
            {
                return new List<SourceHealth>(_items);
            }
        }

        public IReadOnlyList<string> DescribeAll()
        {
            lock (_gate)
            {
                var lines = new List<string>(_items.Count);
                foreach (SourceHealth item in _items)
                {
                    lines.Add(item.Describe());
                }
                return lines;
            }
        }

        private SourceHealth GetOrAdd(string name)
        {
            lock (_gate)
            {
                string key = name ?? "";
                foreach (SourceHealth item in _items)
                {
                    if (string.Equals(item.Name, key, StringComparison.OrdinalIgnoreCase))
                    {
                        return item;
                    }
                }

                var created = new SourceHealth(key);
                _items.Add(created);
                return created;
            }
        }
    }
}
