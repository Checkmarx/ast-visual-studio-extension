using System;

namespace ast_visual_studio_extension.CxWrapper.Models
{
    /// <summary>
    /// Severity threshold for the realtime scanners: only findings at or above the chosen level are returned.
    /// Maps the Settings dropdown to the CLI '--severity-threshold' value (info, low, medium, high, critical).
    /// </summary>
    public static class SeverityThresholdOptions
    {
        /// <summary>Level used when the user has not chosen one yet.</summary>
        public const string DEFAULT_LEVEL = "High";

        /// <summary>Dropdown entries, lowest severity first. Choosing "Info" shows everything.</summary>
        private static readonly string[] OptionValues = { "Info", "Low", "Medium", "High", "Critical" };

        /// <summary>Dropdown entries, lowest severity first. Returns a copy, so callers cannot change the shared list.</summary>
        public static string[] Options => (string[])OptionValues.Clone();

        /// <summary>
        /// Returns the CLI value for a dropdown/config value, or null when no threshold applies
        /// (null, empty or anything unrecognised). Only known levels ever reach the CLI.
        /// </summary>
        public static string ToCliValue(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            string trimmed = value.Trim();
            foreach (string option in OptionValues)
            {
                if (option.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
                    return option.ToLowerInvariant();
            }

            return null;
        }

        /// <summary>
        /// True when a finding of the given severity is at or above the threshold (so it should be shown).
        /// Used for the Ignored Findings tab, which is filtered in the UI only. Entries are never removed from
        /// the ignore file, so they reappear when the threshold is lowered.
        /// No threshold shows everything. "Malicious" is always shown (the CLI always returns malicious packages).
        /// A severity that cannot be classified is shown rather than hidden.
        /// </summary>
        public static bool MeetsThreshold(string findingSeverity, string threshold)
        {
            string cli = ToCliValue(threshold);
            if (cli == null)
                return true;

            int findingRank = Rank(findingSeverity);
            if (findingRank < 0)
                return true;

            return findingRank >= Rank(cli);
        }

        // Higher = more severe. -1 = not a graded severity (malicious or unknown).
        private static int Rank(string severity)
        {
            switch ((severity ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "critical": return 4;
                case "high": return 3;
                case "medium": return 2;
                case "low": return 1;
                case "info":
                case "informational": return 0;
                default: return -1;
            }
        }

        /// <summary>
        /// Helper text for the Settings page: which vulnerabilities the user will see at the given level.
        /// "Info" shows everything, "Critical" only Critical, and every other level that level and the ones above it.
        /// </summary>
        public static string Describe(string level)
        {
            string normalized = Normalize(level);
            int index = Array.IndexOf(OptionValues, normalized);
            string[] shown = new string[OptionValues.Length - index];
            Array.Copy(OptionValues, index, shown, 0, shown.Length);

            if (index == 0)
                return "You will see all vulnerabilities: " + JoinLevels(shown) + ".";

            if (shown.Length == 1)
                return "You will see only " + shown[0] + " vulnerabilities.";

            return "You will see " + JoinLevels(shown) + " vulnerabilities.";
        }

        // "Low, Medium, High and Critical"
        private static string JoinLevels(string[] levels)
        {
            if (levels.Length == 1)
                return levels[0];

            return string.Join(", ", levels, 0, levels.Length - 1) + " and " + levels[levels.Length - 1];
        }

        /// <summary>Normalizes a stored value to a valid dropdown entry (defaults to <see cref="DEFAULT_LEVEL"/>).</summary>
        public static string Normalize(string value)
        {
            string cli = ToCliValue(value);
            if (cli == null)
                return DEFAULT_LEVEL;

            foreach (string option in OptionValues)
            {
                if (option.Equals(cli, StringComparison.OrdinalIgnoreCase))
                    return option;
            }

            return DEFAULT_LEVEL;
        }
    }
}
