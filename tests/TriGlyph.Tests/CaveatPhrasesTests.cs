using TriGlyph.Core;
using Xunit;

namespace TriGlyph.Tests
{
    public class CaveatPhrasesTests
    {
        [Fact]
        public void No_caveat_stays_absent()
        {
            Assert.Null(CaveatPhrases.Shorten(null));
            Assert.Null(CaveatPhrases.Shorten(""));
            Assert.Null(CaveatPhrases.Shorten("   "));
        }

        [Theory]
        [InlineData("ACPI thermal zone usually measures the motherboard, not the CPU core")]
        [InlineData("Win32_TemperatureProbe usually measures the board, not the CPU core")]
        public void Board_not_core_caveats_survive_the_tooltip_budget(string caveat)
        {
            Assert.Equal("board not core", CaveatPhrases.Shorten(caveat));
        }

        [Fact]
        public void Hottest_sensor_caveat_compacts()
        {
            Assert.Equal("hottest sensor",
                CaveatPhrases.Shorten("no CPU-labelled sensor found; using the hottest AIDA64 temperature"));
        }

        [Fact]
        public void An_unknown_caveat_is_kept_short_rather_than_dropped()
        {
            string shortish = CaveatPhrases.Shorten("reading via a strange new path");
            Assert.Equal("reading via a strange n…", shortish);
            Assert.True(shortish.Length <= 24);
        }
    }
}