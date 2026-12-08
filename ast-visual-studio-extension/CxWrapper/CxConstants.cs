namespace ast_visual_studio_extension.CxCLI
{
    public static class CxConstants
    {
        /** GENERAL **/
        public static string EXTENSION_AGENT => $"Visual Studio_{PLUGIN_VERSION}";

        private static readonly System.Lazy<string> _pluginVersion = new System.Lazy<string>(ReadPluginVersion);

        /// <summary>Marketplace version of this extension, as stamped into the installed VSIX manifest.</summary>
        public static string PLUGIN_VERSION => _pluginVersion.Value;

        // The assembly version is fixed at 1.0.0; only the VSIX manifest carries the released version.
        private static string ReadPluginVersion()
        {
            try
            {
                string directory = System.IO.Path.GetDirectoryName(typeof(CxConstants).Assembly.Location);
                string manifestPath = System.IO.Path.Combine(directory ?? string.Empty, "extension.vsixmanifest");
                if (System.IO.File.Exists(manifestPath))
                {
                    var manifest = new System.Xml.XmlDocument();
                    manifest.Load(manifestPath);
                    string version = manifest.SelectSingleNode("//*[local-name()='Identity']/@Version")?.Value;
                    if (!string.IsNullOrWhiteSpace(version)) return version;
                }
            }
            catch
            {
                // Fall back to the assembly version; the agent flag must not fail because of it.
            }

            return typeof(CxConstants).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        }

        public static string LIMIT_FILTER => "limit=10000";
        public static string JSON_FORMAT_VALUE => "json";
        public static string FILTER_SCANS_FOR_BRANCH => "project-id={0},branch={1},limit=10000,statuses=Completed";
        public static string IDE_SCANS_KEY = "scan.config.plugins.ideScans";
        public static string AI_MCP_SERVER_KEY = "scan.config.plugins.aiMcpServer";
        /// <summary>Tenant flag for DevAssist product entitlement (utils tenant JSON). Absent key → entitled (fail-open). Align with product/backend when keys are finalized.</summary>
        public static string DEV_ASSIST_LICENSE_KEY = "scan.config.plugins.devAssistLicense";
        /// <summary>Tenant flag for One Assist product entitlement (utils tenant JSON). Absent key → entitled (fail-open). Align with product/backend when keys are finalized.</summary>
        public static string ONE_ASSIST_LICENSE_KEY = "scan.config.plugins.oneAssistLicense";
        public static string ASCA_ENGINE_STARTED_MESSAGE = "AI Secure Coding Assistant Engine started.";

        /** CLI COMMANDS **/
        public static string CLI_AUTH_CMD => "auth";
        public static string CLI_VALIDATE_CMD => "validate";
        public static string CLI_RESULTS_CMD => "results";
        public static string CLI_PROJECT_CMD => "project";
        public static string CLI_LIST_CMD => "list";
        public static string CLI_BRANCHES_CMD => "branches";
        public static string CLI_SCAN_CMD => "scan";
        public static string CLI_ASCA_CMD => "asca";
        public static string CLI_SHOW_CMD => "show";
        public static string CLI_GET_STATES_CMD => "get-states";
        public static string CLI_TRIAGE_CMD => "triage";
        public static string CLI_UPDATE_CMD => "update";
        public static string CLI_CODEBASHING_CMD => "codebashing";
        public static string CLI_CREATE_CMD => "create";
        public static string CLI_CANCEL_CMD => "cancel";
        public static string CLI_UTILS_CMD = "utils";
        public static string CLI_TENANT_CMD = "tenant";
        public static string CLI_LEARN_MORE_CMD = "learn-more";

        /** REALTIME SCANNER CLI SUBCOMMANDS **/
        public static string CLI_OSS_REALTIME_CMD => "oss-realtime";
        public static string CLI_IAC_REALTIME_CMD => "iac-realtime";
        public static string CLI_SECRETS_REALTIME_CMD => "secrets-realtime";
        public static string CLI_CONTAINERS_REALTIME_CMD => "containers-realtime";

        /** TELEMETRY CLI COMMANDS **/
        public static string CLI_TELEMETRY_CMD => "telemetry";
        public static string CLI_TELEMETRY_AI_CMD => "ai";


        /** CLI FLAGS **/
        public static string FLAG_API_KEY => "--apikey";
        public static string FLAG_SCAN_ID => "--scan-id";
        public static string FLAG_FILE_SOURCE => "--file-source";
        public static string FLAG_ASCA_LATEST_VERSION => "--asca-latest-version";
        public static string FLAG_REPORT_FORMAT => "--report-format";
        public static string FLAG_OUTPUT_NAME => "--output-name";
        public static string FLAG_OUTPUT_PATH => "--output-path";
        public static string FLAG_FILTER => "--filter";
        public static string FLAG_FORMAT => "--format";
        public static string FLAG_PROJECT_ID => "--project-id";
        public static string FLAG_PROJECT_NAME => "--project-name";
        public static string FLAG_SIMILARITY_ID => "--similarity-id";
        public static string FLAG_SCAN_TYPE => "--scan-type";
        public static string FLAG_STATE => "--state";
        public static string FLAG_ALL => "--all";
        public static string FLAG_COMMENT => "--comment";
        public static string FLAG_SEVERITY => "--severity";
        public static string FLAG_DEBUG => "--debug";
        public static string FLAG_LANGUAGE => "--language";
        public static string FLAG_VULNERABILITY_TYPE => "--vulnerability-type";
        public static string FLAG_CWE_ID => "--cwe-id";
        public static string FLAG_SCAN_INFO_FORMAT => "--scan-info-format";
        public static string FLAG_BRANCH => "--branch";
        public static string FLAG_FILE_FILTER => "--file-filter";
        public static string FLAG_SAST_PRESET_NAME => "--sast-preset-name";
        public static string FLAG_AGENT => "--agent";
        public static string FLAG_SOURCE => "-s";
        public static string FLAG_ASYNC => "--async";
        public static string FLAG_INCREMENTAL => "--sast-incremental";
        public static string FLAG_RESUBMIT => "--resubmit";
        public static string FLAG_QUERY_ID => "--query-id";

        /** REALTIME SCANNER FLAGS **/
        public static string FLAG_IGNORED_FILE_PATH => "--ignored-file-path";
        public static string FLAG_ENGINE => "--engine";

        /** CONTAINER ENGINE NAMES **/
        public static string DOCKER => "docker";
        public static string PODMAN => "podman";

        /** TELEMETRY FLAGS **/
        public static string FLAG_AI_PROVIDER => "--ai-provider";
        public static string FLAG_TYPE => "--type";
        public static string FLAG_SUB_TYPE => "--sub-type";
        public static string FLAG_PROBLEM_SEVERITY => "--problem-severity";
        public static string FLAG_STATUS => "--status";
        public static string FLAG_TOTAL_COUNT => "--total-count";
        public static string FLAG_STATUS_RESULT => "--status-result";
        public static string FLAG_AGENT_VERSION => "--agent-version";
        public static string FLAG_CX_PLUGIN_VERSION => "--cx-plugin-version";
        public static string FLAG_PLUGIN_TYPE => "--plugin-type";
        public static string FLAG_REPO_URL => "--repo-url";
        public static string FLAG_API_VERSION => "--api-version";
        public static string FLAG_EVENT_ATTRIBUTES => "--event-attributes";
        public static string TELEMETRY_UNKNOWN_FLAG_MARKER => "unknown flag: --";
        public static int TELEMETRY_TIMEOUT_MS => 30000;
        public static string PLUGIN_TYPE_IDE => "IDE";
        public static string TELEMETRY_TYPE_INSTALL => "install";
        public static string TELEMETRY_TYPE_AUTHENTICATION => "authentication";
        public static string TELEMETRY_STATUS_SUCCESS => "Success";
        public static string TELEMETRY_STATUS_FAILURE => "Failure";


        /** EXCEPTIONS **/
        public static string EXCEPTION_CREDENTIALS_NOT_SET => "Credentials are not set";

        /** LOGGING **/
        public static string LOG_RUNNING_AUTH_VALIDATE_CMD => "Initialized authentication validation command";
        public static string LOG_RUNNING_ASCA_SCAN_CMD => "Running ASCA scan on file: {0}";
        public static string LOG_RUNNING_ASCA_UPDATE_CMD => "Running ASCA update version";
        public static string LOG_RUNNING_GET_RESULTS_CMD => "Retrieving the scan result for scan id {0}...";
        public static string LOG_RUNNING_GET_PROJECTS_CMD => "Getting projects...";
        public static string LOG_RUNNING_GET_BRANCHES_CMD => "Getting branches for project id {0}...";
        public static string LOG_RUNNING_GET_SCANS_FOR_BRANCH_CMD => "Getting scans for branch {0}...";
        public static string LOG_RUNNING_GET_SCANS_CMD => "Getting scans...";
        public static string LOG_RUNNING_GET_SCAN_DETAILS_CMD => "Retrieving details for scan id {0}...";
        public static string LOG_RUNNING_TRIAGE_UPDATE_CMD => "Executing 'triage update' command using the CLI...";
        public static string LOG_RUNNING_TRIAGE_UPDATE_INFO_CMD => "Updating the similarityId {0} with state {1} and severity {2}...";
        public static string LOG_RUNNING_TRIAGE_SHOW_CMD => "Executing 'triage show' command using the CLI...";
        public static string LOG_RUNNING_TRIAGE_SHOW_INFO_CMD => "Fetching the list of predicates for projectId {0} , similarityId {1} and scan-type {2}...";
        public static string LOG_RUNNING_TRIAGE_GET_STATES_CMD => "Executing 'triage get states' command using the CLI...";
        public static string LOG_RUNNING_TRIAGE_GET_STATES_INFO_CMD => "Fetching the list of states...";
        public static string LOG_RUNNING_CODEBASHING_CMD => "Fetching codebashing link...";
        public static string LOG_RUNNING_SCAN_CREATE_CMD => "Executing 'scan create' command using the CLI...";
        public static string LOG_RUNNING_SCAN_CANCEL_CMD => "Executing 'scan cancel' command using the CLI...";
        public static string LOG_RUNNING_PROJECT_SHOW_CMD => "Retrieving details for project id: {0}...";
        public static string LOG_RUNNING_TENANT_SETTINGS_CMD => "Getting tenant settings...";
        public static string LOG_RUNNING_AI_MCP_SERVER_ENABLED_CMD => "Checking AI MCP Server enabled status...";
        public static string LOG_CLI_COMMAND_EXECUTING => "Executing CLI command: {0}";
        public static string LOG_CLI_COMMAND_COMPLETED => "CLI command completed with result length: {0}";
        public static string LOG_CLI_COMMAND_ERROR => "CLI command failed: {0}";

        /** REALTIME SCANNER LOGGING **/
        public static string LOG_RUNNING_OSS_REALTIME_SCAN_CMD => "Executing 'scan oss-realtime' command using the CLI...";
        public static string LOG_RUNNING_IAC_REALTIME_SCAN_CMD => "Executing 'scan iac-realtime' command using the CLI...";
        public static string LOG_RUNNING_SECRETS_REALTIME_SCAN_CMD => "Executing 'scan secrets-realtime' command using the CLI...";
        public static string LOG_RUNNING_CONTAINERS_REALTIME_SCAN_CMD => "Executing 'scan containers-realtime' command using the CLI...";
        public static string LOG_CHECKING_ENGINE_EXIST => "Checking if container engine '{0}' is installed...";

        /** TELEMETRY LOGGING **/
        public static string LOG_RUNNING_TELEMETRY_AI_CMD => "Executing telemetry AI event with provider: {0}, type: {1}, subType: {2}";
        public static string LOG_TELEMETRY_LEGACY_MODE => "Telemetry: CLI does not support the analytics flags; using the legacy event format for this session.";

        /** FILE EXTENSIONS **/
        public static string EXTENSION_JSON => ".json";

        /** SCAN STATUS **/
        public static string SCAN_RUNNING => "running";
        public static string SCAN_PARTIAL => "partial";
        public static string SCAN_COMPLETED => "completed";

    }
}
