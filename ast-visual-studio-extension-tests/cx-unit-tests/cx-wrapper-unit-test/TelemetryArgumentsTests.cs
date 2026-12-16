using ast_visual_studio_extension.CxCLI;
using ast_visual_studio_extension.CxWrapper.Models;
using System.Collections.Generic;
using Xunit;

namespace ast_visual_studio_extension_tests.cx_unit_tests.cx_wrapper_unit_test
{
    public class TelemetryArgumentsTests
    {
        private static string ValueOf(List<string> args, string flag)
        {
            int index = args.IndexOf(flag);
            return index >= 0 && index + 1 < args.Count ? args[index + 1] : null;
        }

        [Fact]
        public void BuildTelemetryArguments_AlwaysSendsRequiredFlags()
        {
            var args = CxWrapper.BuildTelemetryArguments(new TelemetryEvent
            {
                AiProvider = "Copilot",
                Type = "click",
                SubType = "fixWithAIChat",
                Engine = "Oss",
                ProblemSeverity = "High",
                TotalCount = 3
            });

            Assert.Equal("telemetry", args[0]);
            Assert.Equal("ai", args[1]);
            Assert.Equal("Copilot", ValueOf(args, "--ai-provider"));
            Assert.Equal("click", ValueOf(args, "--type"));
            Assert.Equal("fixWithAIChat", ValueOf(args, "--sub-type"));
            Assert.Equal("Oss", ValueOf(args, "--engine"));
            Assert.Equal("High", ValueOf(args, "--problem-severity"));
            Assert.Equal("3", ValueOf(args, "--total-count"));
        }

        [Fact]
        public void BuildTelemetryArguments_EmptyRequiredValues_AreSentAsExplicitEmptyArguments()
        {
            var args = CxWrapper.BuildTelemetryArguments(new TelemetryEvent { Type = "scan", SubType = "scantriggered" });

            Assert.Equal("\"\"", ValueOf(args, "--ai-provider"));
            Assert.Equal("\"\"", ValueOf(args, "--scan-type"));
            Assert.Equal("\"\"", ValueOf(args, "--status"));
        }

        [Fact]
        public void BuildTelemetryArguments_OmitsEmptyOptionalFlags()
        {
            var args = CxWrapper.BuildTelemetryArguments(new TelemetryEvent { Type = "click" });

            Assert.DoesNotContain("--status-result", args);
            Assert.DoesNotContain("--agent-version", args);
            Assert.DoesNotContain("--cx-plugin-version", args);
            Assert.DoesNotContain("--plugin-type", args);
            Assert.DoesNotContain("--repo-url", args);
            Assert.DoesNotContain("--api-version", args);
            Assert.DoesNotContain("--event-attributes", args);
        }

        [Fact]
        public void BuildTelemetryArguments_SendsOptionalFlagsWhenSet()
        {
            var args = CxWrapper.BuildTelemetryArguments(new TelemetryEvent
            {
                Type = "scan",
                StatusResult = "Critical=1, High=2",
                AgentVersion = "17.12.3",
                CxPluginVersion = "2.0.1",
                PluginType = "IDE",
                RepoUrl = "https://github.com/acme/repo",
                ApiVersion = "v2",
                EventAttributes = new Dictionary<string, string> { { "installationId", "visual-studio-1" } }
            });

            Assert.Equal("Critical=1, High=2", ValueOf(args, "--status-result"));
            Assert.Equal("17.12.3", ValueOf(args, "--agent-version"));
            Assert.Equal("2.0.1", ValueOf(args, "--cx-plugin-version"));
            Assert.Equal("IDE", ValueOf(args, "--plugin-type"));
            Assert.Equal("https://github.com/acme/repo", ValueOf(args, "--repo-url"));
            Assert.Equal("v2", ValueOf(args, "--api-version"));
            Assert.Equal("installationId=visual-studio-1", ValueOf(args, "--event-attributes"));
        }

        [Fact]
        public void FormatEventAttributes_JoinsPairsWithSemicolon()
        {
            var attributes = new Dictionary<string, string>
            {
                { "authMethod", "APIKey" },
                { "loginTimestamp", "2026-12-01T08:00:00Z" }
            };

            Assert.Equal("authMethod=APIKey;loginTimestamp=2026-12-01T08:00:00Z", CxWrapper.FormatEventAttributes(attributes));
        }

        [Fact]
        public void FormatEventAttributes_ReplacesSeparatorsAndDropsEmptyPairs()
        {
            var attributes = new Dictionary<string, string>
            {
                { "a=b", "x;y" },
                { "empty", "" },
                { "nullValue", null },
                { "", "novalue" }
            };

            Assert.Equal("a_b=x,y", CxWrapper.FormatEventAttributes(attributes));
        }

        [Fact]
        public void FormatEventAttributes_NullOrEmpty_ReturnsEmpty()
        {
            Assert.Equal(string.Empty, CxWrapper.FormatEventAttributes(null));
            Assert.Equal(string.Empty, CxWrapper.FormatEventAttributes(new Dictionary<string, string>()));
        }

        [Fact]
        public void FormatEventAttributes_DoubleQuotesAreReplaced()
        {
            string result = CxWrapper.FormatEventAttributes(new Dictionary<string, string> { { "reason", "bad \"x y\"" } });

            Assert.DoesNotContain("\"", result);
            Assert.Equal("reason=bad 'x y'", result);
        }
    }
}
