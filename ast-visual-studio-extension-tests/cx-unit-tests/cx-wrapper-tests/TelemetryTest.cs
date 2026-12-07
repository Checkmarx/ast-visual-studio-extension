using ast_visual_studio_extension.CxCLI;
using ast_visual_studio_extension.CxWrapper.Models;
using System;
using Xunit;

namespace ast_visual_studio_extension_tests.cx_unit_tests.cx_wrapper_tests
{
    [Collection("Cx Collection")]
    public class TelemetryTest : BaseTest
    {
        /// <summary>
        /// Test that TelemetryAIEvent executes without throwing an exception.
        /// Similar to JavaWrapper's TelemetryTest pattern - fire-and-forget, response not validated.
        /// </summary>
        [Fact]
        public void TestTelemetryAIEvent_DoesNotThrow()
        {
            var exception = Record.Exception(() =>
            {
                cxWrapper.TelemetryAIEvent(
                    aiProvider: "Copilot",
                    eventType: "click",
                    subType: "test-event",
                    engine: "sast",
                    problemSeverity: "high",
                    scanType: "",
                    status: "",
                    totalCount: 0
                );
            });

            Assert.Null(exception);
        }

        /// <summary>
        /// Test that TelemetryAIEvent handles null parameters gracefully.
        /// </summary>
        [Fact]
        public void TestTelemetryAIEvent_WithNullParameters_DoesNotThrow()
        {
            var exception = Record.Exception(() =>
            {
                cxWrapper.TelemetryAIEvent(
                    aiProvider: null,
                    eventType: null,
                    subType: null,
                    engine: null,
                    problemSeverity: null,
                    scanType: null,
                    status: null,
                    totalCount: 0
                );
            });

            Assert.Null(exception);
        }

        /// <summary>
        /// Test SendTelemetryEvent with the analytics fields; works with old and new CLIs (legacy fallback).
        /// </summary>
        [Fact]
        public void TestSendTelemetryEvent_DoesNotThrow()
        {
            var exception = Record.Exception(() =>
            {
                cxWrapper.SendTelemetryEvent(new TelemetryEvent
                {
                    AiProvider = "Copilot",
                    Type = "click",
                    SubType = "fixWithAIChat",
                    Engine = "Secrets",
                    ProblemSeverity = "High",
                    PluginType = "IDE"
                });
            });

            Assert.Null(exception);
        }

        /// <summary>
        /// Test fire-and-forget telemetry method does not throw.
        /// </summary>
        [Fact]
        public void TestTelemetryAIEventFireAndForget_DoesNotThrow()
        {
            var exception = Record.Exception(() =>
            {
                cxWrapper.TelemetryAIEventFireAndForget(
                    aiProvider: "Copilot",
                    eventType: "click",
                    subType: "test-event",
                    engine: "sast",
                    problemSeverity: "high",
                    scanType: "",
                    status: "",
                    totalCount: 0
                );
            });

            Assert.Null(exception);
        }
    }
}

