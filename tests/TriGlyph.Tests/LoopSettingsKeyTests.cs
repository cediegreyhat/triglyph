using System.Collections.Generic;
using TriGlyph.Core;
using Xunit;

namespace TriGlyph.Tests
{
    /// <summary>
    /// A rebuild discards the loop's smoothing window and dedup state, so the
    /// key must answer "would this settings change need one?" honestly.
    /// </summary>
    public class LoopSettingsKeyTests
    {
        private static IReadOnlyList<ITemperatureSource> Sources(params string[] names)
        {
            var list = new List<ITemperatureSource>();
            foreach (string name in names)
            {
                list.Add(new Named(name));
            }

            return list;
        }

        private sealed class Named : ITemperatureSource
        {
            public string Name { get; }
            public string Caveat => null;
            public Named(string name) => Name = name;
            public bool TryRead(out double celsius, out string error)
            {
                celsius = 0;
                error = "unused";
                return false;
            }
        }

        [Fact]
        public void An_identical_configuration_is_the_same_key()
        {
            var a = new LoopSettingsKey(Sources("A", "B"), false, @"\\?\hid#panel", true);
            var b = new LoopSettingsKey(Sources("A", "B"), false, @"\\?\hid#panel", true);

            Assert.Equal(a, b);
            Assert.True(a == b);
        }

        [Fact]
        public void A_reordered_priority_needs_a_rebuild()
        {
            var a = new LoopSettingsKey(Sources("A", "B"), false, "p", true);
            var b = new LoopSettingsKey(Sources("B", "A"), false, "p", true);

            Assert.NotEqual(a, b);
        }

        [Fact]
        public void A_write_toggle_needs_a_rebuild()
        {
            var a = new LoopSettingsKey(Sources("A"), false, "p", true);
            var b = new LoopSettingsKey(Sources("A"), true, "p", true);

            Assert.NotEqual(a, b);
        }

        [Fact]
        public void A_new_device_needs_a_rebuild()
        {
            var a = new LoopSettingsKey(Sources("A"), false, "p1", true);
            var b = new LoopSettingsKey(Sources("A"), false, "p2", true);

            Assert.NotEqual(a, b);
        }

        [Fact]
        public void Losing_and_gaining_write_permission_needs_a_rebuild()
        {
            var a = new LoopSettingsKey(Sources("A"), false, "p", true);
            var b = new LoopSettingsKey(Sources("A"), false, "p", false);

            Assert.NotEqual(a, b);
        }

        [Fact]
        public void A_null_source_in_the_list_does_not_explode_the_key()
        {
            var withNull = new List<ITemperatureSource> { new Named("A"), null };

            var key = new LoopSettingsKey(withNull, false, "p", true);

            Assert.Equal(2, key.SourceNames.Count);
        }
    }
}