using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ast_visual_studio_extension.CxPreferences.Configuration
{
    /// <summary>
    /// Completes the OAuth (DCR) browser sign-in for the Checkmarx OAuth MCP entry outside Visual Studio by
    /// running mcp-remote's own client with the same arguments as the entry, so the tokens land in the same
    /// ~/.mcp-auth cache the VS-launched bridge reads. Signing in here avoids VS's ~60 s MCP initialization
    /// timeout, which a first-time browser sign-in inside VS can exceed.
    /// </summary>
    internal class McpOAuthSignIn
    {
        // Interactive browser sign-in (MFA included) cannot fit the 30 s CLI timeout; it is still bounded.
        internal static readonly TimeSpan SIGN_IN_TIMEOUT = TimeSpan.FromMinutes(3);
        private const int POLL_INTERVAL_MS = 1000;
        // How long the client gets to report that it opened the browser before the extension opens the URL itself.
        private static readonly TimeSpan BROWSER_OPEN_GRACE = TimeSpan.FromSeconds(3);
        private const string BROWSER_OPENED_MARKER = "Browser opened automatically";
        private const string BROWSER_FAILED_MARKER = "Could not open a browser";
        private static readonly Regex AuthorizationUrlPattern = new Regex(@"https?://\S+", RegexOptions.Compiled);

        /// <summary>
        /// Reads the authorization URL mcp-remote prints ("Please authorize this client by visiting: &lt;url&gt;").
        /// Only http(s) URLs are accepted because the result is handed to the shell.
        /// </summary>
        internal static bool TryExtractAuthorizationUrl(string line, out string url)
        {
            url = null;
            if (string.IsNullOrWhiteSpace(line))
                return false;

            Match match = AuthorizationUrlPattern.Match(line);
            if (!match.Success || !match.Value.Contains("auth"))
                return false;

            if (!Uri.TryCreate(match.Value, UriKind.Absolute, out Uri uri)
                || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
                return false;

            url = uri.AbsoluteUri;
            return true;
        }

        internal static bool TryBuildArguments(string mcpUrl, out string arguments)
        {
            arguments = null;
            // Checked again here (not only when the URL was resolved) because it goes on a cmd.exe command line.
            if (!McpInstallService.IsSafeOAuthMcpUrl(mcpUrl))
                return false;

            arguments = "/d /s /c \"npx -y -p " + McpConfigManager.MCP_REMOTE_PACKAGE + " mcp-remote-client " + mcpUrl
                + " --transport http-first --header " + McpConfigManager.ORIGIN_HEADER + "\"";
            return true;
        }

        private readonly McpRemoteSessionCache _sessionCache;

        public McpOAuthSignIn() : this(new McpRemoteSessionCache())
        {
        }

        internal McpOAuthSignIn(McpRemoteSessionCache sessionCache)
        {
            _sessionCache = sessionCache;
        }

        public virtual Task<McpInstallResult> SignInAsync(string mcpUrl)
        {
            return Task.Run(() => SignIn(mcpUrl));
        }

        private McpInstallResult SignIn(string mcpUrl)
        {
            if (!TryBuildArguments(mcpUrl, out string arguments))
                return Failure("Cannot start the MCP sign-in for this server URL.");

            // A cached session (refreshed by mcp-remote on its own) means the user is already signed in.
            if (_sessionCache.HasValidSession(mcpUrl))
                return Success(mcpUrl, "You are already signed in to the Checkmarx MCP server. The MCP tools are ready in Copilot Chat.");

            DateTime startedUtc = DateTime.UtcNow.AddSeconds(-1);
            var startInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            try
            {
                using (Process process = Process.Start(startInfo))
                {
                    if (process == null)
                        return Failure("Could not start the MCP sign-in.");

                    // Drain both pipes so the child never blocks. The client reports whether it managed to open the
                    // browser; when it did not, the extension opens the authorization URL itself.
                    var watcher = new BrowserWatcher();
                    process.OutputDataReceived += (_, args) => watcher.OnLine(args.Data);
                    process.ErrorDataReceived += (_, args) => watcher.OnLine(args.Data);
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();

                    // The client may stay running after the browser step, so success is read from the token cache
                    // mcp-remote writes once the sign-in completes, not only from the process exit.
                    DateTime deadlineUtc = DateTime.UtcNow + SIGN_IN_TIMEOUT;
                    while (DateTime.UtcNow < deadlineUtc)
                    {
                        bool exited = process.WaitForExit(POLL_INTERVAL_MS);
                        watcher.OpenBrowserIfNeeded();

                        if (_sessionCache.HasValidSession(mcpUrl, startedUtc))
                        {
                            if (!exited)
                                KillProcessTree(process.Id);
                            return Success(mcpUrl, "Login successful. The Checkmarx MCP tools are ready in Copilot Chat.");
                        }

                        if (exited)
                        {
                            return process.ExitCode == 0
                                ? Success(mcpUrl, "Login successful. The Checkmarx MCP tools are ready in Copilot Chat.")
                                : Failure("The MCP sign-in did not complete (exit code " + process.ExitCode + ")." + watcher.Describe() + " Click Install MCP to try again.");
                        }
                    }

                    KillProcessTree(process.Id);
                    return Failure("The browser sign-in was not completed within "
                        + SIGN_IN_TIMEOUT.TotalMinutes + " minutes." + watcher.Describe() + " Click Install MCP to try again.");
                }
            }
            catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException)
            {
                Debug.WriteLine($"MCP sign-in could not start: {ex.Message}");
                return Failure("Could not start the MCP sign-in: " + ex.Message);
            }
        }

        private static bool TryOpenInBrowser(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
                return true;
            }
            catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException)
            {
                Debug.WriteLine($"Could not open the MCP sign-in URL: {ex.Message}");
                return false;
            }
        }

        /// <summary>Tracks the client's output (written on pipe threads) and opens the sign-in URL if the client did not.</summary>
        private sealed class BrowserWatcher
        {
            private readonly object _lock = new object();
            private string _url;
            private DateTime _urlSeenUtc;
            private bool _browserOpened;
            private bool _browserFailed;
            private bool _fallbackTried;

            public void OnLine(string line)
            {
                if (line == null)
                    return;

                lock (_lock)
                {
                    if (line.Contains(BROWSER_OPENED_MARKER))
                        _browserOpened = true;
                    else if (line.Contains(BROWSER_FAILED_MARKER))
                        _browserFailed = true;
                    else if (_url == null && TryExtractAuthorizationUrl(line, out string url))
                    {
                        _url = url;
                        _urlSeenUtc = DateTime.UtcNow;
                    }
                }
            }

            public void OpenBrowserIfNeeded()
            {
                string url;
                lock (_lock)
                {
                    if (_fallbackTried || _browserOpened || _url == null)
                        return;
                    if (!_browserFailed && DateTime.UtcNow - _urlSeenUtc < BROWSER_OPEN_GRACE)
                        return;

                    _fallbackTried = true;
                    url = _url;
                }

                TryOpenInBrowser(url);
            }

            /// <summary>Appended to a failure so the user can finish the sign-in by hand.</summary>
            public string Describe()
            {
                lock (_lock)
                    return _url == null ? "" : " Sign-in URL: " + _url + ".";
            }
        }

        // Killing cmd.exe alone would leave node (and its OAuth callback port) running.
        private static void KillProcessTree(int processId)
        {
            var startInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "taskkill.exe"), "/T /F /PID " + processId)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };

            try
            {
                using (Process killer = Process.Start(startInfo))
                    killer?.WaitForExit(10000);
            }
            catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException)
            {
                Debug.WriteLine($"Failed to stop the MCP sign-in process: {ex.Message}");
            }
        }

        private static McpInstallResult Success(string mcpUrl, string message)
        {
            return new McpInstallResult { Success = true, McpUrl = mcpUrl, Message = message };
        }

        private static McpInstallResult Failure(string message)
        {
            return new McpInstallResult { Success = false, Message = message };
        }
    }
}
