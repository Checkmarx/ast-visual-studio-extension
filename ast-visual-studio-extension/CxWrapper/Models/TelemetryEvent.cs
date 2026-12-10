using System.Collections.Generic;

namespace ast_visual_studio_extension.CxWrapper.Models
{
    /// <summary>
    /// One analytics event passed to <c>cx telemetry ai</c>. Empty optional fields are not sent.
    /// The CLI adds tenant, user, unique id and session id itself.
    /// </summary>
    public class TelemetryEvent
    {
        public string AiProvider { get; set; }
        public string Type { get; set; }
        public string SubType { get; set; }
        public string Engine { get; set; }
        public string ProblemSeverity { get; set; }
        public string ScanType { get; set; }
        public string Status { get; set; }
        public string StatusResult { get; set; }
        public int TotalCount { get; set; }
        public string AgentVersion { get; set; }
        public string CxPluginVersion { get; set; }
        public string PluginType { get; set; }
        public string RepoUrl { get; set; }
        public string ApiVersion { get; set; }

        /// <summary>Event-specific key/value pairs (installationId, authMethod, vulnerabilityId, ...).</summary>
        public IDictionary<string, string> EventAttributes { get; set; } = new Dictionary<string, string>();
    }
}
