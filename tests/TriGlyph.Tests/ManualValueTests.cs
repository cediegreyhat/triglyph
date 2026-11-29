using System.Globalization;
using TriGlyph.Core;
using Xunit;

namespace TriGlyph.Tests
{
    /// <summary>
    /// The manual textbox used to hand NaN/Infinity straight to the loop - Core
    /// rejected it downstream, so the panel showed nothing and the status line
    /// said "set to NaN". Parsing belongs in Core with an explanation.
    /// </summary>
    public class ManualValueTests
    {
        [Theory]
        [InlineData("45", 45)]
        [InlineData("45.5", 45.5)]
        [InlineData(" 60 ", 60)]
        [InlineData("0", 0)]
        [InlineData("150", 150)]
        public void A_sane_typed_value_is_accepted(string text, double expected)
        {
            Assert.True(TemperatureUnits.TryParseCelsius(text, out double value, out string error));
            Assert.Equal(expected, value);
            Assert.Null(error);
        }

        [Theory]
        [InlineData("NaN")]
        [InlineData("Infinity")]
        [InlineData("-Infinity")]
        [InlineData("abc")]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        [InlineData("45C")]
        public void A_non_number_is_rejected_with_an_explanation(string text)
        {
            Assert.False(TemperatureUnits.TryParseCelsius(text, out _, out string error));
            Assert.False(string.IsNullOrWhiteSpace(error), "rejection must explain itself");
        }

        [Theory]
        [InlineData("-1")]
        [InlineData("151")]
        [InlineData("-0.1")]
        public void An_out_of_panel_range_value_is_rejected_with_an_explanation(string text)
        {
            Assert.False(TemperatureUnits.TryParseCelsius(text, out _, out string error));
            Assert.Contains("0", error);
            Assert.Contains("150", error);
        }

        [Fact]
        public void Error_text_echoes_what_was_typed()
        {
            Assert.False(TemperatureUnits.TryParseCelsius("banana", out _, out string error));
            Assert.Contains("banana", error);
        }
    }
}