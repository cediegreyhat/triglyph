using TriGlyph.Core;
using Xunit;

namespace TriGlyph.Tests
{
    public class DescriptorDumpTests
    {
        private static readonly byte[] PanelLike =
        {
            0x06, 0x00, 0xFF,
            0x09, 0x01,
            0xA1, 0x01,
            0x85, 0x07,
            0x06, 0x00, 0xFF,
            0x09, 0x01,
            0x75, 0x08,
            0x95, 0x3F,
            0xB1, 0x02,
            0xC0
        };

        [Theory]
        [InlineData("", false)]
        [InlineData("0", false)]
        [InlineData("off", false)]
        [InlineData("OFF", false)]
        [InlineData("   ", false)]
        [InlineData("1", true)]
        [InlineData("true", true)]
        [InlineData("yes", true)]
        public void The_env_gate_means_what_it_says(string value, bool expected)
        {
            Assert.Equal(expected, DescriptorDump.Requested(value));
        }

        [Fact]
        public void Requested_reads_the_real_environment_when_not_told_a_value()
        {
            string original = System.Environment.GetEnvironmentVariable(DescriptorDump.EnvironmentVariable);
            try
            {
                System.Environment.SetEnvironmentVariable(DescriptorDump.EnvironmentVariable, "1");
                Assert.True(DescriptorDump.Requested());

                System.Environment.SetEnvironmentVariable(DescriptorDump.EnvironmentVariable, "0");
                Assert.False(DescriptorDump.Requested());
            }
            finally
            {
                System.Environment.SetEnvironmentVariable(DescriptorDump.EnvironmentVariable, original);
            }
        }

        [Fact]
        public void Hex_renders_sixteen_bytes_per_line()
        {
            string hex = DescriptorDump.Hex(new byte[] { 0x06, 0x00, 0xFF, 0x09, 0x01, 0xA1 });

            Assert.Equal("06 00 ff 09 01 a1", hex);
        }

        [Fact]
        public void Hex_wraps_at_sixteen_bytes()
        {
            var bytes = new byte[17];
            string hex = DescriptorDump.Hex(bytes);

            Assert.Contains("\n", hex);
            string[] lines = hex.Split('\n');
            Assert.Equal(47, lines[0].Trim().Length);   // 16 bytes, 3 chars each minus the last space
            Assert.Equal("00", lines[1].Trim());        // the seventeenth
        }

        [Fact]
        public void Format_includes_identity_the_raw_bytes_and_the_decoded_summary()
        {
            string text = DescriptorDump.Format(@"\\?\hid#vid_0416&pid_5304", "AZ DELTA", 0x0416, 0x5304, PanelLike);

            Assert.Contains("vid: 0416", text);
            Assert.Contains("pid: 5304", text);
            Assert.Contains("85 07", text);
            Assert.Contains("Feature", text);   // decoded summary
            Assert.Contains("21 bytes", text);
        }

        [Fact]
        public void A_descriptor_the_parser_cannot_read_is_reported_as_a_failure()
        {
            // UsagePage claims 2 data bytes, only 1 present.
            string text = DescriptorDump.Format("path", "weird", 1, 2, new byte[] { 0x06, 0x00 });

            Assert.Contains("PARSE FAILED", text);
            Assert.Contains("06 00", text);   // raw bytes still shown
        }

        [Fact]
        public void FormatSummary_renders_the_caps_surface_user_mode_can_see()
        {
            string text = DescriptorDump.FormatSummary(
                "path", "ME6S", 0x0c76, 0x9688,
                usagePage: 0xFF00, usage: 0x01,
                inputReportLength: 64, outputReportLength: 0, featureReportLength: 64,
                linkCollections: 1, reportDescriptor: null);

            Assert.Contains("vid: 0c76", text);
            Assert.Contains("pid: 9688", text);
            Assert.Contains("usage page: 0xff00", text);
            Assert.Contains("usage: 0x0001", text);
            Assert.Contains("report lengths: input 64  output 0  feature 64", text);
            Assert.Contains("link collections: 1", text);
            // No raw descriptor means no fabricated one.
            Assert.DoesNotContain("report descriptor:", text);
        }

        [Fact]
        public void FormatSummary_includes_the_descriptor_when_one_is_supplied()
        {
            string text = DescriptorDump.FormatSummary(
                "path", "panel", 0x1a2c, 0x4184,
                0xFF00, 0x01, 0, 0, 64, 1, PanelLike);

            Assert.Contains("report descriptor: 21 bytes", text);
            Assert.Contains("Feature", text);
        }

        [Fact]
        public void A_missing_descriptor_is_stated_not_crashed_on()
        {
            string text = DescriptorDump.Format("path", null, 0, 0, null);

            Assert.Contains("report descriptor: none reported", text);
        }
    }
}