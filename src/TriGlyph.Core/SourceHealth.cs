using System;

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
}