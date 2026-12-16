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

namespace ast_visual_studio_extension.CxExtension.CxAssist.Realtime.Iac
{
    /// <summary>
    /// Infrastructure as Code (IaC) realtime scanner service.
    /// Scans Terraform, YAML, JSON, Dockerfile, and related IaC configuration files.
    /// </summary>
    public class IacService : SingletonScannerBase<IacService>
    {
        private static readonly IFileFilterStrategy _fileFilter = new IacFileFilterStrategy();

        protected override string ScannerName => "IaC";

        protected override ScannerType CoordinatorScannerType => ScannerType.IaC;

        private IacService(Microsoft.VisualStudio.Shell.AsyncPackage package) : base(package)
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
        /// IaC scanner scans IaC-related file types including Terraform variable files.
        /// Uses cached FileFilterStrategy for consistent, enhanced filtering rules.
        /// </summary>
        public override bool ShouldScanFile(string filePath)
        {
            return _fileFilter.ShouldScanFile(filePath);
        }

        /// <summary>
        /// IaC scanner uses a directory-based temp strategy with content hash.
        /// Creates: %TEMP%/Cx-iac-realtime-scanner/{contentHash}-{random}/{originalFileName}
        /// </summary>
        protected override string CreateTempFilePath(string originalFileName, string content, string fullSourcePath = null)
        {
            var hash = Utils.TempFileManager.CreateUniqueScanKey(content);
            var tempDir = Utils.TempFileManager.CreateIacTempDir(hash);
            return Path.Combine(tempDir, originalFileName);
        }

        /// <summary>
        /// Invokes the IaC realtime scan CLI command.
        /// Maps results to Result objects for display in the findings panel.
        /// Catches and logs all errors to the output pane (aligned with JetBrains error handling).
        /// </summary>
        protected override async Task<int> ScanAndDisplayAsync(string tempFilePath, string sourceFilePath)
        {
            try
            {
                // Capture once: the CLI call and the result mapping must use the same level even if settings change mid-scan.
                string severityThreshold = CxOneAssistSettingsModule.CurrentSeverityThreshold;

                if (new System.IO.FileInfo(tempFilePath).Length == 0)
                {
                    OutputPaneWriter.WriteWarning($"{ScannerName} scanner: no content found in file - {Path.GetFileName(sourceFilePath)}");
                    ReportScanSkipped();
                    return 0;
                }

                var results = await GetWrapper().IacRealtimeScanAsync(tempFilePath, severityThreshold: severityThreshold);

                if (results?.Results == null || results.Results.Count == 0)
                {
                    ClearDisplayForFile(sourceFilePath);
                    return 0;
                }

                int issueCount = results.Results.Count;
                OutputPaneWriter.WriteLine($"{ScannerName} scanner: {issueCount} issue(s) found — {Path.GetFileName(sourceFilePath)}");

                var mappedResults = VulnerabilityMapper.FromIac(results.Results, sourceFilePath);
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
        public static IacService GetInstance(Microsoft.VisualStudio.Shell.AsyncPackage package)
            => GetOrCreate(() => new IacService(package));
    }
}
