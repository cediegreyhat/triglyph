using TriGlyph.Core;
using Xunit;

namespace TriGlyph.Tests
{
    /// <summary>
    /// Window geometry is persisted settings like any other - which means a
    /// hand-edited or monitor-removed file can hold nonsense. Normalize must
    /// make the impossible unset rather than let WPF choke on it at startup.
    /// </summary>
    public class WindowGeometryTests
    {
        [Fact]
        public void Zero_geometry_means_unset()
        {
            var s = new AppSettings { WindowWidth = 0, WindowHeight = 0 };
            s.Normalize();

            Assert.Equal(0, s.WindowWidth);
            Assert.Equal(0, s.WindowHeight);
        }

        [Fact]
        public void A_sane_geometry_survives_normalize()
        {
            var s = new AppSettings { WindowWidth = 1280, WindowHeight = 800 };
            s.Normalize();

            Assert.Equal(1280, s.WindowWidth);
            Assert.Equal(800, s.WindowHeight);
        }

        [Theory]
        [InlineData(100)]                       // below any usable minimum
        [InlineData(50)]
        [InlineData(-1)]
        [InlineData(100000)]                     // beyond any real monitor
        public void An_impossible_width_is_reset_to_unset(double width)
        {
            var s = new AppSettings { WindowWidth = width };
            s.Normalize();

            Assert.Equal(0, s.WindowWidth);
        }

        [Theory]
        [InlineData(80)]
        [InlineData(-4)]
        [InlineData(99999)]
        public void An_impossible_height_is_reset_to_unset(double height)
        {
            var s = new AppSettings { WindowHeight = height };
            s.Normalize();

            Assert.Equal(0, s.WindowHeight);
        }

        [Fact]
        public void NaN_geometry_is_reset_to_unset()
        {
            var s = new AppSettings { WindowWidth = double.NaN, WindowHeight = double.NaN };
            s.Normalize();

            Assert.Equal(0, s.WindowWidth);
            Assert.Equal(0, s.WindowHeight);
        }

        [Fact]
        public void Round_trips_through_json()
        {
            var s = new AppSettings { WindowWidth = 1440, WindowHeight = 900, WindowMaximized = true };

            string json = SettingsStore.ToJson(s);
            var loaded = SettingsStore.FromJson(json);

            Assert.Equal(1440, loaded.WindowWidth);
            Assert.Equal(900, loaded.WindowHeight);
            Assert.True(loaded.WindowMaximized);
        }

        [Fact]
        public void A_settings_file_without_geometry_keys_still_loads()
        {
            var loaded = SettingsStore.FromJson(@"{ ""Theme"": ""neon"" }");

            Assert.Equal(0, loaded.WindowWidth);
            Assert.False(loaded.WindowMaximized);
        }
    }
}