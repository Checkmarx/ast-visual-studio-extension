using ast_visual_studio_extension.CxCLI;
using ast_visual_studio_extension.CxWrapper.Models;
using System.Collections.Generic;
using Xunit;

namespace ast_visual_studio_extension_tests.cx_unit_tests.cx_wrapper_unit_test
{
    /// <summary>
    /// Checks the arguments that each scan builds for the Severity Threshold. No cx.exe is run.
    /// </summary>
    public class CxWrapperSeverityThresholdArgumentsTests
    {
        private const string SOURCE = "C:\\temp\\file.txt";
        private const string FLAG = "--severity-threshold";

        private static CxWrapper NewWrapper(string configuredThreshold = null)
        {
            // The API key only has to be non-empty; nothing is sent anywhere.
            var config = new CxConfig { ApiKey = "test-key", SeverityThreshold = configuredThreshold };
            return new CxWrapper(config, typeof(CxWrapperSeverityThresholdArgumentsTests));
        }

        private static void AssertThreshold(List<string> arguments, string expected)
        {
            int index = arguments.IndexOf(FLAG);
            Assert.True(index >= 0, "expected " + FLAG + " in: " + string.Join(" ", arguments));
            Assert.Equal(expected, arguments[index + 1]);
            Assert.Equal(1, arguments.FindAll(a => a == FLAG).Count);
        }

        [Theory]
        [InlineData("oss-realtime")]
        [InlineData("secrets-realtime")]
        [InlineData("iac-realtime")]
        [InlineData("containers-realtime")]
        public void RealtimeScan_ExplicitThreshold_IsAdded(string command)
        {
            var args = NewWrapper().BuildRealtimeScanArguments(command, SOURCE, null, null, "High");

            Assert.Equal(new[] { "scan", command, "-s", SOURCE }, args.GetRange(0, 4));
            AssertThreshold(args, "high");
        }

        [Theory]
        [InlineData("oss-realtime")]
        [InlineData("secrets-realtime")]
        [InlineData("iac-realtime")]
        [InlineData("containers-realtime")]
        public void RealtimeScan_ConfiguredThreshold_IsUsedWhenNoExplicitValue(string command)
        {
            var args = NewWrapper("Critical").BuildRealtimeScanArguments(command, SOURCE, null, null, null);

            AssertThreshold(args, "critical");
        }

        [Fact]
        public void RealtimeScan_ExplicitThreshold_WinsOverConfigured()
        {
            var args = NewWrapper("Critical").BuildRealtimeScanArguments("oss-realtime", SOURCE, null, null, "Low");

            AssertThreshold(args, "low");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("All")]
        [InlineData("garbage")]
        [InlineData("high --apikey x")]
        public void RealtimeScan_UnsetOrInvalidThreshold_AddsNothing(string threshold)
        {
            var args = NewWrapper().BuildRealtimeScanArguments("oss-realtime", SOURCE, null, null, threshold);

            Assert.DoesNotContain(FLAG, args);
            Assert.DoesNotContain("--apikey", args);
        }

        [Fact]
        public void RealtimeScan_KeepsIgnoredFileAndEngineArguments()
        {
            var args = NewWrapper().BuildRealtimeScanArguments("iac-realtime", SOURCE, "C:\\ignored.json", "docker", "Medium");

            Assert.Contains("--ignored-file-path", args);
            Assert.Contains("C:\\ignored.json", args);
            Assert.Contains("--engine", args);
            Assert.Contains("docker", args);
            AssertThreshold(args, "medium");
        }

        [Fact]
        public void Asca_FileScan_AddsThreshold()
        {
            var args = NewWrapper().BuildAscaArguments(SOURCE, false, "Medium");

            Assert.Equal(new[] { "scan", "asca", "--file-source", SOURCE }, args.GetRange(0, 4));
            AssertThreshold(args, "medium");
        }

        [Fact]
        public void Asca_ConfiguredThreshold_IsUsedWhenNoExplicitValue()
        {
            var args = NewWrapper("High").BuildAscaArguments(SOURCE, true, null);

            Assert.Contains("--asca-latest-version", args);
            AssertThreshold(args, "high");
        }

        [Fact]
        public void Asca_NoFileSource_UpdateOnlyCommand_HasNoThreshold()
        {
            var args = NewWrapper("High").BuildAscaArguments(null, true, "High");

            Assert.Contains("--asca-latest-version", args);
            Assert.DoesNotContain(FLAG, args);
        }

        [Fact]
        public void Asca_UnsetThreshold_AddsNothing()
        {
            var args = NewWrapper().BuildAscaArguments(SOURCE, false, null);

            Assert.DoesNotContain(FLAG, args);
        }
    }
}
