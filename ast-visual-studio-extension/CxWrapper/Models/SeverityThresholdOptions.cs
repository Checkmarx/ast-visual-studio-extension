using System;

namespace ast_visual_studio_extension.CxWrapper.Models
{
    /// <summary>
    /// Severity threshold for the realtime scanners: only findings at or above the chosen level are returned.
    /// Maps the Settings dropdown to the CLI '--severity-threshold' value (critical, high, medium, low).
    /// </summary>
    public static class SeverityThresholdOptions
    {
        public const string All = "All";

        /// <summary>Dropdown entries, highest severity first. "All" means no threshold.</summary>
        public static readonly string[] Options = { All, "Critical", "High", "Medium", "Low" };

        /// <summary>
        /// Returns the CLI value for a dropdown/config value, or null when no threshold applies
        /// (null, empty, "All" or anything unrecognised). Only known levels ever reach the CLI.
        /// </summary>
        public static string ToCliValue(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            string trimmed = value.Trim();
            foreach (string option in Options)
            {
                if (option != All && option.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
                    return option.ToLowerInvariant();
            }

            return null;
        }

        /// <summary>Normalizes a stored value to a valid dropdown entry (defaults to "All").</summary>
        public static string Normalize(string value)
        {
            string cli = ToCliValue(value);
            if (cli == null)
                return All;

            foreach (string option in Options)
            {
                if (option.Equals(cli, StringComparison.OrdinalIgnoreCase))
                    return option;
            }

            return All;
        }
    }
}
