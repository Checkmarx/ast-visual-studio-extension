using ast_visual_studio_extension.CxExtension.Commands;
using ast_visual_studio_extension.CxExtension.Core;
using ast_visual_studio_extension.CxExtension.CxAssist.Realtime;
using ast_visual_studio_extension.CxPreferences;
using ast_visual_studio_extension.CxPreferences.Configuration;
﻿using ast_visual_studio_extension.CxExtension.Commands;
using ast_visual_studio_extension.CxPreferences.Configuration;
using ast_visual_studio_extension.CxExtension.Commands;
using ast_visual_studio_extension.CxExtension.CxAssist.Core;
using log4net;
using log4net.Appender;
using log4net.Config;
using log4net.Repository.Hierarchy;
#if !NO_VS_EXTENSION_MANAGER
using Microsoft.VisualStudio.ExtensionManager;
#endif
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace ast_visual_studio_extension.CxExtension
{
    /// <summary>
    /// This is the class that implements the package exposed by this assembly.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The minimum requirement for a class to be considered a valid package for Visual Studio
    /// is to implement the IVsPackage interface and register itself with the shell.
    /// This package uses the helper classes defined inside the Managed Package Framework (MPF)
    /// to do it: it derives from the Package class that provides the implementation of the
    /// IVsPackage interface and uses the registration attributes defined in the framework to
    /// register itself and its components with the shell. These attributes tell the pkgdef creation
    /// utility what data to put into .pkgdef file.
    /// </para>
    /// <para>
    /// To get loaded into VS, the package must be referred by &lt;Asset Type="Microsoft.VisualStudio.VsPackage" ...&gt; in .vsixmanifest file.
    /// </para>
    /// </remarks>
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [InstalledProductRegistration("#14110", "#14112", "1.0", IconResourceID = 14400)] // Info on this package for Help/About
    [ProvideAutoLoad(UIContextGuids80.NoSolution, PackageAutoLoadFlags.BackgroundLoad)]
    [ProvideAutoLoad(UIContextGuids80.SolutionExists, PackageAutoLoadFlags.BackgroundLoad)]
    [ProvideToolWindow(typeof(CxWindow),Style = VsDockStyle.Tabbed,Orientation = ToolWindowOrientation.Right,Window = EnvDTE.Constants.vsWindowKindOutput,Transient = false)]
    [ProvideToolWindow(typeof(CxAssist.UI.FindingsWindow.CxAssistFindingsWindow), Style = VsDockStyle.Tabbed, Orientation = ToolWindowOrientation.Bottom, Window = EnvDTE.Constants.vsWindowKindOutput, Transient = false)]
    [Guid(PackageGuidString)]
    public sealed class CxWindowPackage : AsyncPackage
    {
        /// <summary>
        /// CxWindowPackage GUID string.
        /// </summary>
        public const string PackageGuidString = "63d5f3b4-a254-4bef-974b-0733c306ed2c";

#if !NO_VS_EXTENSION_MANAGER
        // Keeps the handler alive so the event subscription is not garbage-collected
        private McpUninstallHandler _mcpUninstallHandler;
#endif

        // Keeps the solution event handler alive so the event subscription is not garbage-collected
        private SolutionEventHandler _solutionEventHandler;
        private CxAssistErrorListSync _CxAssistErrorListSync;

        #region Package Members

        /// <summary>
        /// Initialization of the package; this method is called right after the package is sited, so this is the place
        /// where you can put all the initialization code that rely on services provided by VisualStudio.
        /// </summary>
        /// <param name="cancellationToken">A cancellation token to monitor for initialization cancellation, which can occur when VS is shutting down.</param>
        /// <param name="progress">A provider for progress updates.</param>
        /// <returns>A task representing the async work of package initialization, or an already completed task if there is none. Do not return null from this method.</returns>
        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            try
            {
                // When initialized asynchronously, the current thread may be a background thread at this point.
                // Do any initialization that requires the UI thread after switching to the UI thread.
                await this.JoinableTaskFactory.SwitchToMainThreadAsync();

                ConfigureLog4net();

                // Load the Assist settings page so the Severity Threshold is known before any UI reads it.
                GetDialogPage(typeof(CxOneAssistSettingsModule));

                // Command to create Checkmarx extension main window
                await CxWindowCommand.InitializeAsync(this);

                // Register solution event handler to auto-initialize scanners on solution open
                var solution = await GetServiceAsync(typeof(SVsSolution)) as IVsSolution;
                if (solution != null)
                {
                    _solutionEventHandler = new SolutionEventHandler(this, solution);
                    _solutionEventHandler.Register();
                    Debug.WriteLine("CxWindowPackage: Solution event handler registered");
                }

                // Initialize Error List sync so findings appear in both Findings window and VS Error List
                _CxAssistErrorListSync = new CxAssistErrorListSync();
                _CxAssistErrorListSync.Start();

                // Register Error List context menu commands (Ignore, Fix, View Details)
                await ErrorListContextMenuCommand.InitializeAsync(this);
                Debug.WriteLine("CxWindowPackage: Error List sync initialized");

                // JetBrains GlobalScannerController.settingsApplied → syncAll: resync realtime when Assist prefs change (no tool window required).
                CxOneAssistSettingsModule.SeverityThresholdChanged += OnSeverityThresholdChanged;
                CxOneAssistSettingsModule.RealtimeAssistSettingsChanged += OnRealtimeAssistSettingsApplied;

                // Unregister realtime scanners on logout from any UI. Login/register + full rescan runs from
                // PersistSettings → RealtimeAssistSettingsChanged once Assist checkboxes match the new session.
                CxPreferencesUI.AuthStateChanged += OnGlobalAssistAuthStateChanged;

                // Restore API session early so solution-open realtime registration sees authenticated state
                // without opening the Checkmarx tool window first.
                await CxPreferencesUI.TryRestoreAuthenticatedSessionAsync(this);

                // If a solution was already open before this package finished loading, solution events will not
                // fire again — resync realtime scanners now that auth (and Assist settings) may be restored.
                if (CxPreferencesUI.IsAuthenticated())
                    await RealtimeScannerHost.ResyncFromPersistedSettingsAsync(this, typeof(CxWindowPackage));

#if !NO_VS_EXTENSION_MANAGER
                // Register MCP cleanup handler for when the extension is uninstalled
                var extensionManager = await GetServiceAsync(typeof(SVsExtensionManager)) as IVsExtensionManager;
                if (extensionManager != null)
                    _mcpUninstallHandler = new McpUninstallHandler(extensionManager);
#endif
            }
            catch (Exception)
            {
                //Console.WriteLine(ex.ToString());
            }
        }
        private string GetLogFilePath()
        {
            string dirName = Debugger.IsAttached ? "ast-visual-studio-extension-debug" : "ast-visual-studio-extension";
            var logDirectory = Path.Combine(Path.GetTempPath(), dirName, "Logs");

            if (!Directory.Exists(logDirectory))
            {
                Directory.CreateDirectory(logDirectory);
            }

            return Path.Combine(logDirectory, "ast-extension.log");
        }

        private string GetLog4netConfigPath()
        {
            if (Debugger.IsAttached)
            {
                return Path.Combine(Environment.CurrentDirectory, "log4net.config");
            }

            string assemblyLocation = Assembly.GetExecutingAssembly().Location;
            string baseDirectory = Path.GetDirectoryName(assemblyLocation);

            string[] possiblePaths = new string[]
            {
                    Path.Combine(baseDirectory, "log4net.config"), // Installed extension location
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "log4net.config"), // Base directory
            };
            return possiblePaths.FirstOrDefault(File.Exists);
        }

        private void ConfigureLog4net()
        {
            try
            {
                string logFilePath = GetLogFilePath();
                GlobalContext.Properties["CxLogFileName"] = logFilePath;

                string log4netConfigPath = GetLog4netConfigPath();

                if (log4netConfigPath == null)
                {
                    throw new FileNotFoundException("log4net.config not found in expected locations.");
                }
                var logRepository = LogManager.GetRepository();
                XmlConfigurator.Configure(logRepository, new FileInfo(log4netConfigPath));

                var appender = ((Hierarchy)logRepository).Root.Appenders[0];
                if (appender is RollingFileAppender fileAppender && fileAppender.File != logFilePath)
                {
                    fileAppender.File = logFilePath;
                    fileAppender.ActivateOptions();
                }
            }
            catch (Exception ex)
            {
                var fallbackLogger = LogManager.GetLogger(typeof(CxWindowPackage));
                fallbackLogger?.Error("Error during log4net configuration", ex);
            }
        }
        public override IVsAsyncToolWindowFactory GetAsyncToolWindowFactory(Guid toolWindowType)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (toolWindowType == typeof(CxWindow).GUID)
            {
                return this;
            }

            return base.GetAsyncToolWindowFactory(toolWindowType);
        }

        protected override string GetToolWindowTitle(Type toolWindowType, int id)
        {
            if (toolWindowType == typeof(CxWindow))
            {
                return "CxWindow loading";
            }

            return base.GetToolWindowTitle(toolWindowType, id);
        }

        protected override Task<object> InitializeToolWindowAsync(Type toolWindowType, int id, CancellationToken cancellationToken)
        {
            return Task.FromResult(this as object);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try
                {
                    this.JoinableTaskFactory.Run(async () =>
                    {
                        await this.JoinableTaskFactory.SwitchToMainThreadAsync();
                        CxOneAssistSettingsModule.SeverityThresholdChanged -= OnSeverityThresholdChanged;
                        CxOneAssistSettingsModule.RealtimeAssistSettingsChanged -= OnRealtimeAssistSettingsApplied;
                        CxPreferencesUI.AuthStateChanged -= OnGlobalAssistAuthStateChanged;
                        _solutionEventHandler?.Unregister();
                        await RealtimeScannerHost.UnregisterAsync();
                    });
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"CxWindowPackage.Dispose: {ex.Message}");
                }
#if !NO_VS_EXTENSION_MANAGER
                _mcpUninstallHandler = null;
#endif
                _solutionEventHandler = null;
            }

            base.Dispose(disposing);
        }

        // Set when the Severity Threshold changed; the next settings-applied resync then rescans every open document.
        private int _rescanAllOpenDocuments;

        private void OnSeverityThresholdChanged(object sender, EventArgs e)
            => Interlocked.Exchange(ref _rescanAllOpenDocuments, 1);

        private void OnRealtimeAssistSettingsApplied(object sender, EventArgs e)
        {
            bool rescanAllOpenDocuments = Interlocked.Exchange(ref _rescanAllOpenDocuments, 0) == 1;
            _ = JoinableTaskFactory.RunAsync(async () =>
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync();

                // Clear findings from disabled scanners only (user toggled scanner off)
                CxAssistDisplayCoordinator.ClearFindingsFromDisabledScanners();

                // Findings below a raised threshold go away immediately. Findings for closed files are kept: they are
                // not rescanned, so clearing them would lose results until each file is reopened.
                if (rescanAllOpenDocuments)
                    CxAssistDisplayCoordinator.RemoveFindingsBelowThreshold(CxOneAssistSettingsModule.CurrentSeverityThreshold);

                await RealtimeScannerHost.ResyncFromPersistedSettingsAsync(this, typeof(CxWindowPackage), rescanAllOpenDocuments);
            });
        }

        private void OnGlobalAssistAuthStateChanged(bool isAuthenticated)
        {
            if (isAuthenticated)
                return;

            _ = JoinableTaskFactory.RunAsync(async () =>
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync();
                try
                {
                    // Clear ALL findings on logout (user logged out)
                    CxAssistDisplayCoordinator.ClearAllFindings();

                    await RealtimeScannerHost.UnregisterAsync();
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"CxWindowPackage.OnGlobalAssistAuthStateChanged: {ex.Message}");
                }
            });
        }

        #endregion
    }
}
