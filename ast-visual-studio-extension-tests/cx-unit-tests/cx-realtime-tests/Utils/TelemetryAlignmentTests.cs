using ast_visual_studio_extension.CxExtension.CxAssist.Core;
using ast_visual_studio_extension.CxWrapper.Models;
using Xunit;

namespace ast_visual_studio_extension_tests.cx_unit_tests.cx_realtime_tests.Utils
{
    public class TelemetryAlignmentTests
    {
        [Fact]
        public void ApplyCommonFields_AddsPluginNameAndKeepsExistingAttributes()
        {
            var telemetryEvent = new TelemetryEvent
            {
                EventAttributes = new System.Collections.Generic.Dictionary<string, string> { { "vulnerabilityId", "X-1" } }
            };

            TelemetryContext.ApplyCommonFields(telemetryEvent);

            Assert.Equal("Checkmarx One Assist", telemetryEvent.EventAttributes["pluginName"]);
            Assert.Equal("X-1", telemetryEvent.EventAttributes["vulnerabilityId"]);
            Assert.Equal("IDE", telemetryEvent.PluginType);
        }

        [Fact]
        public void ApplyCommonFields_CreatesAttributesWhenMissing()
        {
            var telemetryEvent = TelemetryContext.ApplyCommonFields(new TelemetryEvent());

            Assert.Equal("Checkmarx One Assist", telemetryEvent.EventAttributes["pluginName"]);
        }

        [Fact]
        public void StatusValues_MatchReferencePayloads()
        {
            Assert.Equal("success", ast_visual_studio_extension.CxCLI.CxConstants.TELEMETRY_STATUS_SUCCESS);
            Assert.Equal("failure", ast_visual_studio_extension.CxCLI.CxConstants.TELEMETRY_STATUS_FAILURE);
        }

        [Fact]
        public void ScanEvent_SendsApiVersionAsFlagAndAttribute()
        {
            var scanEvent = ScanTelemetry.BuildEvent(ScanTelemetryScanner(), null, null);

            Assert.Equal("v2", scanEvent.ApiVersion);
            Assert.Equal("v2", scanEvent.EventAttributes["apiVersion"]);
        }

        [Theory]
        [InlineData(@"cannot open C:\Users\jane\proj\file.cs now", "<path>")]
        [InlineData("cannot open /home/jane/proj/file.cs now", "<path>")]
        [InlineData("clone https://user:pw@host.com/a/b failed", "https://***@host.com/a/b")]
        public void SanitizeText_RemovesPathsAndUrlCredentials(string text, string expectedPart)
        {
            string clean = TelemetrySanitizer.SanitizeText(text);

            Assert.Contains(expectedPart, clean);
            Assert.DoesNotContain("jane", clean);
            Assert.DoesNotContain("pw@", clean);
        }

        private static ast_visual_studio_extension.CxExtension.CxAssist.Core.Models.ScannerType ScanTelemetryScanner() =>
            ast_visual_studio_extension.CxExtension.CxAssist.Core.Models.ScannerType.OSS;
    }
}
