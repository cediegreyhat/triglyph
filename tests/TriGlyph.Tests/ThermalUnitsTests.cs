using TriGlyph.Core;
using Xunit;

namespace TriGlyph.Tests
{
    /// <summary>
    /// CIM reports several thermal properties in tenths of a Kelvin. Reading
    /// them in raw units used to pass 3081.5 (35 C) straight into Celsius range
    /// checks, where it was rejected as "outside 0-150".
    /// </summary>
    public class ThermalUnitsTests
    {
        [Theory]
        [InlineData(3081.5, 35.0)]     // 35.00 C
        [InlineData(3000.0, 26.85)]     // 26.85 C
        [InlineData(2732.0, 0.05)]      // just above freezing
        [InlineData(2632.0, -9.95)]     // below freezing: rejected by callers, computed honestly
        public void Tenths_of_kelvin_become_celsius(double deciKelvin, double expected)
        {
            Assert.Equal(expected, ThermalUnits.KelvinTenthsToCelsius(deciKelvin), 3);
        }

        [Fact]
        public void A_celsius_tenths_value_is_not_silently_accepted_as_celsius()
        {
            // 350 read as Celsius-tenths (35 C) would pass a naive "raw value
            // looks like degrees" check. Proper conversion destroys it honestly
            // (-238.15 C) so the caller's range check rejects it.
            double c = ThermalUnits.KelvinTenthsToCelsius(350);
            Assert.True(c < 0, $"350 deciK should convert below 0 C, got {c}");
            Assert.False(c >= TemperatureFrame.MinCelsius && c <= TemperatureFrame.MaxCelsius);
        }
    }
}