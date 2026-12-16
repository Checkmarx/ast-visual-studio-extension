using System.Text.RegularExpressions;

namespace ast_visual_studio_extension.CxExtension.CxAssist.Core
{
    /// <summary>
    /// Cleans free text (such as failure reasons) before it is put in an analytics event.
    /// </summary>
    internal static class TelemetrySanitizer
    {
        internal const int MAX_LENGTH = 256;
        private const string PATH_PLACEHOLDER = "<path>";
        private const string REDACTED = "[redacted]";

        private static readonly Regex BearerToken = new Regex(@"Bearer\s+[A-Za-z0-9._~+/=-]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex KeyValueSecret = new Regex(@"(api[_-]?key|token|password|passwd|secret)\s*[:=]\s*\S+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex LongOpaqueString = new Regex(@"[A-Za-z0-9_\-+/=.]{32,}", RegexOptions.Compiled);
        private static readonly Regex UrlCredentials = new Regex(@"([a-z][a-z0-9+.-]*://)[^\s/@]+@", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex Jwt = new Regex(@"\beyJ[\w-]+\.[\w-]+\.[\w-]+", RegexOptions.Compiled);
        private static readonly Regex WindowsPath = new Regex(@"\b[A-Za-z]:[\\/][^\s,;'""]*", RegexOptions.Compiled);
        private static readonly Regex UncPath = new Regex(@"\\\\[^\s,;'""]+", RegexOptions.Compiled);
        private static readonly Regex UnixPath = new Regex(@"(?<![\w:/.~-])~?/(?:[^\s,;:'""/]+/)+[^\s,;:'""/]*", RegexOptions.Compiled);
        private static readonly Regex LineBreaks = new Regex(@"[\r\n]+", RegexOptions.Compiled);

        /// <summary>
        /// Removes line breaks, redacts anything that looks like a token or key, and caps the length.
        /// </summary>
        internal static string SanitizeText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;

            // Quotes would break the command line built by Execution.BuildArguments.
            string clean = LineBreaks.Replace(text, " ").Replace("\"", "'").Trim();
            clean = UrlCredentials.Replace(clean, "$1***@");
            clean = Jwt.Replace(clean, REDACTED);
            clean = WindowsPath.Replace(clean, PATH_PLACEHOLDER);
            clean = UncPath.Replace(clean, PATH_PLACEHOLDER);
            clean = UnixPath.Replace(clean, PATH_PLACEHOLDER);
            clean = BearerToken.Replace(clean, REDACTED);
            clean = KeyValueSecret.Replace(clean, REDACTED);
            clean = LongOpaqueString.Replace(clean, REDACTED);

            return clean.Length > MAX_LENGTH ? clean.Substring(0, MAX_LENGTH) : clean;
        }
    }
}
