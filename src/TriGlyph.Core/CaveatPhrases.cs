using System;

namespace TriGlyph.Core
{
    /// <summary>
    /// The tray tooltip has 63 characters total: reading, unit, live/stale and
    /// the caveat all compete. A caveat the user cannot see is no caveat, so the
    /// known ones get a compact form that survives the budget.
    /// </summary>
    public static class CaveatPhrases
    {
        /// <summary>A short form of a source caveat, or null when there is none.</summary>
        public static string Shorten(string caveat)
        {
            if (string.IsNullOrWhiteSpace(caveat))
            {
                return null;
            }

            string c = caveat.ToLowerInvariant();

            if (c.Contains("motherboard") || c.Contains("thermal zone") || c.Contains("board"))
            {
                return "board not core";
            }

            if (c.Contains("hottest"))
            {
                return "hottest sensor";
            }

            if (c.Contains("highest"))
            {
                return "highest reading";
            }

            // Unknown caveat: keep the front, drop the tail - a truncated
            // beginning still tells the user something is qualified.
            string trimmed = caveat.Trim();
            return trimmed.Length <= 24 ? trimmed : trimmed.Substring(0, 23) + "…";
        }
    }
}