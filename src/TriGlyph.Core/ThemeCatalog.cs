using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TriGlyph.Core
{
    /// <summary>
    /// A colour/typography preset. Every field is a "#RRGGBB" string so themes are
    /// trivially hand-editable and can be dropped into the themes/ folder.
    /// </summary>
    public sealed class ThemeDefinition
    {
        // Deliberately NOT defaulted to "glass": JSON that omits the name must not
        // inherit it and overwrite the built-in preset (see TryFromJson).
        public string Name { get; set; } = "";
        public bool IsDark { get; set; } = true;

        public string Background { get; set; } = "#050505";
        public string Surface { get; set; } = "#101418";
        public string SurfaceAlt { get; set; } = "#161B22";
        public string Border { get; set; } = "#232A33";

        public string Text { get; set; } = "#F2F5F8";
        public string TextMuted { get; set; } = "#8B97A6";

        public string Accent { get; set; } = "#22D3EE";
        public string AccentAlt { get; set; } = "#34D399";

        public string Good { get; set; } = "#34D399";
        public string Warn { get; set; } = "#FBBF24";
        public string Bad { get; set; } = "#F87171";

        public string FontFamily { get; set; } = "Segoe UI";

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            Converters = { new JsonStringEnumConverter() }
        };

        /// <summary>Repair any invalid colour by substituting the glass preset's value.</summary>
        public void Normalize()
        {
            ThemeDefinition fallback = ThemeCatalog.BuiltIn("glass");

            if (string.IsNullOrWhiteSpace(Name)) Name = "glass";
            Background = Repair(Background, fallback.Background);
            Surface = Repair(Surface, fallback.Surface);
            SurfaceAlt = Repair(SurfaceAlt, fallback.SurfaceAlt);
            Border = Repair(Border, fallback.Border);
            Text = Repair(Text, fallback.Text);
            TextMuted = Repair(TextMuted, fallback.TextMuted);
            Accent = Repair(Accent, fallback.Accent);
            AccentAlt = Repair(AccentAlt, fallback.AccentAlt);
            Good = Repair(Good, fallback.Good);
            Warn = Repair(Warn, fallback.Warn);
            Bad = Repair(Bad, fallback.Bad);

            if (string.IsNullOrWhiteSpace(FontFamily)) FontFamily = fallback.FontFamily;
        }

        private static string Repair(string value, string fallback)
        {
            string normalized = AppSettings.NormalizeHexColor(value);
            return normalized.Length == 0 ? fallback : normalized;
        }

        public static ThemeDefinition FromJson(string json)
                {
                    if (string.IsNullOrWhiteSpace(json))
            {
                // No theme text at all: the glass preset, not a half-default shell.
                var fallback = new ThemeDefinition();
                fallback.Normalize();
                return fallback;
            }
                    ThemeDefinition theme = null;
                    try
                    {
                        theme = JsonSerializer.Deserialize<ThemeDefinition>(json, Options);
                    }
                    catch (JsonException)
                    {
                        theme = null;
                    }

                    if (theme == null)
                    {
                        theme = new ThemeDefinition();
                    }

                    theme.Normalize();
                    return theme;
                }

                /// <summary>
                /// Strict form for loading untrusted files: false when the JSON is
                /// unparseable, or when it declares no name at all. A theme that declares
                /// no name must not adopt "glass" by normalization and overwrite the
                /// built-in preset with a half-repaired default.
                /// </summary>
                public static bool TryFromJson(string json, out ThemeDefinition theme)
                {
                    theme = null;
                    if (string.IsNullOrWhiteSpace(json)) return false;

                    ThemeDefinition parsed;
                    try
                    {
                        parsed = JsonSerializer.Deserialize<ThemeDefinition>(json, Options);
                    }
                    catch (JsonException)
                    {
                        return false;
                    }

                    if (parsed == null) return false;

                    string declaredName = (parsed.Name ?? "").Trim();
                    if (declaredName.Length == 0) return false;

                    parsed.Normalize();
                    parsed.Name = declaredName;   // keep the name the file actually declared
                    theme = parsed;
                    return true;
                }

        public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        });
    }

    public static class ThemeCatalog
    {
        public const string DefaultThemeName = "glass";

        public static IReadOnlyList<string> BuiltInNames() => new[]
        {
            "glass", "softlight", "industrial", "editorial", "afterburner", "neon", "arctic"
        };

        /// <summary>Returns the named built-in, or the default preset when the name is unknown.</summary>
        public static ThemeDefinition BuiltIn(string name)
        {
            string key = (name ?? "").Trim().ToLowerInvariant();
            switch (key)
            {
                case "softlight": return SoftLight();
                case "industrial": return Industrial();
                case "editorial": return Editorial();
                case "afterburner": return Afterburner();
                case "neon": return Neon();
                case "arctic": return Arctic();
                default: return Glass();
            }
        }

        /// <summary>
        /// Built-ins plus every *.json in <paramref name="directory"/>. User files win on
        /// name collision, so shipping a tweaked glass.json overrides the built-in.
        /// A missing or unreadable directory is not an error.
        /// </summary>
        public static Dictionary<string, ThemeDefinition> LoadFrom(string directory)
        {
            var catalog = new Dictionary<string, ThemeDefinition>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in BuiltInNames())
            {
                catalog[name] = BuiltIn(name);
            }

            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                return catalog;
            }

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(directory, "*.json", SearchOption.TopDirectoryOnly)
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (IOException)
            {
                return catalog;
            }
            catch (UnauthorizedAccessException)
            {
                return catalog;
            }

            foreach (string file in files)
                        {
                            string text;
                            try
                            {
                                text = File.ReadAllText(file);
                            }
                            catch (IOException)
                            {
                                continue;
                            }
                            catch (UnauthorizedAccessException)
                            {
                                continue;
                            }

                            // Strict load: a malformed or nameless file leaves the built-in
                            // intact instead of silently replacing it with a repair default.
                            if (ThemeDefinition.TryFromJson(text, out ThemeDefinition theme))
                            {
                                catalog[theme.Name] = theme;
                            }
                        }

            return catalog;
        }

        private static ThemeDefinition Glass() => new ThemeDefinition
        {
            Name = "glass",
            IsDark = true,
            Background = "#030507",
            Surface = "#0A0F14",
            SurfaceAlt = "#111820",
            Border = "#1E2A36",
            Text = "#E8F0F6",
            TextMuted = "#6B7A8C",
            Accent = "#00D4FF",
            AccentAlt = "#00FFA3",
            FontFamily = "Segoe UI Variable, Segoe UI"
        };

        private static ThemeDefinition SoftLight() => new ThemeDefinition
        {
            Name = "softlight",
            IsDark = false,
            Background = "#F7F8FA",
            Surface = "#FFFFFF",
            SurfaceAlt = "#EEF1F5",
            Border = "#DCE2EA",
            Text = "#10151C",
            TextMuted = "#5C6773",
            Accent = "#2563EB",
            AccentAlt = "#059669",
            FontFamily = "Segoe UI"
        };

        private static ThemeDefinition Industrial() => new ThemeDefinition
        {
            Name = "industrial",
            IsDark = true,
            Background = "#0B0D0F",
            Surface = "#14181B",
            SurfaceAlt = "#1B2024",
            Border = "#2A3136",
            Text = "#D7DEE3",
            TextMuted = "#78868F",
            Accent = "#FF8A3D",
            AccentAlt = "#4ADE80",
            FontFamily = "Consolas"
        };

        private static ThemeDefinition Editorial() => new ThemeDefinition
        {
            Name = "editorial",
            IsDark = false,
            Background = "#FDFBF7",
            Surface = "#FFFFFF",
            SurfaceAlt = "#F4EFE6",
            Border = "#E3DACA",
            Text = "#241E17",
            TextMuted = "#6F6455",
            Accent = "#8C5A2B",
            AccentAlt = "#3F6212",
            FontFamily = "Georgia"
        };

        private static ThemeDefinition Afterburner() => new ThemeDefinition
        {
            Name = "afterburner",
            IsDark = true,
            Background = "#0A0A0C",
            Surface = "#141418",
            SurfaceAlt = "#1C1C22",
            Border = "#2E2E36",
            Text = "#F0F0F2",
            TextMuted = "#8A8A96",
            Accent = "#FF3B3B",
            AccentAlt = "#FF8A3D",
            FontFamily = "Segoe UI Variable, Segoe UI"
        };

        private static ThemeDefinition Neon() => new ThemeDefinition
        {
            Name = "neon",
            IsDark = true,
            Background = "#05030F",
            Surface = "#0D0A1A",
            SurfaceAlt = "#15112A",
            Border = "#2A2350",
            Text = "#F0ECFF",
            TextMuted = "#8B83B8",
            Accent = "#00F0FF",
            AccentAlt = "#FF2BD6",
            FontFamily = "Consolas"
        };

        private static ThemeDefinition Arctic() => new ThemeDefinition
        {
            Name = "arctic",
            IsDark = false,
            Background = "#F0F6FA",
            Surface = "#FFFFFF",
            SurfaceAlt = "#E4EEF5",
            Border = "#C9D9E6",
            Text = "#0B1A2A",
            TextMuted = "#4A6580",
            Accent = "#0077CC",
            AccentAlt = "#00A896",
            FontFamily = "Segoe UI Variable, Segoe UI"
        };
    }
}
