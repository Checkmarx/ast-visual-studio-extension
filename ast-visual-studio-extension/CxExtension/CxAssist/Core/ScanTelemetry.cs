using ast_visual_studio_extension.CxCLI;
using ast_visual_studio_extension.CxExtension.CxAssist.Core.Models;
using ast_visual_studio_extension.CxWrapper.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ast_visual_studio_extension.CxExtension.CxAssist.Core
{
    /// <summary>
    /// What one realtime scan reported, filled in by the scanner while it runs.
    /// </summary>
    internal sealed class ScanTelemetryContext
    {
        internal IReadOnlyList<Vulnerability> Findings { get; set; }
        internal Exception Failure { get; set; }

        /// <summary>True when the scan did not really run (for example an empty file); no event is sent.</summary>
        internal bool Skipped { get; set; }
    }

    /// <summary>
    /// Builds the one-event-per-scan analytics event and sends it.
    /// </summary>
    internal static class ScanTelemetry
    {
        internal const string TYPE_SCAN = "scan";
        internal const string SUB_TYPE_SCAN = "scantriggered";
        internal const string API_VERSION = "v2";

        private static readonly string[] ReportedSeverities = { "Critical", "High", "Medium", "Low", "Info" };

        /// <summary>Builds and sends the event for a finished scan. Never throws.</summary>
        internal static void Emit(ScannerType scanner, ScanTelemetryContext context, string sourceFilePath)
        {
            try
            {
                if (context == null || context.Skipped) return;

                string repoUrl = ResolveRepoUrl(sourceFilePath);
                TelemetryEvent telemetryEvent = context.Failure != null
                    ? BuildFailureEvent(scanner, context.Failure, repoUrl)
                    : BuildEvent(scanner, context.Findings, repoUrl);

                TelemetryService.Send(telemetryEvent);
            }
            catch
            {
                // Telemetry must never break scanning.
            }
        }

        internal static TelemetryEvent BuildEvent(ScannerType scanner, IEnumerable<Vulnerability> findings, string repoUrl)
        {
            Dictionary<string, int> counts = CountBySeverity(findings);
            int total = counts.Values.Sum();

            var telemetryEvent = NewScanEvent(scanner, repoUrl);
            telemetryEvent.Status = CxConstants.TELEMETRY_STATUS_SUCCESS;
            telemetryEvent.TotalCount = total;
            telemetryEvent.ProblemSeverity = string.Empty; // The design doc keeps scan severity empty for now.
            telemetryEvent.StatusResult = FormatSeverityCounts(counts);
            return telemetryEvent;
        }

        internal static TelemetryEvent BuildFailureEvent(ScannerType scanner, Exception failure, string repoUrl)
        {
            var telemetryEvent = NewScanEvent(scanner, repoUrl);
            telemetryEvent.Status = CxConstants.TELEMETRY_STATUS_FAILURE;
            telemetryEvent.StatusResult = LoginTelemetry.BuildFailureMessage("Scan failed", failure);
            return telemetryEvent;
        }

        /// <summary>Counts findings per reported severity. Malicious counts as Critical; Ok and Ignored are not counted.</summary>
        internal static Dictionary<string, int> CountBySeverity(IEnumerable<Vulnerability> findings)
        {
            var counts = ReportedSeverities.ToDictionary(severity => severity, severity => 0);
            if (findings == null) return counts;

            foreach (var finding in findings)
            {
                string severity = MapSeverity(finding?.Severity);
                if (severity != null) counts[severity]++;
            }

            return counts;
        }

        /// <summary>Formats <c>Critical=10, High=2, Medium=4, Low=8, Info=6</c>.</summary>
        internal static string FormatSeverityCounts(IDictionary<string, int> counts) =>
            string.Join(", ", ReportedSeverities.Select(severity => $"{severity}={counts[severity]}"));

        /// <summary>The most severe level that has at least one finding, or empty when there are none.</summary>
        internal static string HighestSeverity(IDictionary<string, int> counts) =>
            ReportedSeverities.FirstOrDefault(severity => counts[severity] > 0) ?? string.Empty;

        private static string MapSeverity(SeverityLevel? severity)
        {
            switch (severity)
            {
                case SeverityLevel.Malicious:
                case SeverityLevel.Critical: return "Critical";
                case SeverityLevel.High: return "High";
                case SeverityLevel.Medium: return "Medium";
                case SeverityLevel.Low: return "Low";
                case SeverityLevel.Info:
                case SeverityLevel.Unknown: return "Info";
                default: return null;
            }
        }

        private static TelemetryEvent NewScanEvent(ScannerType scanner, string repoUrl)
        {
            return new TelemetryEvent
            {
                Type = TYPE_SCAN,
                SubType = SUB_TYPE_SCAN,
                Engine = TelemetryService.MapEngine(scanner),
                RepoUrl = repoUrl,
                ApiVersion = API_VERSION,
                EventAttributes = new Dictionary<string, string> { { "apiVersion", API_VERSION } }
            };
        }

        private static string ResolveRepoUrl(string sourceFilePath)
        {
            if (string.IsNullOrWhiteSpace(sourceFilePath)) return null;
            return RepoUrlResolver.Resolve(System.IO.Path.GetDirectoryName(sourceFilePath));
        }
    }
}
