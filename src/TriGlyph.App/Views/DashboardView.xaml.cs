using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using TriGlyph.App.Services;
using TriGlyph.Core;

namespace TriGlyph.App.Views
{
    public partial class DashboardView : UserControl
    {
        private TelemetryHost _host;
        private App _app;

        public DashboardView()
        {
            InitializeComponent();
        }

        public void Initialize(TelemetryHost host, App app)
        {
            _host = host;
            _app = app;

            DataContext = host.State;

            // Named handlers, not lambdas: a lambda subscription can never be
            // detached, and each Settings reload used to stack another one.
            host.Ticked += OnTicked;
            host.State.PropertyChanged += OnStatePropertyChanged;

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            ApplyAccentGlow();
            Refresh();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (_host == null)
            {
                return;
            }

            _host.Ticked -= OnTicked;
            _host.State.PropertyChanged -= OnStatePropertyChanged;
        }

        private void OnStatePropertyChanged(object sender, PropertyChangedEventArgs e) => Refresh();

        private void OnTicked(TelemetryTickResult result) => Refresh();

        private void Refresh()
        {
            if (_host == null)
            {
                return;
            }

            if (!IsLoaded)
            {
                // Not drawn yet. Say so, rather than leaving the previous
                // (possibly empty) content looking like a real reading.
                StatusText.Text = "starting up";
                return;
            }

            var state = _host.State;

            Readout.Text = state.Display;
            UnitText.Text = state.UnitSuffix;
            StatusText.Text = state.Status;
            DeviceText.Text = state.Device;
            MatchText.Text = state.MatchReason;
            SourceText.Text = state.Source;

            // A caveat is the source saying "I can read, but honestly less well
            // than this looks" - it must be visible, never silently dropped.
            CaveatText.Text = state.Caveat;
            CaveatText.Visibility = string.IsNullOrWhiteSpace(state.Caveat)
                ? Visibility.Collapsed
                : Visibility.Visible;

            bool live = !state.IsStale && state.IsConnected;

            LiveText.Text = live ? "LIVE" : (state.IsConnected ? "STALE" : "NO PANEL");
            LiveDot.SetResourceReference(Border.BackgroundProperty, live ? "Good" : "Bad");

            if (state.Celsius.HasValue && !state.IsStale)
            {
                // Thresholds are Celsius by definition; the display string may be Fahrenheit.
                double c = state.Celsius.Value;
                Readout.SetResourceReference(TextBlock.ForegroundProperty, c >= 85 ? "Bad" : c >= 70 ? "Warn" : "Fg");
            }
            else
            {
                Readout.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
            }
        }

        private void ApplyAccentGlow()
        {
            if (ReadoutGlow == null)
            {
                return;
            }

            var accent = FindResource("Accent") as SolidColorBrush;
            if (accent != null)
            {
                ReadoutGlow.Color = accent.Color;
            }
        }
    }
}