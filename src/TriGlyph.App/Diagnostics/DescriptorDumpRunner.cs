using System;
using System.IO;
using System.Text;
using TriGlyph.App.Interop;
using TriGlyph.Core;

namespace TriGlyph.App.Diagnostics
{
    /// <summary>
    /// TRIGLYPH_DUMP_DESCRIPTOR=1 turns an otherwise normal launch into a
    /// one-shot dump of every HID interface's capabilities, then exits.
    /// Hardware-quirk investigation should never require a debug build or a
    /// code change - the same shipped binary tells you what it can see.
    ///
    /// Deliberately no raw-descriptor read: Windows exposes no user-mode route
    /// (IOCTL_HID_GET_REPORT_DESCRIPTOR is kernel/minidriver only - it fails
    /// with ERROR_INVALID_FUNCTION from user mode by design), so the prepared
    /// caps are the honest substitute and the dump reports only what is real.
    /// </summary>
    internal static class DescriptorDumpRunner
    {
        public static int Run()
        {
            var sb = new StringBuilder();
            sb.Append("TriGlyph descriptor dump ").Append(DateTimeOffset.Now.ToString("u")).Append("\n\n");

            var candidates = HidEnumerator.Enumerate();
            foreach (HidDeviceCandidate candidate in candidates)
            {
                sb.Append(DescriptorDump.FormatSummary(
                    candidate.Path,
                    candidate.Product,
                    candidate.VendorId,
                    candidate.ProductId,
                    candidate.UsagePage,
                    candidate.Usage,
                    candidate.InputReportLength,
                    candidate.OutputReportLength,
                    candidate.FeatureReportLength,
                    candidate.LinkCollections,
                    null));
                sb.Append('\n');
            }

            if (candidates.Count == 0)
            {
                sb.Append("(no HID interfaces enumerated)\n");
            }

            string text = sb.ToString();
            Console.WriteLine(text);

            string logPath = null;
            try
            {
                string logDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "TriGlyph", "logs");
                Directory.CreateDirectory(logDir);
                logPath = Path.Combine(logDir, "descriptor-dump.txt");
                File.WriteAllText(logPath, text);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("could not persist the dump: " + ex.Message);
            }

            if (logPath != null)
            {
                Console.WriteLine("dump also written to: " + logPath);
            }

            return 0;
        }
    }
}