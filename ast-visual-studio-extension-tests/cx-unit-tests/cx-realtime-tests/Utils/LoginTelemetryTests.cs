using ast_visual_studio_extension.CxExtension.CxAssist.Core;
using ast_visual_studio_extension.CxWrapper.Exceptions;
using System;
using System.Collections.Generic;
using Xunit;

namespace ast_visual_studio_extension_tests.cx_unit_tests.cx_realtime_tests.Utils
{
    public class LoginTelemetryTests
    {
        private sealed class InMemoryStore : ITelemetryStore
        {
            internal readonly Dictionary<string, string> Values = new Dictionary<string, string>();

            public string Get(string name) => Values.TryGetValue(name, out var value) ? value : null;

            public void Set(string name, string value) => Values[name] = value;
        }

        [Fact]
        public void InstallationId_IsCreatedOnceAndReused()
        {
            var store = new InMemoryStore();
            var first = new InstallationTracker(store);
            string id = first.GetInstallationId();

            Assert.StartsWith("visual-studio-", id);
            Assert.True(Guid.TryParse(id.Substring("visual-studio-".Length), out _));
            Assert.Equal(id, first.GetInstallationId());
            Assert.Equal(id, new InstallationTracker(store).GetInstallationId());
        }

        [Fact]
        public void InstallationTimestamp_IsStableUtcIso()
        {
            var tracker = new InstallationTracker(new InMemoryStore());
            string timestamp = tracker.GetInstallationTimestamp();

            Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z$", timestamp);
            Assert.Equal(timestamp, tracker.GetInstallationTimestamp());
        }

        [Fact]
        public void InstallationEventSent_IsFalseUntilMarked()
        {
            var store = new InMemoryStore();
            var tracker = new InstallationTracker(store);

            Assert.False(tracker.IsInstallationEventSent);
            tracker.MarkInstallationEventSent();

            Assert.True(tracker.IsInstallationEventSent);
            Assert.True(new InstallationTracker(store).IsInstallationEventSent);
        }

        [Fact]
        public void BuildInstallationEvent_CarriesIdAndTimestamp()
        {
            var tracker = new InstallationTracker(new InMemoryStore());

            var installEvent = LoginTelemetry.BuildInstallationEvent(tracker);

            Assert.Equal("install", installEvent.Type);
            Assert.Equal("success", installEvent.Status);
            Assert.Equal("Plugin installed successfully.", installEvent.StatusResult);
            Assert.Equal(tracker.GetInstallationId(), installEvent.EventAttributes["installationId"]);
            Assert.Equal(tracker.GetInstallationTimestamp(), installEvent.EventAttributes["installationTimestamp"]);
        }

        [Fact]
        public void BuildLoginEvent_Success()
        {
            var loginEvent = LoginTelemetry.BuildLoginEvent(success: true, failure: null);

            Assert.Equal("authentication", loginEvent.Type);
            Assert.Equal("success", loginEvent.Status);
            Assert.Equal("Authentication successful.", loginEvent.StatusResult);
            Assert.Equal("APIKey", loginEvent.EventAttributes["authMethod"]);
            Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z$", loginEvent.EventAttributes["loginTimestamp"]);
        }

        [Fact]
        public void BuildLoginEvent_Failure_IncludesReasonAndErrorCode()
        {
            var loginEvent = LoginTelemetry.BuildLoginEvent(success: false, failure: new CxException(2, "invalid credentials"));

            Assert.Equal("failure", loginEvent.Status);
            Assert.Equal("Authentication failed. Reason: invalid credentials, Error Code: 2", loginEvent.StatusResult);
        }

        [Fact]
        public void BuildLoginEvent_Failure_NeverLeaksTokens()
        {
            var failure = new Exception("request failed, Authorization: Bearer abc.def.ghi-123 rejected");

            var loginEvent = LoginTelemetry.BuildLoginEvent(success: false, failure: failure);

            Assert.DoesNotContain("abc.def.ghi", loginEvent.StatusResult);
            Assert.Contains("[redacted]", loginEvent.StatusResult);
        }

        [Fact]
        public void BuildFailureMessage_UnknownWhenNoReason()
        {
            Assert.Equal("Authentication failed. Reason: unknown, Error Code: N/A", LoginTelemetry.BuildFailureMessage("Authentication failed", null));
        }
    }
}
