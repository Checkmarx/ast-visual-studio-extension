using ast_visual_studio_extension.CxExtension.CxAssist.Core;
using ast_visual_studio_extension.CxExtension.CxAssist.Core.Models;
using ast_visual_studio_extension.CxWrapper.Exceptions;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace ast_visual_studio_extension_tests.cx_unit_tests.cx_realtime_tests.Utils
{
    public class ScanTelemetryTests
    {
        private static List<Vulnerability> Findings(params SeverityLevel[] severities) =>
            severities.Select(severity => new Vulnerability { Severity = severity }).ToList();

        [Fact]
        public void BuildEvent_CountsPerSeverityAndPicksHighest()
        {
            var findings = Findings(
                SeverityLevel.High, SeverityLevel.High, SeverityLevel.Medium,
                SeverityLevel.Low, SeverityLevel.Low, SeverityLevel.Low, SeverityLevel.Info);

            var scanEvent = ScanTelemetry.BuildEvent(ScannerType.OSS, findings, "https://github.com/acme/repo");

            Assert.Equal("scan", scanEvent.Type);
            Assert.Equal("scantriggered", scanEvent.SubType);
            Assert.Equal("oss", scanEvent.Engine);
            Assert.Equal("success", scanEvent.Status);
            Assert.Equal(string.Empty, scanEvent.ProblemSeverity);
            Assert.Equal(7, scanEvent.TotalCount);
            Assert.Equal("Critical=0, High=2, Medium=1, Low=3, Info=1", scanEvent.StatusResult);
            Assert.Equal("https://github.com/acme/repo", scanEvent.RepoUrl);
            Assert.Equal("v2", scanEvent.EventAttributes["apiVersion"]);
        }

        [Fact]
        public void BuildEvent_ZeroFindings_IsStillASuccessfulScan()
        {
            var scanEvent = ScanTelemetry.BuildEvent(ScannerType.Secrets, new List<Vulnerability>(), null);

            Assert.Equal("success", scanEvent.Status);
            Assert.Equal(0, scanEvent.TotalCount);
            Assert.Equal(string.Empty, scanEvent.ProblemSeverity);
            Assert.Equal("Critical=0, High=0, Medium=0, Low=0, Info=0", scanEvent.StatusResult);
            Assert.Null(scanEvent.RepoUrl);
        }

        [Fact]
        public void BuildEvent_NullFindings_IsTreatedAsZero()
        {
            var scanEvent = ScanTelemetry.BuildEvent(ScannerType.IaC, null, null);

            Assert.Equal(0, scanEvent.TotalCount);
            Assert.Equal("iac", scanEvent.Engine);
        }

        [Fact]
        public void CountBySeverity_MaliciousIsCritical_UnknownIsInfo_OkAndIgnoredAreNotCounted()
        {
            var counts = ScanTelemetry.CountBySeverity(Findings(
                SeverityLevel.Malicious, SeverityLevel.Critical, SeverityLevel.Unknown,
                SeverityLevel.Ok, SeverityLevel.Ignored));

            Assert.Equal(2, counts["Critical"]);
            Assert.Equal(1, counts["Info"]);
            Assert.Equal(3, counts.Values.Sum());
        }

        [Theory]
        [InlineData(ScannerType.OSS, "oss")]
        [InlineData(ScannerType.Secrets, "secrets")]
        [InlineData(ScannerType.IaC, "iac")]
        [InlineData(ScannerType.ASCA, "asca")]
        [InlineData(ScannerType.Containers, "containers")]
        public void BuildEvent_MapsEveryEngine(ScannerType scanner, string expectedEngine)
        {
            Assert.Equal(expectedEngine, ScanTelemetry.BuildEvent(scanner, null, null).Engine);
        }

        [Fact]
        public void BuildFailureEvent_CarriesReasonAndCode()
        {
            var scanEvent = ScanTelemetry.BuildFailureEvent(ScannerType.ASCA, new CxException(3, "cli crashed"), null);

            Assert.Equal("failure", scanEvent.Status);
            Assert.Equal("Scan failed. Reason: cli crashed, Error Code: 3", scanEvent.StatusResult);
            Assert.Equal(0, scanEvent.TotalCount);
        }

        [Fact]
        public void BuildRemediationEvent_Delivered()
        {
            var finding = new Vulnerability
            {
                Id = "CVE-2021-44228",
                Scanner = ScannerType.OSS,
                Severity = SeverityLevel.Critical
            };

            var fixEvent = TelemetryService.BuildRemediationEvent(finding, delivered: true, failureReason: null, repoUrl: "https://github.com/acme/repo");

            Assert.Equal("click", fixEvent.Type);
            Assert.Equal("fixWithAIChat", fixEvent.SubType);
            Assert.Equal("Copilot", fixEvent.AiProvider);
            Assert.Equal("oss", fixEvent.Engine);
            Assert.Equal(1, fixEvent.TotalCount);
            Assert.Equal("Critical", fixEvent.ProblemSeverity);
            Assert.Equal("success", fixEvent.Status);
            Assert.Equal("Remediation completed successfully.", fixEvent.StatusResult);
            Assert.Equal("CVE-2021-44228", fixEvent.EventAttributes["vulnerabilityId"]);
            Assert.Equal("DevAssist", fixEvent.EventAttributes["remediationMode"]);
            Assert.Equal("https://github.com/acme/repo", fixEvent.RepoUrl);
        }

        [Fact]
        public void BuildRemediationEvent_NotDelivered_IsAFailureWithReason()
        {
            var finding = new Vulnerability { Id = "X-1", Scanner = ScannerType.Secrets, Severity = SeverityLevel.High };

            var fixEvent = TelemetryService.BuildRemediationEvent(finding, delivered: false, failureReason: "Copilot is not installed", repoUrl: null);

            Assert.Equal("failure", fixEvent.Status);
            Assert.Equal("Remediation failed. Reason: Copilot is not installed, Error Code: N/A", fixEvent.StatusResult);
        }

        [Fact]
        public void BuildRemediationEvent_NotDelivered_WithoutReason_SaysUnknown()
        {
            var fixEvent = TelemetryService.BuildRemediationEvent(new Vulnerability(), delivered: false, failureReason: null, repoUrl: null);

            Assert.Equal("Remediation failed. Reason: unknown, Error Code: N/A", fixEvent.StatusResult);
        }

        [Theory]
        [InlineData(ScannerType.OSS, "lodash", "4.17.15", null, null, "lodash@4.17.15")]
        [InlineData(ScannerType.Containers, "nginx", "1.25", null, null, "nginx:1.25")]
        [InlineData(ScannerType.OSS, "lodash", "4.17.15", null, "CVE-2020-8203", "CVE-2020-8203")]
        [InlineData(ScannerType.Containers, "ubuntu", "latest", null, "CVE-2015-3276", "CVE-2015-3276")]
        [InlineData(ScannerType.Secrets, null, null, "github-pat", "CVE-2020-8203", "github-pat")]
        [InlineData(ScannerType.OSS, null, null, null, null, "fallback-id")]
        [InlineData(ScannerType.IaC, "ignored", "1", null, "CVE-2020-8203", "fallback-id")]
        public void VulnerabilityIdFor_UsesTheIdAnalyticsExpectsPerEngine(
            ScannerType scanner, string package, string version, string ruleName, string cve, string expected)
        {
            var finding = new Vulnerability
            {
                Id = "fallback-id", Scanner = scanner, PackageName = package, PackageVersion = version,
                RuleName = ruleName, CveName = cve
            };

            Assert.Equal(expected, TelemetryService.VulnerabilityIdFor(finding));
        }
    }
}
