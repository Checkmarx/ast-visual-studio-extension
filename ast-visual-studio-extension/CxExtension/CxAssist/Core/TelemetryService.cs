using ast_visual_studio_extension.CxExtension.CxAssist.Core.Models;
using ast_visual_studio_extension.CxWrapper.Models;
using System.Collections.Generic;
using ast_visual_studio_extension.CxExtension.CxAssist.Realtime;
using ast_visual_studio_extension.CxExtension.Utils;
using Microsoft.VisualStudio.Shell;
using System;
using System.Threading.Tasks;

namespace ast_visual_studio_extension.CxExtension.CxAssist.Core
{
    /// <summary>
    /// Telemetry service for AI Security Companion button-click events.
    /// Mirrors JetBrains TelemetryService — fire-and-forget, never throws.
    /// </summary>
    internal static class TelemetryService
    {
        private const string DefaultAiProvider = "Copilot";
        private const string RemediationModeDevAssist = "DevAssist";
        private const string EventTypeClick = "click";
        private const string SubTypeFixWithAiChat = "fixWithAIChat";
        private const string SubTypeViewDetails = "viewDetails";
        private const string SubTypeIgnorePackage = "ignore";
        private const string SubTypeIgnoreAll = "ignoreAll";

        /// <summary>
        /// Sends the Remediation event for "Fix with Checkmarx One Assist".
        /// Call after the prompt was handed to the AI assistant, so the event reflects what happened.
        /// </summary>
        /// <param name="v">Finding being fixed.</param>
        /// <param name="delivered">True when the prompt reached the assistant.</param>
        /// <param name="failureReason">Why the prompt did not reach the assistant (ignored when delivered).</param>
        internal static void LogFixWithCxOneAssist(Vulnerability v, bool delivered, string failureReason = null)
        {
            if (v == null) return;
            Send(BuildRemediationEvent(v, delivered, failureReason,
                RepoUrlResolver.Resolve(SafeDirectoryName(v.FilePath))));
        }

        internal static TelemetryEvent BuildRemediationEvent(Vulnerability v, bool delivered, string failureReason, string repoUrl)
        {
            var telemetryEvent = new TelemetryEvent
            {
                AiProvider = DefaultAiProvider,
                Type = EventTypeClick,
                SubType = SubTypeFixWithAiChat,
                Engine = MapEngine(v.Scanner),
                TotalCount = 1,
                ProblemSeverity = NormalizeSeverity(v.Severity),
                RepoUrl = repoUrl,
                Status = delivered ? CxCLI.CxConstants.TELEMETRY_STATUS_SUCCESS : CxCLI.CxConstants.TELEMETRY_STATUS_FAILURE,
                StatusResult = delivered
                    ? "Remediation completed successfully."
                    : LoginTelemetry.BuildFailureMessage("Remediation failed", new InvalidOperationException(string.IsNullOrWhiteSpace(failureReason) ? "unknown" : failureReason)),
                EventAttributes = new Dictionary<string, string>
                {
                    { "vulnerabilityId", VulnerabilityIdFor(v) },
                    { "remediationMode", RemediationModeDevAssist }
                }
            };
            return telemetryEvent;
        }

        private static string SafeDirectoryName(string filePath)
        {
            try
            {
                return string.IsNullOrWhiteSpace(filePath) ? null : System.IO.Path.GetDirectoryName(filePath);
            }
            catch
            {
                return null;
            }
        }

        internal static void LogViewDetails(Vulnerability v) =>
            LogClickEvent(SubTypeViewDetails, v);

        internal static void LogIgnoreThis(Vulnerability v) =>
            LogClickEvent(SubTypeIgnorePackage, v);

        internal static void LogIgnoreAll(Vulnerability v) =>
            LogClickEvent(SubTypeIgnoreAll, v);

        private static void LogClickEvent(string subType, Vulnerability v)
        {
            if (v == null) return;
            Send(new TelemetryEvent
            {
                AiProvider = subType == SubTypeViewDetails ? DefaultAiProvider : null,
                Type = EventTypeClick,
                SubType = subType,
                Engine = MapEngine(v.Scanner),
                TotalCount = 1,
                ProblemSeverity = NormalizeSeverity(v.Severity),
                Status = CxCLI.CxConstants.TELEMETRY_STATUS_SUCCESS,
                StatusResult = ClickStatusResult(subType),
                RepoUrl = RepoUrlResolver.Resolve(SafeDirectoryName(v.FilePath)),
                EventAttributes = new Dictionary<string, string> { { "vulnerabilityId", VulnerabilityIdFor(v) } }
            });
        }

        private static string ClickStatusResult(string subType)
        {
            switch (subType)
            {
                case SubTypeViewDetails: return "Vulnerability details opened successfully.";
                case SubTypeIgnorePackage: return "Vulnerability ignored successfully.";
                case SubTypeIgnoreAll: return "All vulnerabilities of this type ignored successfully.";
                default: return string.Empty;
            }
        }

        private static readonly object QueueLock = new object();
        private static Task _queueTail = Task.CompletedTask;

        /// <summary>
        /// Runs the jobs one after another in the order they were enqueued. The CLI creates the session id
        /// on the login event, so a scan or click event must never overtake the login that precedes it.
        /// </summary>
        internal static Task<bool> Enqueue(Func<Task<bool>> job)
        {
            lock (QueueLock)
            {
                Task<bool> next = _queueTail.ContinueWith(_ => job(), TaskScheduler.Default).Unwrap();
                _queueTail = next;
                return next;
            }
        }

        /// <summary>
        /// Single entry point for analytics events. Queues the event (in order) and returns at once.
        /// Never throws and never blocks the caller.
        /// </summary>
        internal static void Send(TelemetryEvent telemetryEvent)
        {
            if (telemetryEvent == null) return;
            _ = SendAsync(telemetryEvent);
        }

        /// <summary>
        /// Same as <see cref="Send"/> but awaitable. Returns true only when the CLI accepted the event.
        /// The event is queued synchronously, so calling this before another send fixes their order.
        /// </summary>
        /// <param name="telemetryEvent">Event to send.</param>
        /// <param name="config">
        /// Credentials to use. Pass the config of a login in progress; when null, the saved settings are used.
        /// </param>
        internal static Task<bool> SendAsync(TelemetryEvent telemetryEvent, CxConfig config = null)
        {
            if (telemetryEvent == null) return Task.FromResult(false);
            return Enqueue(() => SendCoreAsync(telemetryEvent, config));
        }

        private static async Task<bool> SendCoreAsync(TelemetryEvent telemetryEvent, CxConfig config)
        {
            try
            {
                TelemetryContext.ApplyCommonFields(telemetryEvent);

                CxCLI.CxWrapper wrapper;
                if (config != null)
                {
                    wrapper = new CxCLI.CxWrapper(config, typeof(TelemetryService));
                }
                else
                {
                    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                    var package = RealtimeScannerHost.Package;
                    if (package == null) return false;
                    wrapper = CxUtils.GetCxWrapper(package, typeof(TelemetryService));
                }

                if (wrapper == null) return false;
                return await System.Threading.Tasks.Task.Run(() => wrapper.SendTelemetryEvent(telemetryEvent));
            }
            catch (Exception ex)
            {
                CxAssistOutputPane.WriteToOutputPane(
                    $"TelemetryService: failed to send {telemetryEvent.SubType} — {TelemetrySanitizer.SanitizeText(ex.Message)}");
                return false;
            }
        }

        internal static string MapEngine(ScannerType scanner)
        {
            switch (scanner)
            {
                case ScannerType.OSS: return "oss";
                case ScannerType.Secrets: return "secrets";
                case ScannerType.IaC: return "iac";
                case ScannerType.ASCA: return "asca";
                case ScannerType.Containers: return "containers";
                default: return "oss";
            }
        }

        /// <summary>
        /// The id analytics expects per engine: the CVE id for OSS and containers (falling back to
        /// <c>package@version</c> / <c>image:tag</c> when the finding has no CVE), the rule name for secrets.
        /// Other engines (and findings missing the data) fall back to the finding id.
        /// </summary>
        internal static string VulnerabilityIdFor(Vulnerability v)
        {
            bool hasPackage = !string.IsNullOrWhiteSpace(v.PackageName) && !string.IsNullOrWhiteSpace(v.PackageVersion);
            bool hasCve = !string.IsNullOrWhiteSpace(v.CveName);
            switch (v.Scanner)
            {
                case ScannerType.OSS when hasCve:
                case ScannerType.Containers when hasCve:
                    return v.CveName;
                case ScannerType.OSS when hasPackage:
                    return $"{v.PackageName}@{v.PackageVersion}";
                case ScannerType.Containers when hasPackage:
                    return $"{v.PackageName}:{v.PackageVersion}";
                case ScannerType.Secrets when !string.IsNullOrWhiteSpace(v.RuleName):
                    return v.RuleName;
                default:
                    return v.Id;
            }
        }

        private static string NormalizeSeverity(SeverityLevel severity)
        {
            switch (severity)
            {
                case SeverityLevel.Malicious: return "Critical";
                case SeverityLevel.Critical: return "Critical";
                case SeverityLevel.High: return "High";
                case SeverityLevel.Medium: return "Medium";
                case SeverityLevel.Low: return "Low";
                default: return "Info";
            }
        }
    }
}
