using System;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using TriGlyph.App.Services;
using TriGlyph.Core;

namespace TriGlyph.App.Views
{
    public partial class AdvancedView : UserControl
    {
        private TelemetryHost _host;
        private App _app;
        private bool _attached;

        public AdvancedView()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        public void Initialize(TelemetryHost host, App app)
        {
            _host = host;
            _app = app;
            DataContext = host.State;

            ArmCheck.IsChecked = app.Settings.UnsafeWritesArmed;

            // The XAML default was a 6-byte stub of report 7, which the panel
            // refuses: the first Send always failed and the user had to discover
            // the Fill button. Seed the legal frame instead.
            PayloadBox.Text = ReadReportIdOrDefaultText();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            Attach();
            Refresh();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e) => Detach();

        private void OnStatePropertyChanged(object sender, PropertyChangedEventArgs e) => Refresh();

        private void Attach()
        {
            if (_attached || _host == null)
            {
                return;
            }

            _host.State.PropertyChanged += OnStatePropertyChanged;
            _attached = true;
        }

        private void Detach()
        {
            if (!_attached || _host == null)
            {
                return;
            }

            _host.State.PropertyChanged -= OnStatePropertyChanged;
            _attached = false;
        }

        private void Refresh()
        {
            if (_host == null)
            {
                return;
            }

            HidReportDescriptor descriptor = _host.Descriptor;
            DescriptorSummary.Text = descriptor == null
                ? "not read yet - open this page with a panel connected"
                : descriptor.Describe();

            RawHexText.Text = _host.RawDescriptor == null
                ? ""
                : BitConverter.ToString(_host.RawDescriptor).Replace("-", " ");
        }

        private void Reread_Click(object sender, RoutedEventArgs e)
        {
            _host.ReadDescriptor();
            Refresh();
        }

        private void Export_Click(object sender, RoutedEventArgs e)
        {
            // The characterization data leaves the machine even if the user
            // never opens a console: same content as the env-gated dump, for
            // the panel actually connected.
            _host.ReadDescriptor();
            Refresh();

            string text = _host.BuildDescriptorExport();
            string dir = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "TriGlyph", "logs");
            string file = System.IO.Path.Combine(dir, "descriptor-export.txt");

            try
            {
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(file, text);
                ConsoleResult.Text = "exported to " + file;
                _host.State.AppendLog("descriptor export: " + file);
            }
            catch (Exception ex)
            {
                ConsoleResult.Text = "export failed: " + ex.Message;
            }
        }

        private void Arm_Changed(object sender, RoutedEventArgs e)
        {
            if (_app == null)
            {
                return;
            }

            _app.Settings.UnsafeWritesArmed = ArmCheck.IsChecked == true;
            _app.SaveSettings();
            _host.State.AppendLog(_app.Settings.UnsafeWritesArmed
                ? "unsafe writes ARMED"
                : "unsafe writes disarmed");
        }

        private void Fill_Click(object sender, RoutedEventArgs e) =>
            PayloadBox.Text = ReadReportIdOrDefaultText();

        private string ReadReportIdOrDefaultText()
        {
            // The template lives in Core (TemperatureFrame), not in this view:
            // the same builder packs the default and the Fill button.
            int reportId = 7;
            int.TryParse(ReportIdBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out reportId);
            if (reportId < 0 || reportId > 255)
            {
                reportId = 7;
            }

            return TemperatureFrame.TemplateHex(reportId, TemperatureFrame.FrameLength);
        }

        private bool TryParsePayload(int reportId, out byte[] payload, out string error)
        {
            payload = null;
            error = null;

            string[] parts = PayloadBox.Text
                .Split(new[] { ' ', ',', '-', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 0)
            {
                error = "payload is empty";
                return false;
            }

            var bytes = new byte[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!byte.TryParse(parts[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out bytes[i]))
                {
                    error = $"'{parts[i]}' is not a hex byte";
                    return false;
                }
            }

            if (bytes[0] != reportId)
            {
                error = $"payload starts with report id {bytes[0]} but the report id box says {reportId}";
                return false;
            }

            payload = bytes;
            return true;
        }

        private void Send_Click(object sender, RoutedEventArgs e)
        {
            int reportId = 7;
            if (!int.TryParse(ReportIdBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out reportId)
                || reportId < 0 || reportId > 255)
            {
                ConsoleResult.Text = "report id must be 0-255";
                return;
            }

            if (!TryParsePayload(reportId, out byte[] payload, out string parseError))
            {
                ConsoleResult.Text = parseError;
                return;
            }

            HidReportInfo info = _host.Descriptor?.Find(reportId, HidReportKind.Feature)
                                 ?? new HidReportInfo
                                 {
                                     ReportId = reportId,
                                     Kind = HidReportKind.Feature,
                                     BitLength = (payload.Length - 1) * 8,
                                     TransferByteLength = payload.Length
                                 };

            ConsoleDecision decision = _host.ConsolePolicy.EvaluateWrite(info, payload);
            if (!decision.Allowed)
            {
                ConsoleResult.Text = "blocked: " + decision.Reason;
                _host.State.AppendLog("console: blocked write to report " + reportId);
                return;
            }

            bool ok = _host.TrySendRaw(payload, out string error);
            ConsoleResult.Text = ok ? $"sent {payload.Length} bytes to report {reportId}" : "failed: " + error;
            _host.State.AppendLog(ConsoleResult.Text);
        }

        private void Read_Click(object sender, RoutedEventArgs e)
        {
            int reportId = 7;
            if (!int.TryParse(ReportIdBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out reportId)
                || reportId < 0 || reportId > 255)
            {
                ConsoleResult.Text = "report id must be 0-255";
                return;
            }

            HidReportInfo info = _host.Descriptor?.Find(reportId, HidReportKind.Feature)
                                 ?? new HidReportInfo
                                 {
                                     ReportId = reportId,
                                     Kind = HidReportKind.Feature,
                                     BitLength = 63 * 8,
                                     TransferByteLength = 64
                                 };
            int length = info.TransferByteLength;
            if (length <= 0)
            {
                ConsoleResult.Text = $"report {reportId} declares an invalid transfer length";
                return;
            }

            var buffer = new byte[length];
            buffer[0] = (byte)reportId;

            ConsoleDecision decision = _host.ConsolePolicy.EvaluateRead(info, buffer);
            if (!decision.Allowed)
            {
                ConsoleResult.Text = "blocked: " + decision.Reason;
                _host.State.AppendLog("console: blocked read of report " + reportId);
                return;
            }

            bool ok = _host.TryReadRaw(buffer, out string error);
            ConsoleResult.Text = ok
                ? "read: " + BitConverter.ToString(buffer).Replace("-", " ")
                : "failed: " + error;
            _host.State.AppendLog("console: read report " + reportId);
        }
    }
}