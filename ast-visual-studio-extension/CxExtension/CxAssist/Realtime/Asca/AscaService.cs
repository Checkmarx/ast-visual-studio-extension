using ast_visual_studio_extension.CxExtension.CxAssist.Core;
using ast_visual_studio_extension.CxPreferences;
using ast_visual_studio_extension.CxExtension.CxAssist.Core.Models;
using ast_visual_studio_extension.CxExtension.CxAssist.Realtime.Base;
using ast_visual_studio_extension.CxExtension.CxAssist.Realtime.Utils;
using ast_visual_studio_extension.CxExtension.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace ast_visual_studio_extension.CxExtension.CxAssist.Realtime.Asca
{
    /// <summary>
    /// ASCA (AI Secure Coding Assistant) realtime scanner service.
    /// Scans source code files for security best practice violations.
    /// Supports: .java, .cs, .go, .py, .js, .jsx
    /// </summary>
    public class AscaService : SingletonScannerBase<AscaService>
    {
        private static readonly IFileFilterStrategy _fileFilter = new AscaFileFilterStrategy();

        protected override string ScannerName => "ASCA";

        protected override ScannerType CoordinatorScannerType => ScannerType.ASCA;

        private AscaService(Microsoft.VisualStudio.Shell.AsyncPackage package) : base(package)
        {
        }

        /// <summary>
        /// Unregisters the scanner and resets the singleton.
        /// Allows re-registration to create a fresh instance with proper event wiring.
        /// </summary>
        public override async Task UnregisterAsync()
        {
            await base.UnregisterAsync();
            ResetInstance();
        }

        /// <summary>
        /// ASCA scanner only scans supported source code file types.
        /// Uses cached FileFilterStrategy for consistent, enhanced filtering rules.
        /// </summary>
        public override bool ShouldScanFile(string filePath)
        {
            return _fileFilter.ShouldScanFile(filePath);
        }

        /// <summary>
        /// Invokes the ASCA realtime scan CLI command.
        /// Maps results to Result objects for display in the findings panel.
        /// Catches and logs all errors to the output pane (aligned with JetBrains error handling).
        /// </summary>
        protected override async Task<int> ScanAndDisplayAsync(string tempFilePath, string sourceFilePath)
        {
            try
            {
                // Capture once: the CLI call and the result mapping must use the same level even if settings change mid-scan.
                string severityThreshold = CxOneAssistSettingsModule.CurrentSeverityThreshold;

                var results = await GetWrapper().ScanAscaAsync(tempFilePath, ascaLatestVersion: false, severityThreshold: severityThreshold);

                if (results?.ScanDetails == null || results.ScanDetails.Count == 0)
                {
                    ClearDisplayForFile(sourceFilePath);
                    return 0;
                }

                int issueCount = results.ScanDetails.Count;
                OutputPaneWriter.WriteLine($"{ScannerName} scanner: {issueCount} issue(s) found — {Path.GetFileName(sourceFilePath)}");

                var mappedResults = VulnerabilityMapper.FromAsca(results.ScanDetails, sourceFilePath);
                ReportScanFindings(mappedResults);
                CxAssistDisplayCoordinator.MergeUpdateFindingsForScanner(sourceFilePath, CoordinatorScannerType, mappedResults, severityThreshold);
                return mappedResults.Count;
            }
            catch (Exception ex)
            {
                ReportScanFailure(ex);
                OutputPaneWriter.WriteError($"{ScannerName} scanner: failed to scan {Path.GetFileName(sourceFilePath)} - {ex.Message}");
                _logger.Warn($"{ScannerName} scanner: scan error on {Path.GetFileName(sourceFilePath)}: {ex.Message}", ex);
                if (!CxAssistDisplayCoordinator.HasFindingsForScanner(sourceFilePath, CoordinatorScannerType))
                    ClearDisplayForFile(sourceFilePath);
                return 0;
            }
        }

        /// <summary>
        /// Gets or creates the singleton instance.
        /// </summary>
        public static AscaService GetInstance(Microsoft.VisualStudio.Shell.AsyncPackage package)
            => GetOrCreate(() => new AscaService(package));
    }
}
