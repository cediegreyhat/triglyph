using System;
using System.Collections.Generic;
using TriGlyph.Core;
using Xunit;

namespace TriGlyph.Tests
{
    /// <summary>Regressions for the 2026-11 audit fixes.</summary>
    public class AuditRegressionTests
    {
        private sealed class FixedSource : ITemperatureSource
        {
            private readonly double _value;
            private readonly bool _success;
            public string Name { get; }

            // No caveat unless a test supplies one.
            public string Caveat { get; set; }
            public FixedSource(string name, double value, bool success = true)
            {
                Name = name; _value = value; _success = success;
            }
            public bool TryRead(out double celsius, out string error)
            {
                celsius = _value;
                error = _success ? null : "unavailable";
                return _success;
            }
        }

        private sealed class RecordingWriter : IPanelWriter
        {
            public readonly List<TemperatureFrame> Written = new List<TemperatureFrame>();
            public bool TryWrite(TemperatureFrame frame, out string error)
            {
                Written.Add(frame); error = null; return true;
            }
        }

        private static readonly DateTimeOffset T0 = DateTimeOffset.UnixEpoch.AddHours(2);

        [Fact]
        public void Out_of_range_source_is_ignored_before_smoothing()
        {
            var writer = new RecordingWriter();
            var loop = new TelemetryLoop(
                new ITemperatureSource[] { new FixedSource("bad", 900), new FixedSource("good", 45) },
                writer,
                new TemperaturePolicy(TemperatureUnit.Celsius, SmoothingMode.ExponentialMovingAverage,
                    0.5, TimeSpan.FromSeconds(10)));

            var result = loop.Tick(T0);

            Assert.True(result.Wrote);
            Assert.Equal(45, result.Celsius);
            Assert.Equal("good", result.SourceName);
            Assert.Single(writer.Written);
        }

        [Fact]
        public void Non_finite_source_does_not_throw()
        {
            var writer = new RecordingWriter();
            var loop = new TelemetryLoop(
                new ITemperatureSource[] { new FixedSource("nan", double.NaN), new FixedSource("good", 45) },
                writer, TemperaturePolicy.Default);

            var result = loop.Tick(T0);

            Assert.True(result.Wrote);
            Assert.Equal(45, result.Celsius);
        }

        [Fact]
        public void Unconfirmed_device_does_not_receive_writes()
        {
            var writer = new RecordingWriter();
            var loop = new TelemetryLoop(
                new ITemperatureSource[] { new FixedSource("good", 45) }, writer,
                TemperaturePolicy.Default, writesEnabled: false);

            var result = loop.Tick(T0);

            Assert.False(result.Wrote);
            Assert.Equal(45, result.Celsius);
            Assert.Empty(writer.Written);
            Assert.Contains("write disabled", result.Message);
        }

        [Fact]
        public void Unchanged_reading_is_not_stale()
        {
            var writer = new RecordingWriter();
            var chain = new ITemperatureSource[] { new FixedSource("good", 45) };
            var loop = new TelemetryLoop(chain, writer,
                new TemperaturePolicy(TemperatureUnit.Celsius, SmoothingMode.None, 0.3, TimeSpan.FromSeconds(10)),
                writeOnlyOnChange: true);

            loop.Tick(T0);
            var result = loop.Tick(T0.AddSeconds(11));

            Assert.False(result.IsStale);
        }

        [Fact]
        public void NaN_ema_alpha_is_rejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new TemperaturePolicy(TemperatureUnit.Celsius, SmoothingMode.ExponentialMovingAverage,
                    double.NaN, TimeSpan.FromSeconds(10)));
        }

        [Fact]
        public void Integer_enum_values_in_settings_are_rejected()
        {
            var settings = SettingsStore.FromJson("{\"Unit\":42,\"Smoothing\":99}");
            Assert.Equal(TemperatureUnit.Celsius, settings.Unit);
            Assert.Equal(SmoothingMode.None, settings.Smoothing);
        }

        [Fact]
        public void Null_candidates_are_ignored()
        {
            var match = DeviceMatcher.Match(new HidDeviceCandidate[] { null });
            Assert.Equal(MatchConfidence.None, match.Confidence);
        }

        [Fact]
        public void Only_exact_matches_auto_write()
        {
            var structural = new HidDeviceCandidate
            {
                Path = @"\\?\hid#vid_dead&pid_beef&mi_01",
                VendorId = 0xDEAD,
                ProductId = 0xBEEF,
                UsagePage = DeviceMatcher.VendorDefinedUsagePage,
                FeatureReportLength = DeviceMatcher.ExpectedFeatureReportLength
            };
            var match = DeviceMatcher.Match(new[] { structural });

            Assert.Equal(MatchConfidence.Structural, match.Confidence);
            Assert.True(match.RequiresConfirmation);

            var exact = new HidDeviceCandidate
            {
                Path = @"\\?\hid#vid_1a2c&pid_4184&mi_01",
                VendorId = DeviceMatcher.PanelVendorId,
                ProductId = DeviceMatcher.PanelProductId,
                InterfaceNumber = DeviceMatcher.PreferredInterfaceNumber,
                UsagePage = DeviceMatcher.VendorDefinedUsagePage,
                FeatureReportLength = DeviceMatcher.ExpectedFeatureReportLength
            };
            Assert.False(DeviceMatcher.Match(new[] { exact }).RequiresConfirmation);
        }

        [Fact]
        public void Null_theme_json_returns_default()
        {
            Assert.Equal("glass", ThemeDefinition.FromJson(null).Name);
        }

        [Fact]
        public void Malformed_report_sizes_do_not_produce_bogus_lengths()
        {
            var bytes = new byte[] { 0x77, 0xFF, 0xFF, 0xFF, 0xFF, 0x95, 0x01, 0xB1, 0x02 };
            bool parsed = HidReportDescriptor.TryParse(bytes, out HidReportDescriptor descriptor, out _);
            if (parsed)
            {
                foreach (HidReportInfo report in descriptor.Reports)
                {
                    Assert.True(report.TransferByteLength > 0);
                }
            }
        }
    }
}
