using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using TriGlyph.App.Services;
using TriGlyph.Core;

namespace TriGlyph.App.Views
{
    public partial class LogView : UserControl
    {
        private TelemetryHost _host;
        private App _app;

        public LogView()
        {
            InitializeComponent();
        }

        public void Initialize(TelemetryHost host, App app)
        {
            _host = host;
            _app = app;
            DataContext = host.State;
        }

        private void CopyBundle_Click(object sender, RoutedEventArgs e)
        {
            // The bundle text comes from the Core ring, not from string
            // concatenation here: what the button copies is exactly what the
            // ring tests assert.
            string bundle = _host.Ring.RenderBundle(
                _app.GetType().Assembly.GetName().Version?.ToString() ?? "?",
                _host.State.Device + " | " + _host.State.MatchReason,
                SettingsLines());

            try
            {
                Clipboard.SetText(bundle);
                BundleStatus.Text = "copied - paste it into the issue; secret-shaped settings lines were redacted";
            }
            catch (Exception ex)
            {
                // A locked clipboard (another process holds it) must not lose the
                // bundle: say so, and point at the on-disk twin.
                BundleStatus.Text = "clipboard unavailable (" + ex.Message + ")";
            }
        }

        /// <summary>The live settings as key=value lines, for the bundle.</summary>
        private List<string> SettingsLines()
        {
            AppSettings s = _app.Settings;
            return new List<string>
            {
                "Theme=" + s.Theme,
                "AccentColor=" + s.AccentColor,
                "Unit=" + s.Unit,
                "RefreshSeconds=" + s.RefreshSeconds.ToString("0.##"),
                "Smoothing=" + s.Smoothing,
                "WriteOnlyOnChange=" + s.WriteOnlyOnChange,
                "StartMinimized=" + s.StartMinimized,
                "MinimizeToTray=" + s.MinimizeToTray,
                "PinnedDevicePath=" + s.PinnedDevicePath,
                "SourcePriority=" + string.Join(" > ", s.SourcePriority)
            };
        }
    }
}