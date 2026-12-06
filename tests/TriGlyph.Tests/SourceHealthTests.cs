using System;
using System.Linq;
using TriGlyph.Core;
using Xunit;

namespace TriGlyph.Tests
{
    public class SourceHealthTests
    {
        private static readonly DateTimeOffset T0 = DateTimeOffset.UnixEpoch.AddHours(7);

        [Fact]
        public void A_live_source_shows_when_it_last_succeeded()
        {
            var h = new SourceHealth("ACPI");

            h.MarkLive(T0, null);

            Assert.True(h.IsLive);
            Assert.Equal(T0, h.LastSuccessAt);
            Assert.Contains("live", h.Describe());
            Assert.DoesNotContain("--:--:--", h.Describe());
        }

        [Fact]
        public void A_failed_source_carries_the_reason()
        {
            var h = new SourceHealth("LHM");

            h.MarkFailed("WMI unavailable: Invalid class");

            Assert.False(h.IsLive);
            Assert.Null(h.LastSuccessAt);
            Assert.Contains("--:--:--", h.Describe());
            Assert.Contains("WMI unavailable", h.Describe());
        }

        [Fact]
        public void A_live_source_with_a_caveat_shows_both()
        {
            var h = new SourceHealth("ACPI");

            h.MarkLive(T0, "thermal zone usually measures the motherboard");

            Assert.True(h.IsLive);
            Assert.Contains("motherboard", h.Describe());
        }

        [Fact]
        public void A_success_after_a_failure_clears_the_error()
        {
            var h = new SourceHealth("ACPI");
            h.MarkFailed("section vanished");

            h.MarkLive(T0, null);

            Assert.True(h.IsLive);
            Assert.Null(h.LastError);
            Assert.DoesNotContain("section vanished", h.Describe());
        }

        [Fact]
        public void An_untried_source_reports_nothing_not_nothingness()
        {
            var h = new SourceHealth("Manual");

            Assert.False(h.IsLive);
            Assert.Null(h.LastSuccessAt);
            Assert.Contains("Manual", h.Describe());
        }

        [Fact]
        public void The_tracker_keeps_one_row_per_source()
        {
            var tracker = new SourceHealthTracker();

            tracker.MarkLive("ACPI", T0, null);
            tracker.MarkFailed("ACPI", "section vanished");
            tracker.MarkLive("Manual", T0, null);

            Assert.Equal(2, tracker.Snapshot().Count);
        }

        [Fact]
        public void A_source_removed_from_the_priority_list_is_pruned()
        {
            var tracker = new SourceHealthTracker();
            tracker.MarkLive("ACPI", T0, null);
            tracker.MarkLive("Manual", T0, null);

            tracker.Prune(new[] { "Manual" });

            Assert.Equal(new[] { "Manual" }, tracker.Snapshot().Select(s => s.Name).ToList());
        }
    }
}