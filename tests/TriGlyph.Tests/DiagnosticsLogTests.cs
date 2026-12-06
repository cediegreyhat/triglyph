using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TriGlyph.Core;
using Xunit;

namespace TriGlyph.Tests
{
    public class DiagnosticsLogTests
    {
        private static readonly DateTimeOffset T0 = DateTimeOffset.UnixEpoch.AddHours(6);

        [Fact]
        public void Records_events_newest_first()
        {
            var log = new DiagnosticsLog();

            log.Add(T0, "tick", "45C written from ACPI");
            log.Add(T0.AddSeconds(1), "caveat", "board not core");

            var recent = log.Recent(10);
            Assert.Equal(2, recent.Count);
            Assert.Equal("caveat", recent[0].Kind);
            Assert.Equal("board not core", recent[0].Message);
        }

        [Fact]
        public void The_ring_discards_the_oldest_when_full()
        {
            var log = new DiagnosticsLog(3);

            for (int i = 0; i < 10; i++)
            {
                log.Add(T0.AddSeconds(i), "tick", "event " + i);
            }

            Assert.Equal(3, log.Count);
            var recent = log.Recent(10);
            Assert.Equal("event 9", recent[0].Message);
            Assert.Equal("event 7", recent[2].Message);
        }

        [Fact]
        public void A_tiny_capacity_is_upgraded_rather_than_accepted()
        {
            var log = new DiagnosticsLog(0);

            log.Add(T0, "tick", "kept");

            Assert.Equal(1, log.Count);
            Assert.Equal("kept", log.Recent(5)[0].Message);
        }

        [Fact]
        public void Recent_asks_for_fewer_than_recorded()
        {
            var log = new DiagnosticsLog();
            for (int i = 0; i < 5; i++)
            {
                log.Add(T0.AddSeconds(i), "tick", "e" + i);
            }

            var two = log.Recent(2);

            Assert.Equal(2, two.Count);
            Assert.Equal("e4", two[0].Message);
        }

        [Fact]
        public void The_bundle_carries_version_device_settings_and_events()
        {
            var log = new DiagnosticsLog();
            log.Add(T0, "tick", "45C written from ACPI");
            log.Add(T0.AddSeconds(1), "caveat", "board not core");

            string bundle = log.RenderBundle(
                "0.2.0", "VID_1A2C&PID_4184 iface 1",
                new List<string> { "Theme=glass", "RefreshSeconds=1.0" });

            Assert.Contains("version: 0.2.0", bundle);
            Assert.Contains("VID_1A2C&PID_4184", bundle);
            Assert.Contains("Theme=glass", bundle);
            Assert.Contains("board not core", bundle);
            Assert.Contains("2 recorded", bundle);
        }

        [Fact]
        public void A_secret_shaped_settings_line_is_redacted_not_printed()
        {
            var log = new DiagnosticsLog();

            string bundle = log.RenderBundle("0.2.0", "none", new List<string>
            {
                "Theme=glass",
                "TelemetryToken=abc123"
            });

            Assert.Contains("TelemetryToken= <redacted>", bundle);
            Assert.DoesNotContain("abc123", bundle);
            Assert.Contains("Theme=glass", bundle);
        }

        [Theory]
        [InlineData("ApiKey=xyz", true)]
        [InlineData("password=hunter2", true)]
        [InlineData("Theme=glass", false)]
        [InlineData("", false)]
        public void Secret_detection_is_conservative(string line, bool expected)
        {
            Assert.Equal(expected, DiagnosticsLog.LooksSecret(line));
        }

        [Fact]
        public void The_entry_line_is_scannable()
        {
            var entry = new LogEntry(T0, "tick", "45C written");

            Assert.Contains("tick", entry.ToString());
            Assert.Contains("45C written", entry.ToString());
        }

        [Fact]
        public void The_bundle_reports_the_same_ring_it_renders()
        {
            var log = new DiagnosticsLog(5);
            for (int i = 0; i < 8; i++)
            {
                log.Add(T0.AddSeconds(i), "tick", "e" + i);
            }

            string bundle = log.RenderBundle("0.2.0", "none", null);

            Assert.Contains("5 recorded", bundle);
            Assert.Contains("e7", bundle);
            Assert.DoesNotContain("e2\n", bundle);
        }

        [Fact]
        public void Concurrent_adds_never_corrupt_the_ring()
        {
            var log = new DiagnosticsLog(50);

            Parallel.For(0, 200, i =>
            {
                log.Add(T0.AddMilliseconds(i), "tick", "e" + i);
            });

            Assert.Equal(50, log.Count);
            Assert.Equal(50, log.Recent(int.MaxValue).Count);
        }
    }
}