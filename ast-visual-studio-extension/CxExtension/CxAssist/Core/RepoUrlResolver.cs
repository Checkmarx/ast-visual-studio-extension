using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text.RegularExpressions;

namespace ast_visual_studio_extension.CxExtension.CxAssist.Core
{
    /// <summary>
    /// Finds the git remote of a folder and turns it into a safe https URL (no credentials, no ".git").
    /// Reads .git/config directly so no process is started.
    /// </summary>
    internal static class RepoUrlResolver
    {
        private static readonly Regex ScpLikeRemote =
            new Regex(@"^(?:[^@/\s]+@)?(?<host>[A-Za-z0-9.-]+):(?!//)(?<path>[^\s]+)$", RegexOptions.Compiled);
        private static readonly Regex WindowsPath = new Regex(@"^[A-Za-z]:[\\/]", RegexOptions.Compiled);
        private static readonly Regex OriginUrl =
            new Regex(@"\[remote\s+""origin""\][^\[]*?\burl\s*=\s*(?<url>[^\r\n]+)", RegexOptions.Singleline | RegexOptions.Compiled);

        private const int MAX_CACHE_ENTRIES = 100;

        private static readonly ConcurrentDictionary<string, string> Cache =
            new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Returns the sanitized origin URL of the git repository containing <paramref name="folder"/>,
        /// or null when there is none. Found URLs are cached per folder.
        /// </summary>
        internal static string Resolve(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return null;
            if (Cache.TryGetValue(folder, out string cached)) return cached;

            string url = ReadOriginUrl(folder);
            // A missing remote is not cached, so one added later is picked up without restarting VS.
            if (url == null) return null;

            if (Cache.Count >= MAX_CACHE_ENTRIES) Cache.Clear();
            Cache[folder] = url;
            return url;
        }

        /// <summary>
        /// Converts a git remote into https form without credentials. Returns null if it cannot be converted.
        /// </summary>
        internal static string Sanitize(string remote)
        {
            if (string.IsNullOrWhiteSpace(remote)) return null;
            string value = remote.Trim();

            if (WindowsPath.IsMatch(value)) return null;

            string host, path;
            if (value.Contains("://"))
            {
                if (!Uri.TryCreate(value, UriKind.Absolute, out Uri uri)) return null;
                if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != "ssh" && uri.Scheme != "git")
                    return null;

                // Port is kept only for http(s); an ssh/git port says nothing about the https location.
                bool keepPort = (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) && !uri.IsDefaultPort;
                host = keepPort ? $"{uri.Host}:{uri.Port}" : uri.Host;
                path = uri.AbsolutePath;
            }
            else
            {
                Match scp = ScpLikeRemote.Match(value);
                if (!scp.Success) return null;
                host = scp.Groups["host"].Value;
                path = scp.Groups["path"].Value;
            }

            path = path.Trim('/');
            if (path.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
                path = path.Substring(0, path.Length - 4);
            if (host.Length == 0 || path.Length == 0) return null;

            return $"https://{host}/{path}";
        }

        private static string ReadOriginUrl(string folder)
        {
            try
            {
                string gitConfig = FindGitConfig(folder);
                if (gitConfig == null) return null;

                Match match = OriginUrl.Match(File.ReadAllText(gitConfig));
                return match.Success ? Sanitize(match.Groups["url"].Value) : null;
            }
            catch
            {
                // Repo URL is optional; telemetry must not fail because of it.
                return null;
            }
        }

        private static string FindGitConfig(string folder)
        {
            var directory = new DirectoryInfo(folder);
            while (directory != null)
            {
                string candidate = Path.Combine(directory.FullName, ".git", "config");
                if (File.Exists(candidate)) return candidate;
                directory = directory.Parent;
            }
            return null;
        }
    }
}
