using System;
using System.Collections.Generic;
using System.Linq;

namespace TriGlyph.Core
{
    /// <summary>
    /// The identity of a telemetry-loop configuration. Rebuilding the loop
    /// discards its smoothing window and duplicate-suppression state, so the host
    /// must know when a rebuild is genuinely required - and when a settings
    /// change (unit, smoothing mode, refresh rate) is none of the loop's
    /// business.
    /// </summary>
    public sealed class LoopSettingsKey : IEquatable<LoopSettingsKey>
    {
        public IReadOnlyList<string> SourceNames { get; }
        public bool WriteOnlyOnChange { get; }
        public string DevicePath { get; }
        public bool WritesEnabled { get; }

        public LoopSettingsKey(
            IReadOnlyList<ITemperatureSource> sources,
            bool writeOnlyOnChange,
            string devicePath,
            bool writesEnabled)
        {
            SourceNames = sources?.Select(s => s?.Name ?? "").ToList()
                          ?? new List<string>();
            WriteOnlyOnChange = writeOnlyOnChange;
            DevicePath = devicePath ?? "";
            WritesEnabled = writesEnabled;
        }

        public bool Equals(LoopSettingsKey other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;

            return WriteOnlyOnChange == other.WriteOnlyOnChange
                   && WritesEnabled == other.WritesEnabled
                   && string.Equals(DevicePath, other.DevicePath, StringComparison.Ordinal)
                   && SourceNames.SequenceEqual(other.SourceNames, StringComparer.Ordinal);
        }

        public override bool Equals(object obj) => Equals(obj as LoopSettingsKey);

        public static bool operator ==(LoopSettingsKey left, LoopSettingsKey right) =>
            left is null ? right is null : left.Equals(right);

        public static bool operator !=(LoopSettingsKey left, LoopSettingsKey right) => !(left == right);

        public override int GetHashCode()
        {
            int hash = 17;
            foreach (string name in SourceNames)
            {
                hash = hash * 31 + (name == null ? 0 : StringComparer.Ordinal.GetHashCode(name));
            }

            hash = hash * 31 + WriteOnlyOnChange.GetHashCode();
            hash = hash * 31 + WritesEnabled.GetHashCode();
            hash = hash * 31 + StringComparer.Ordinal.GetHashCode(DevicePath);
            return hash;
        }
    }
}