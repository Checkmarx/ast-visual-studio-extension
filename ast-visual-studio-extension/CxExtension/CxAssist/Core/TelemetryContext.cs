using ast_visual_studio_extension.CxCLI;
using ast_visual_studio_extension.CxWrapper.Models;
using System;
using System.Diagnostics;

namespace ast_visual_studio_extension.CxExtension.CxAssist.Core
{
    /// <summary>
    /// Values that are the same for every analytics event sent from this Visual Studio session.
    /// </summary>
    internal static class TelemetryContext
    {
        /// <summary>Same value as the other Checkmarx plugins send for this extension.</summary>
        internal const string PLUGIN_NAME = "Checkmarx One Assist";

        private static readonly Lazy<string> _agentVersion = new Lazy<string>(ReadVisualStudioVersion);

        /// <summary>Version of the running Visual Studio (devenv.exe product version), or empty if unknown.</summary>
        internal static string AgentVersion => _agentVersion.Value;

        /// <summary>Version of this extension, the same value used for the --agent flag.</summary>
        internal static string CxPluginVersion => CxConstants.PLUGIN_VERSION;

        /// <summary>Fills the fields shared by every event.</summary>
        internal static TelemetryEvent ApplyCommonFields(TelemetryEvent telemetryEvent)
        {
            telemetryEvent.AgentVersion = AgentVersion;
            telemetryEvent.CxPluginVersion = CxPluginVersion;
            telemetryEvent.PluginType = CxConstants.PLUGIN_TYPE_IDE;
            if (telemetryEvent.EventAttributes == null)
                telemetryEvent.EventAttributes = new System.Collections.Generic.Dictionary<string, string>();
            telemetryEvent.EventAttributes["pluginName"] = PLUGIN_NAME;
            return telemetryEvent;
        }

        private static string ReadVisualStudioVersion()
        {
            try
            {
                using (var process = Process.GetCurrentProcess())
                {
                    return process.MainModule?.FileVersionInfo.ProductVersion ?? string.Empty;
                }
            }
            catch
            {
                // Version is optional; telemetry must not fail because of it.
                return string.Empty;
            }
        }
    }
}
