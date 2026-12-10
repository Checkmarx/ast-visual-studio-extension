using ast_visual_studio_extension.CxCLI;
using ast_visual_studio_extension.CxWrapper.Exceptions;
using ast_visual_studio_extension.CxWrapper.Models;
using Microsoft.VisualStudio.Shell;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ast_visual_studio_extension.CxExtension.CxAssist.Core
{
    /// <summary>
    /// Builds and sends the Login and Installation analytics events.
    /// Everything here is fire-and-forget and never throws into the login flow.
    /// </summary>
    internal static class LoginTelemetry
    {
        internal const string AUTH_METHOD_API_KEY = "APIKey";
        internal const string LOGIN_SUCCESS_MESSAGE = "Authentication successful.";
        internal const string INSTALL_SUCCESS_MESSAGE = "Plugin installed successfully.";

        private static int _installSendInProgress;
        private static int _launchLoginSent;
        private static int _failureSendInProgress;

        /// <summary>
        /// Call after a user-initiated sign-in succeeded. Sends the Login event, then the Installation event if still pending.
        /// </summary>
        internal static void OnLoginSucceeded(CxConfig config)
        {
            Interlocked.Exchange(ref _launchLoginSent, 1);
            RunInBackground(async () =>
            {
                await TelemetryService.SendAsync(BuildLoginEvent(success: true, failure: null), config);
                await SendPendingFailuresAsync(config);
                await SendInstallationEventIfPendingAsync(config);
            });
        }

        /// <summary>
        /// Call after a user-initiated sign-in failed. The CLI cannot send without a valid credential,
        /// so the failure is kept and sent after the next successful sign-in.
        /// </summary>
        internal static void OnLoginFailed(CxConfig config, Exception failure)
        {
            RunInBackground(() =>
            {
                var failedEvent = BuildLoginEvent(success: false, failure: failure);
                PendingLoginFailures.Default.Add(failedEvent.EventAttributes["loginTimestamp"], failedEvent.StatusResult);
                return Task.CompletedTask;
            });
        }

        /// <summary>
        /// Call after a silent (startup) sign-in succeeded. Sends one Login event per Visual Studio launch, so the CLI
        /// creates its session id before the first scan event, then any pending failures and Installation event.
        /// The event is queued before this method returns, ahead of every scan event that follows.
        /// </summary>
        internal static void OnSilentAuthenticationSucceeded(CxConfig config)
        {
            bool sendLogin = Interlocked.Exchange(ref _launchLoginSent, 1) == 0;
            RunInBackground(async () =>
            {
                if (sendLogin)
                    await TelemetryService.SendAsync(BuildLoginEvent(success: true, failure: null), config);
                await SendPendingFailuresAsync(config);
                await SendInstallationEventIfPendingAsync(config);
            });
        }

        internal static TelemetryEvent BuildPendingFailureEvent(string attemptTime, string statusResult)
        {
            return new TelemetryEvent
            {
                Type = CxConstants.TELEMETRY_TYPE_AUTHENTICATION,
                SubType = CxConstants.TELEMETRY_TYPE_AUTHENTICATION,
                Status = CxConstants.TELEMETRY_STATUS_FAILURE,
                StatusResult = statusResult,
                EventAttributes = new Dictionary<string, string>
                {
                    { "authMethod", AUTH_METHOD_API_KEY },
                    { "loginTimestamp", attemptTime }
                }
            };
        }

        private static async Task SendPendingFailuresAsync(CxConfig config)
        {
            if (Interlocked.Exchange(ref _failureSendInProgress, 1) == 1) return;
            try
            {
                var pending = PendingLoginFailures.Default;
                foreach (var failure in pending.GetAll(DateTime.UtcNow))
                {
                    // Keep the rest for the next sign-in when the CLI refuses one, so order is preserved.
                    if (!await TelemetryService.SendAsync(BuildPendingFailureEvent(failure.Key, failure.Value), config)) break;
                    pending.RemoveOldest();
                }
            }
            finally
            {
                Interlocked.Exchange(ref _failureSendInProgress, 0);
            }
        }

        internal static TelemetryEvent BuildLoginEvent(bool success, Exception failure)
        {
            return new TelemetryEvent
            {
                Type = CxConstants.TELEMETRY_TYPE_AUTHENTICATION,
                SubType = CxConstants.TELEMETRY_TYPE_AUTHENTICATION,
                Status = success ? CxConstants.TELEMETRY_STATUS_SUCCESS : CxConstants.TELEMETRY_STATUS_FAILURE,
                StatusResult = success ? LOGIN_SUCCESS_MESSAGE : BuildFailureMessage("Authentication failed", failure),
                EventAttributes = new Dictionary<string, string>
                {
                    { "authMethod", AUTH_METHOD_API_KEY },
                    { "loginTimestamp", InstallationTracker.UtcNowIso() }
                }
            };
        }

        internal static TelemetryEvent BuildInstallationEvent(InstallationTracker tracker)
        {
            return new TelemetryEvent
            {
                Type = CxConstants.TELEMETRY_TYPE_INSTALL,
                SubType = "installation",
                Status = CxConstants.TELEMETRY_STATUS_SUCCESS,
                StatusResult = INSTALL_SUCCESS_MESSAGE,
                EventAttributes = new Dictionary<string, string>
                {
                    { "installationId", tracker.GetInstallationId() },
                    { "installationTimestamp", tracker.GetInstallationTimestamp() }
                }
            };
        }

        internal static string BuildFailureMessage(string prefix, Exception failure)
        {
            string reason = TelemetrySanitizer.SanitizeText(failure?.Message);
            string message = $"{prefix}. Reason: {(reason.Length == 0 ? "unknown" : reason)}";
            string errorCode = failure is CxException cxException ? cxException.ExitCode.ToString() : "N/A";
            return message + $", Error Code: {errorCode}";
        }

        private static async Task SendInstallationEventIfPendingAsync(CxConfig config)
        {
            var tracker = InstallationTracker.Default;
            if (tracker.IsInstallationEventSent) return;

            // Two sign-ins can finish at the same moment during startup; only one may send.
            if (Interlocked.Exchange(ref _installSendInProgress, 1) == 1) return;
            try
            {
                if (tracker.IsInstallationEventSent) return;
                if (await TelemetryService.SendAsync(BuildInstallationEvent(tracker), config))
                    tracker.MarkInstallationEventSent();
            }
            finally
            {
                Interlocked.Exchange(ref _installSendInProgress, 0);
            }
        }

        private static void RunInBackground(Func<Task> work)
        {
            _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                try
                {
                    await work();
                }
                catch
                {
                    // Telemetry must never break sign-in.
                }
            });
        }
    }
}
