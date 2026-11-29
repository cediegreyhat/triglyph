using System;
using System.Globalization;
using System.Text;

namespace TriGlyph.Core
{
    /// <summary>
    /// One-shot diagnostic for hardware-quirk investigation: dump what a device
    /// actually reports. Gated by the TRIGLYPH_DUMP_DESCRIPTOR environment
    /// variable so ordinary runs never take this path. This type formats only;
    /// the App layer gathers the bytes.
    /// </summary>
    public static class DescriptorDump
    {
        public const string EnvironmentVariable = "TRIGLYPH_DUMP_DESCRIPTOR";

        /// <summary>
        /// True when the operator asked for a dump. Any value except "", "0"
        /// and "off" counts as set - an operator who exported the variable meant it.
        /// </summary>
        public static bool Requested(string environmentValue = null)
        {
            string v = environmentValue ?? Environment.GetEnvironmentVariable(EnvironmentVariable);
            if (string.IsNullOrWhiteSpace(v))
            {
                return false;
            }

            v = v.Trim();
            return v != "0" && !v.Equals("off", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Space-separated lowercase hex, 16 bytes per line.</summary>
        public static string Hex(byte[] bytes)
        {
            if (bytes == null)
            {
                return "(none)";
            }

            var sb = new StringBuilder();
            for (int i = 0; i < bytes.Length; i++)
            {
                if (i > 0 && i % 16 == 0)
                {
                    sb.Append('\n');
                }
                else if (i > 0)
                {
                    sb.Append(' ');
                }

                sb.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
            }

            if (sb.Length == 0)
            {
                sb.Append("(empty)");
            }

            return sb.ToString();
        }

        /// <summary>
                /// The capabilities surface, which is what user mode can actually see:
                /// the HidP_GetCaps values plus raw descriptor bytes if a caller has them.
                /// (Windows exposes no user-mode route to the raw report descriptor -
                /// IOCTL_HID_GET_REPORT_DESCRIPTOR is kernel/minidriver only - so the
                /// prepared caps are the honest substitute.)
                /// </summary>
                public static string FormatSummary(
                    string devicePath,
                    string product,
                    int vendorId,
                    int productId,
                    int usagePage,
                    int usage,
                    int inputReportLength,
                    int outputReportLength,
                    int featureReportLength,
                    int linkCollections,
                    byte[] reportDescriptor)
                {
                    var sb = new StringBuilder();
                    sb.Append("device: ").Append(devicePath ?? "(unknown path)").Append('\n');
                    sb.Append("product: ").Append(product ?? "(unknown)")
                      .Append("  vid: ").Append(vendorId.ToString("x4", CultureInfo.InvariantCulture))
                      .Append("  pid: ").Append(productId.ToString("x4", CultureInfo.InvariantCulture))
                      .Append('\n');

                    sb.Append("usage page: 0x").Append(usagePage.ToString("x4", CultureInfo.InvariantCulture))
                      .Append("  usage: 0x").Append(usage.ToString("x4", CultureInfo.InvariantCulture))
                      .Append('\n');

                    sb.Append("report lengths: input ").Append(inputReportLength)
                      .Append("  output ").Append(outputReportLength)
                      .Append("  feature ").Append(featureReportLength)
                      .Append("  bytes; link collections: ").Append(linkCollections)
                      .Append('\n');

                    if (reportDescriptor != null && reportDescriptor.Length > 0)
                    {
                        sb.Append("report descriptor: ").Append(reportDescriptor.Length)
                          .Append(" bytes\n");
                        sb.Append(Hex(reportDescriptor)).Append('\n');

                        if (HidReportDescriptor.TryParse(reportDescriptor, out HidReportDescriptor parsed, out string error))
                        {
                            sb.Append("decoded:\n").Append(parsed.Describe()).Append('\n');
                        }
                        else
                        {
                            sb.Append("decoded: PARSE FAILED - ").Append(error).Append('\n');
                        }
                    }

                    return sb.ToString();
                }

                /// <summary>
                /// Full text for raw descriptor bytes: the hex and the parser's decoded
                /// summary. A descriptor the parser cannot read is reported as such
                /// rather than silently skipped - a broken descriptor is usually the quirk.
                /// </summary>
        public static string Format(
            string devicePath,
            string product,
            int vendorId,
            int productId,
            byte[] descriptor)
        {
            var sb = new StringBuilder();
            sb.Append("device: ").Append(devicePath ?? "(unknown path)").Append('\n');
            sb.Append("product: ").Append(product ?? "(unknown)")
              .Append("  vid: ").Append(vendorId.ToString("x4", CultureInfo.InvariantCulture))
              .Append("  pid: ").Append(productId.ToString("x4", CultureInfo.InvariantCulture))
              .Append('\n');

            if (descriptor == null || descriptor.Length == 0)
            {
                sb.Append("report descriptor: none reported\n");
                return sb.ToString();
            }

            sb.Append("report descriptor: ").Append(descriptor.Length)
              .Append(" bytes\n");
            sb.Append(Hex(descriptor)).Append('\n');

            if (HidReportDescriptor.TryParse(descriptor, out HidReportDescriptor parsed, out string error))
            {
                sb.Append("decoded:\n").Append(parsed.Describe()).Append('\n');
            }
            else
            {
                sb.Append("decoded: PARSE FAILED - ").Append(error).Append('\n');
            }

            return sb.ToString();
        }
    }
}