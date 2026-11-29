using System;
using System.IO;
using System.Linq;
using System.Windows;
using TriGlyph.App.Diagnostics;
using TriGlyph.App.Services;
using TriGlyph.App.Sources;
using TriGlyph.App.Theming;
using TriGlyph.Core;

namespace TriGlyph.App
{
    public partial class App : System.Windows.Application
    {
        private TelemetryHost _host;
        private TrayIcon _tray;
        private MainWindow _window;

        public AppSettings Settings { get; private set; }
        public string SettingsPath { get; private set; }
        public ThemeDefinition Theme { get; private set; }
        public string ThemesDirectory { get; private set; }
        public string AppDirectory { get; private set; }

        public App()
        {
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                ReportAndDie("AppDomain.UnhandledException", ex);
            };
            DispatcherUnhandledException += (s, e) =>
            {
                // The old policy swallowed every UI-thread exception into a crash
                // log the user never sees and froze the display on stale data. Now
                // it is reported, logged to the activity ring, and the process
                // keeps running - a recoverable exception must not be silent.
                ReportAndContinue("DispatcherUnhandledException", e.Exception);
                e.Handled = true;
            };
        }

        private static void LogCrash(string source, Exception ex)
        {
            // A failure inside the crash logger must not vanish: fall back to the
            // debug stream so at least something outside the process records it.
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "TriGlyph");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "crash.log");
                var info = new FileInfo(path);
                if (info.Exists && info.Length > 1_000_000)
                {
                    string[] lines = File.ReadAllLines(path);
                    int keepFrom = Math.Max(0, lines.Length - 200);
                    File.WriteAllLines(path, lines.Skip(keepFrom));
                }
                File.AppendAllText(path, $"[{DateTime.Now:O}] {source}: {ex}\n");
            }
            catch (Exception logFailure)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"TriGlyph crash log failed ({source}): {ex}\nlogger failure: {logFailure}");
            }
        }

        /// <summary>Tell the user about a fatal, unrecoverable failure and exit.</summary>
        private static void ReportAndDie(string source, Exception ex)
        {
            LogCrash(source, ex);
            try
            {
                MessageBox.Show(
                    $"TriGlyph hit {source} and cannot continue:\n\n{ex}\n\n" +
                    "The details are in %APPDATA%\\TriGlyph\\crash.log.",
                    "TriGlyph", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch
            {
                // No UI available to tell the user in; the crash log is the record.
            }
        }

        /// <summary>
        /// Tell the user about a recoverable failure and keep running. The app's
        /// promise is that failure is reported, never papered over - a silent
        /// freeze on stale telemetry is the failure mode this replaces.
        /// </summary>
        private void ReportAndContinue(string source, Exception ex)
        {
            LogCrash(source, ex);
            try
            {
                Dispatcher.Invoke(() =>
                {
                    _host?.State.AppendLog($"{source}: {ex.Message}");
                    MessageBox.Show(
                        $"Something in TriGlyph failed ({source}):\n\n{ex.Message}\n\n" +
                        "The app will keep running; the next update may recover. " +
                        "Full details are in %APPDATA%\\TriGlyph\\crash.log.",
                        "TriGlyph", MessageBoxButton.OK, MessageBoxImage.Warning);
                });
            }
            catch
            {
                // Dispatcher is gone (shutdown race); the crash log is the record.
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            if (DescriptorDump.Requested())
            {
                // One-shot diagnostic: dump what the HID world actually exposes,
                // then leave. Ordinary runs never touch this path.
                Shutdown(DescriptorDumpRunner.Run());
                return;
            }

            try
            {
                AppDirectory = AppDomain.CurrentDomain.BaseDirectory;
                ThemesDirectory = Path.Combine(AppDirectory, "themes");
                SettingsPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "TriGlyph", "settings.json");

                Settings = SettingsStore.Load(SettingsPath);
                ApplyTheme(Settings.Theme);

                _host = new TelemetryHost(Settings);
                _window = new MainWindow(this, _host);

                _tray = new TrayIcon(this, _window, _host);
                _tray.Install();

                _host.Start();

                if (!Settings.StartMinimized)
                {
                    _window.Show();
                }
            }
            catch (Exception ex)
            {
                // Previously: log and continue - a windowless, tray-less zombie the
                // user double-clicked. Now the failure is shown and the process ends.
                ReportAndDie("OnStartup", ex);
                Shutdown(1);
            }
        }

        public void ApplyTheme(string themeName)
        {
            var catalog = ThemeCatalog.LoadFrom(ThemesDirectory);
            Theme = catalog.ContainsKey(themeName ?? "") ? catalog[themeName] : catalog[ThemeCatalog.DefaultThemeName];
            ThemeApplier.Apply(Theme, Settings.AccentColor);
        }

        public void SaveSettings()
        {
            SettingsStore.Save(SettingsPath, Settings);
        }

        /// <summary>Re-read settings from disk, discarding in-memory changes.</summary>
        public void ReloadSettings()
        {
            Settings = SettingsStore.Load(SettingsPath);
            ApplyTheme(Settings.Theme);
            _host?.UpdateSettings(Settings);
        }

        public void ExitApplication()
        {
            _host?.Stop();
            _tray?.Uninstall();
            Shutdown();
        }
    }
}
