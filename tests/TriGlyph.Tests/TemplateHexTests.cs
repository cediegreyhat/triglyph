using System;
using TriGlyph.Core;
using Xunit;

namespace TriGlyph.Tests
{
    /// <summary>
    /// The raw-report console's default payload used to be a 6-byte stub that
    /// report 7 refuses, so the first Send always failed. The default is now the
    /// Core template - and the console policy must agree it is a legal write.
    /// </summary>
    public class TemplateHexTests
    {
        [Fact]
        public void The_report_7_template_is_the_full_64_byte_frame()
        {
            string hex = TemperatureFrame.TemplateHex(7, 64);

            string[] parts = hex.Split(' ');
            Assert.Equal(64, parts.Length);
            Assert.Equal("07", parts[0]);        // report id leads
            Assert.Equal("FF", parts[1]);
            Assert.Equal("FF", parts[2]);
            Assert.Equal("00", parts[3]);        // 45 C -> hundreds 0
            Assert.Equal("04", parts[4]);        //                tens 4
            Assert.Equal("05", parts[5]);        //                ones 5
            Assert.Equal("00", parts[63]);       // padded tail
        }

        [Fact]
        public void The_template_is_a_write_the_console_policy_allows()
        {
            var info = HidReportDescriptor.Parse(new byte[]
            {
                0x06, 0x00, 0xFF, 0x09, 0x01, 0xA1, 0x01,
                0x85, 0x07,
                0x06, 0x00, 0xFF, 0x09, 0x01,
                0x75, 0x08, 0x95, 0x3F, 0xB1, 0x02,
                0xC0
            }).Find(7, HidReportKind.Feature);

            var policy = new ReportConsolePolicy(unsafeWritesArmed: false);
            var decision = policy.EvaluateWrite(info, TemperatureFrame.FromCelsius(45.0).Bytes);

            Assert.True(decision.Allowed, decision.Reason);
        }

        [Fact]
        public void An_absurd_transfer_length_is_refused_rather_than_padded()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => TemperatureFrame.TemplateHex(7, 4));
            Assert.Throws<ArgumentOutOfRangeException>(() => TemperatureFrame.TemplateHex(7, 65));
        }
    }
}