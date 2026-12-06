using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using TriGlyph.App.Services;
using TriGlyph.Core;

namespace TriGlyph.App.Views
{
    public partial class SettingsView : UserControl
    {
        private TelemetryHost _host;
        private App _app;
        private bool _loading = true;
        private bool _attached;

        // A slider drag fires per event. The refresh interval applies live, but
        // writing settings.json on every one of those events is needless disk
        // churn - persist once the drag rests.
        private readonly System.Windows.Threading.DispatcherTimer _saveDebounce;
        private bool _saveDebounceArmed;

        public SettingsView()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            _saveDebounce = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(400)
            };
            _saveDebounce.Tick += (s, e) =>
            {
                _saveDebounce.Stop();
                if (_saveDebounceArmed)
                {
                    _saveDebounceArmed = false;
                    _app?.SaveSettings();
                }
            };
        }

        public void Initialize(TelemetryHost host, App app)
        {
            _host = host;
            _app = app;
            DataContext = host.State;

            _loading = true;

            ThemeBox.Items.Clear();
            UnitBox.Items.Clear();
            SmoothingBox.Items.Clear();

            var catalog = ThemeCatalog.LoadFrom(app.ThemesDirectory);
            foreach (string name in catalog.Keys)
            {
                ThemeBox.Items.Add(name);
            }

            ThemeBox.SelectedItem = app.Settings.Theme;
            AccentBox.Text = app.Settings.AccentColor;

            UnitBox.Items.Add("Celsius");
            UnitBox.Items.Add("Fahrenheit");
            UnitBox.SelectedIndex = app.Settings.Unit == TemperatureUnit.Celsius ? 0 : 1;

            SmoothingBox.Items.Add("None (honest)");
            SmoothingBox.Items.Add("Exponential moving average");
            SmoothingBox.Items.Add("Median of 3");
            SmoothingBox.SelectedIndex = (int)app.Settings.Smoothing;

            RefreshSlider.Value = app.Settings.RefreshSeconds;
            RefreshLabel.Text = app.Settings.RefreshSeconds.ToString("0.##", CultureInfo.InvariantCulture) + " s";

            WriteOnChangeCheck.IsChecked = app.Settings.WriteOnlyOnChange;
            AutostartCheck.IsChecked = AutostartService.IsEnabled();
            StartMinimizedCheck.IsChecked = app.Settings.StartMinimized;
            TrayCheck.IsChecked = app.Settings.MinimizeToTray;

            _loading = false;

            RebuildSourceList();
            UpdatePinnedText();
        }

        private void OnLoaded(object sender, RoutedEventArgs e) => Attach();

        private void OnUnloaded(object sender, RoutedEventArgs e) => Detach();

        private void RebuildSourceList()
        {
            SourceList.Items.Clear();
            foreach (string name in _app.Settings.SourcePriority)
            {
                SourceList.Items.Add(name);
            }
        }

        private void UpdatePinnedText()
        {
            PinnedText.Text = string.IsNullOrEmpty(_app.Settings.PinnedDevicePath)
                ? "Auto-detecting the panel."
                : "Pinned to: " + _app.Settings.PinnedDevicePath;
        }

        private void Theme_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || ThemeBox.SelectedItem == null)
            {
                return;
            }

            _app.Settings.Theme = (string)ThemeBox.SelectedItem;
            _app.ApplyTheme(_app.Settings.Theme);
            _app.SaveSettings();
            SettingsStatus.Text = "theme applied";
        }

        private void Accent_Changed(object sender, TextChangedEventArgs e)
        {
            if (_loading)
            {
                return;
            }

            // A half-typed "#F" is normal while typing, so an incomplete value is
            // neither stored nor scolded - but a complete-but-invalid one must say
            // why it is being dropped instead of failing silently.
            string text = AccentBox.Text ?? "";
            string normalized = AppSettings.NormalizeHexColor(text);

            if (normalized.Length > 0)
            {
                _app.Settings.AccentColor = normalized;
                _app.ApplyTheme(_app.Settings.Theme);
                _app.SaveSettings();
                SettingsStatus.Text = "accent applied";
                return;
            }

            if (text.Trim().Length == 0)
            {
                // Cleared means "back to the theme's own accent".
                _app.Settings.AccentColor = "";
                _app.ApplyTheme(_app.Settings.Theme);
                _app.SaveSettings();
                SettingsStatus.Text = "accent reverted to the theme default";
                return;
            }

            SettingsStatus.Text = "accent must be #RRGGBB (or empty for the theme default)";
        }

        private void Unit_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_loading)
            {
                return;
            }

            _app.Settings.Unit = UnitBox.SelectedIndex == 0 ? TemperatureUnit.Celsius : TemperatureUnit.Fahrenheit;
            _host.Reconfigure();
            _app.SaveSettings();
        }

        private void Smoothing_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_loading)
            {
                return;
            }

            _app.Settings.Smoothing = (SmoothingMode)SmoothingBox.SelectedIndex;
            _host.Reconfigure();
            _app.SaveSettings();
        }

        private void Refresh_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading)
            {
                return;
            }

            RefreshLabel.Text = e.NewValue.ToString("0.##", CultureInfo.InvariantCulture) + " s";
            _app.Settings.RefreshSeconds = e.NewValue;
            _host.Reconfigure();
            _saveDebounceArmed = true;
            _saveDebounce.Start();
        }

        private void WriteOnChange_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading)
            {
                return;
            }

            _app.Settings.WriteOnlyOnChange = WriteOnChangeCheck.IsChecked == true;
            _host.Reconfigure();
            _app.SaveSettings();
        }

        private void Autostart_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading)
            {
                return;
            }

            bool wanted = AutostartCheck.IsChecked == true;
            if (!AutostartService.TrySet(wanted, out string error))
            {
                SettingsStatus.Text = "autostart failed: " + error;
                return;
            }

            _app.Settings.RunAtStartup = wanted;
            _app.SaveSettings();
            SettingsStatus.Text = wanted ? "autostart enabled" : "autostart disabled";
        }

        private void StartMinimized_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading)
            {
                return;
            }

            _app.Settings.StartMinimized = StartMinimizedCheck.IsChecked == true;
            _app.SaveSettings();
        }

        private void Tray_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading)
            {
                return;
            }

            _app.Settings.MinimizeToTray = TrayCheck.IsChecked == true;
            _app.SaveSettings();
        }

        private void Rescan_Click(object sender, RoutedEventArgs e)
        {
            _host.RefreshDevice();
            _host.Reconfigure();
            SettingsStatus.Text = "rescan complete";
        }

        private void Pin_Click(object sender, RoutedEventArgs e)
        {
            if (CandidateList.SelectedIndex < 0 || CandidateList.SelectedIndex >= _host.Candidates.Count)
            {
                SettingsStatus.Text = "select a device first";
                return;
            }

            _app.Settings.PinnedDevicePath = _host.Candidates[CandidateList.SelectedIndex].Path;
            _app.SaveSettings();
            _host.RefreshDevice();
            UpdatePinnedText();
            SettingsStatus.Text = "pinned";
        }

        private void Unpin_Click(object sender, RoutedEventArgs e)
        {
            _app.Settings.PinnedDevicePath = "";
            _app.SaveSettings();
            _host.RefreshDevice();
            UpdatePinnedText();
            SettingsStatus.Text = "pin cleared";
        }

        private void Up_Click(object sender, RoutedEventArgs e) => Move(-1);

        private void Down_Click(object sender, RoutedEventArgs e) => Move(1);

        private void Move(int delta)
        {
            int index = SourceList.SelectedIndex;
            List<string> order = _app.Settings.SourcePriority;

            int target = index + delta;
            if (index < 0 || target < 0 || target >= order.Count)
            {
                return;
            }

            string item = order[index];
            order.RemoveAt(index);
            order.Insert(target, item);

            RebuildSourceList();
            SourceList.SelectedIndex = target;
            _host.Reconfigure();
            _app.SaveSettings();
        }

        private void Manual_Click(object sender, RoutedEventArgs e)
        {
            // double.TryParse would accept "NaN"; the loop would then reject it
            // silently and the status line would claim success. TryParseCelsius
            // refuses non-finite and out-of-panel-range values with the reason.
            if (!TemperatureUnits.TryParseCelsius(ManualBox.Text, out double value, out string error))
            {
                SettingsStatus.Text = "manual value rejected: " + error;
                return;
            }

            _host.SetManual(value);
            SettingsStatus.Text = "manual value set to " + value.ToString("0.#", CultureInfo.InvariantCulture) + " C";
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            _app.SaveSettings();
            SettingsStatus.Text = "saved to " + _app.SettingsPath;
        }

        private void Reload_Click(object sender, RoutedEventArgs e)
        {
            // Detach first: Initialize re-populates every control, and re-running
            // it on the same host stacked duplicate handlers per click.
            Detach();
            _app.ReloadSettings();
            Initialize(_host, _app);
            SettingsStatus.Text = "reloaded";
        }

        private void Attach()
        {
            if (_attached || _host == null)
            {
                return;
            }

            _host.Ticked += OnTicked;
            _host.State.PropertyChanged += OnStatePropertyChanged;
            _attached = true;
        }

        private void Detach()
        {
            _saveDebounce?.Stop();
            if (!_attached || _host == null)
            {
                return;
            }

            _host.Ticked -= OnTicked;
            _host.State.PropertyChanged -= OnStatePropertyChanged;
            _attached = false;
        }

        private void OnTicked(TelemetryTickResult result)
        {
            // The settings view renders no telemetry; the subscription exists so
            // the host has a live listener while the view is open, and so the
            // source-health panel refreshes on the same cadence.
        }

        private void OnStatePropertyChanged(object sender, PropertyChangedEventArgs e)
        {
        }
    }
}