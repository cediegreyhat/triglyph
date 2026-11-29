using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TriGlyph.App.Services;
using TriGlyph.App.Views;
using TriGlyph.Core;

namespace TriGlyph.App
{
    public partial class MainWindow : Window
    {
        private readonly App _app;
        private readonly TelemetryHost _host;
        private readonly DashboardView _dashboard = new DashboardView();
        private readonly AdvancedView _advanced = new AdvancedView();
        private readonly SettingsView _settings = new SettingsView();
        private readonly LogView _log = new LogView();

        private bool _exiting;
        private bool _geometryRestored;

        public MainWindow(App app, TelemetryHost host)
        {
            _app = app;
            _host = host;

            InitializeComponent();

            DataContext = host.State;

            _dashboard.Initialize(host, app);
            _advanced.Initialize(host, app);
            _settings.Initialize(host, app);
            _log.Initialize(host, app);

            ShowPage("dashboard");
            Closing += OnClosing;
            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            RestoreWindowGeometry();
            _geometryRestored = true;
        }

        /// <summary>
        /// Put the window back where the user left it. Stale geometry (unplugged
        /// monitor, hand-edited file) has already been zeroed by settings
        /// Normalize, so an unset value simply means "the XAML default".
        /// </summary>
        private void RestoreWindowGeometry()
        {
            AppSettings settings = _app.Settings;

            if (settings.WindowWidth > 0)
            {
                Width = settings.WindowWidth;
            }

            if (settings.WindowHeight > 0)
            {
                Height = settings.WindowHeight;
            }

            if (settings.WindowMaximized)
            {
                WindowState = WindowState.Maximized;
            }
        }

        /// <summary>
        /// Remember the geometry. RestoreBounds (not Width/Height) is the size to
        /// persist while maximized, so un-maximizing next launch gets the window
        /// the user actually resized.
        /// </summary>
        private void SaveWindowGeometry()
        {
            if (!_geometryRestored)
            {
                return;
            }

            AppSettings settings = _app.Settings;
            Rect bounds = WindowState == WindowState.Maximized
                ? RestoreBounds
                : new Rect(Left, Top, Width, Height);

            settings.WindowWidth = bounds.Width;
            settings.WindowHeight = bounds.Height;
            settings.WindowMaximized = WindowState == WindowState.Maximized;
            _app.SaveSettings();
        }

        /// <summary>Called by App before Shutdown so closing is not cancelled by the tray.</summary>
        public void PrepareExit() => _exiting = true;

        private void Nav_Checked(object sender, RoutedEventArgs e)
        {
            // Fires during XAML load, before ContentHost exists.
            if (ContentHost == null)
            {
                return;
            }

            if (sender is RadioButton button && button.Tag is string tag)
            {
                ShowPage(tag);
            }
        }

        private void ShowPage(string tag)
        {
            switch (tag)
            {
                case "advanced":
                    ContentHost.Content = _advanced;
                    break;
                case "settings":
                    ContentHost.Content = _settings;
                    break;
                case "log":
                    ContentHost.Content = _log;
                    break;
                default:
                    ContentHost.Content = _dashboard;
                    break;
            }

            if (NavStatus != null)
            {
                NavStatus.Text = _host.State.Status;
            }
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                WindowState = WindowState == WindowState.Maximized
                    ? WindowState.Normal
                    : WindowState.Maximized;
                return;
            }

            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                // DragMove throws if the button was released before it started.
            }
        }

        private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            if (_app.Settings.MinimizeToTray)
            {
                Hide();
            }
            else
            {
                _app.ExitApplication();
            }
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            if (_exiting)
            {
                SaveWindowGeometry();
                return;
            }

            if (_app.Settings.MinimizeToTray)
            {
                e.Cancel = true;
                Hide();
            }
            else
            {
                _app.ExitApplication();
            }
        }
    }
}