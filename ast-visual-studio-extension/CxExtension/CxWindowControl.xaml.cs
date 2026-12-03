using ast_visual_studio_extension.CxExtension.Enums;
using ast_visual_studio_extension.CxExtension.Panels;
using ast_visual_studio_extension.CxExtension.Toolbar;
using ast_visual_studio_extension.CxExtension.Utils;
using ast_visual_studio_extension.CxPreferences;
using ast_visual_studio_extension.CxWrapper.Models;
using Microsoft.VisualStudio.Shell;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System;
using ast_visual_studio_extension.CxExtension.CxAssist.Core;
using ast_visual_studio_extension.CxExtension.CxAssist.Realtime;

namespace ast_visual_studio_extension.CxExtension
{
    [ExcludeFromCodeCoverage]
    public partial class CxWindowControl : UserControl
    {
        private readonly CxToolbar cxToolbar;
        private readonly ResultInfoPanel resultInfoPanel;
        private readonly AsyncPackage package;
        private readonly ResultVulnerabilitiesPanel resultsVulnPanel;
        private CancellationTokenSource typingCts;

        private bool _CxAssistDataLoaded = false;

        public CxWindowControl(AsyncPackage package)
        {
            InitializeComponent();

            this.package = package;

            // Load the Assist settings page so the Severity Threshold is known before the Ignored Findings tab builds its list.
            try
            {
                package?.GetDialogPage(typeof(ast_visual_studio_extension.CxPreferences.CxOneAssistSettingsModule));
            }
            catch (Exception ex)
            {
                CxAssistErrorHandler.LogAndSwallow(ex, "CxWindowControl: loading Assist settings for the severity threshold");
            }

            // Subscribe to tab selection changed event to populate CxAssist data when tab is first shown
            MainTabControl.SelectionChanged += MainTabControl_SelectionChanged;

            // Update Ignored Findings count badge whenever the list changes
            ast_visual_studio_extension.CxExtension.CxAssist.UI.IgnoredFindingsWindow.CxAssistIgnoredFindingsControl.CountChanged += OnIgnoredCountChanged;

            resultInfoPanel = new ResultInfoPanel(this);

            resultsVulnPanel = new ResultVulnerabilitiesPanel(package, this);

            ResultsTreePanel resultsTreePanel = new ResultsTreePanel(package, this, resultInfoPanel, resultsVulnPanel);

            CxPreferencesUI.AuthStateChanged += OnAuthStateChanged;

            // Build CxToolbar
            cxToolbar = CxToolbar.Builder()
                .WithPackage(package)
                .WithResultsTreePanel(resultsTreePanel)
                .WithProjectsCombo(ProjectsCombobox)
                .WithBranchesCombo(BranchesCombobox)
                .WithScansCombo(ScansCombobox)
                .WithResultsTree(TreeViewResults)
                .WithSeverityFilters(new Dictionary<ToggleButton, Severity>
                {
                    { CriticalSeverityFilter, Severity.CRITICAL },
                    { HighSeverityFilter, Severity.HIGH },
                    { MediumSeverityFilter , Severity.MEDIUM},
                    { LowSeverityFilter, Severity.LOW },
                    { InfoSeverityFilter, Severity.INFO },
                }, new Dictionary<Severity, Image>
                {
                    { Severity.CRITICAL, CriticalSeverityFilterImage },
                    { Severity.HIGH, HighSeverityFilterImage },
                    { Severity.MEDIUM, MediumSeverityFilterImage },
                    { Severity.LOW, LowSeverityFilterImage },
                    { Severity.INFO, InfoSeverityFilterImage },
                })
                .WithGroupByOptions(new Dictionary<MenuItem, GroupBy>
                {
                    { SeverityGroupBy, GroupBy.SEVERITY },
                    { VulnerabilityTypeGroupBy, GroupBy.VULNERABILITY_TYPE },
                    { StateGroupBy, GroupBy.STATE },
                    { StatusGroupBy, GroupBy.STATUS },
                    { LanguageGroupBy, GroupBy.Language },
                    { FileGroupBy, GroupBy.FILE },
                    { DirectDependencyGroupBy, GroupBy.DIRECT_DEPENDENCY },
                })
                .WithScanButtons(ScanningSeparator, ScanStartBtn)
                .WithCreateStateMenuItemsFunc(CreateStateMenuItems);

            _ = InitializeAsync();
            cxToolbar.Init();
            Loaded += CxWindowControl_Loaded;
        }

        /// <summary>
        /// When loaded, wire Findings tab Settings and other one-time setup.
        /// </summary>
        private void CxWindowControl_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= CxWindowControl_Loaded;
            try
            {
                if (CxAssistFindingsControl != null)
                {
                    // Findings tab Settings button opens same Checkmarx settings as Scan Results
                    CxAssistFindingsControl.SettingsClick += OnCxAssistSettingsClick;
                    // Pass package so CxAssist can persist severity filter state (same as Scan Results)
                    CxAssistFindingsControl.SetPackage(package);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"CxWindowControl_Loaded: {ex.Message}");
            }
        }

        /// <summary>
        /// Opens the same Checkmarx settings (options page) as Scan Results when user clicks Settings in the Findings tab.
        /// </summary>
        private void OnCxAssistSettingsClick(object sender, EventArgs e)
        {
            try
            {
                package?.ShowOptionPage(typeof(CxPreferencesModule));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"CxWindowControl: open settings from Findings tab: {ex.Message}");
            }
        }

        /// <summary>
        /// Gets the CxAssist Findings Control from the CxAssist tab
        /// </summary>
        public CxAssist.UI.FindingsWindow.CxAssistFindingsControl GetCxAssistFindingsControl()
        {
            return CxAssistFindingsControl;
        }

        /// <summary>
        /// Selects the Checkmarx One Assist Findings tab (e.g. from View Findings command).
        /// </summary>
        public void SwitchToCxAssistTab()
        {
            if (CxAssistFindingsTab != null && MainTabControl != null)
                MainTabControl.SelectedItem = CxAssistFindingsTab;
        }

        private void MainTabControl_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (!ReferenceEquals(sender, MainTabControl))
                return;

            if (MainTabControl.SelectedItem != CxAssistFindingsTab || _CxAssistDataLoaded)
                return;

            _CxAssistDataLoaded = true;
            try
            {
                if (CxAssistFindingsControl != null)
                    CxAssistDisplayCoordinator.RefreshProblemWindow(CxAssistFindingsControl, null, null);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"MainTabControl_SelectionChanged CxAssist refresh: {ex.Message}");
            }
        }

        private void OnIgnoredCountChanged(int count)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => OnIgnoredCountChanged(count)));
                return;
            }
            IgnoredFindingsTab.Header = count > 0 ? $"Ignored Findings ({count})" : "Ignored Findings";
        }

        private void OnAuthStateChanged(bool isAuthenticated)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => OnAuthStateChanged(isAuthenticated));
                return;
            }

            // Realtime registration + rescan: CxWindowPackage (PersistSettings → Resync) and logout unregister.
            CheckToolWindowPanel();
        }

        private async Task InitializeAsync()
        {
            CxCLI.CxWrapper cxWrapper = CxUtils.GetCxWrapper(cxToolbar.Package, cxToolbar.ResultsTree, GetType());

            await StateManagerProvider.Initialize(cxWrapper);
            StateManager stateManager = StateManagerProvider.GetStateManager();
            cxToolbar.RefreshStates();

            await RegisterRealtimeScanners();
        }

        private Dictionary<MenuItem, State> CreateStateMenuItems(List<State> states)
        {
            StateFilterMenuItem.Items.Clear();
            var statesMenuItems = new Dictionary<MenuItem, State>();

            // Sort states by formatted name
            var sortedStates = states.OrderBy(s => UIUtils.FormatStateName(s.name));

            foreach (var state in sortedStates)
            {
                string formattedState = UIUtils.FormatStateName(state.name);
                var menuItem = CreateMenuItem($"Filter: {formattedState}");
                menuItem.Click += StateFilter_Click;

                StateFilterMenuItem.Items.Add(menuItem);
                statesMenuItems.Add(menuItem, state);
            }

            // Add dependency filters before final sort
            AddDependencyFilter("Filter: SCA Dev & Test Dependencies", statesMenuItems);

            // Sort menu items by Header
            SortStateFilterMenuItems();

            return statesMenuItems;
        }

        private MenuItem CreateMenuItem(string header)
        {
            return new MenuItem
            {
                Header = header,
                Style = (Style)Application.Current.Resources["DefaultMenuItemStyle"]
            };
        }

        private void SortStateFilterMenuItems()
        {
            var sortedItems = StateFilterMenuItem.Items
                .Cast<MenuItem>()
                .OrderBy(mi => mi.Header.ToString())
                .ToList();

            StateFilterMenuItem.Items.Clear();

            foreach (var item in sortedItems)
            {
                StateFilterMenuItem.Items.Add(item);
            }
        }


        private void AddDependencyFilter(string filterName, Dictionary<MenuItem, State> statesMenuItems)
        {
            var dependencyState = new State
            {
                name = filterName,
                id = -1,
                type = "Custom"
            };

            var menuItem = new MenuItem
            {
                Header = filterName,
                Tag = filterName,
                Style = (Style)Application.Current.Resources["DefaultMenuItemStyle"]
            };

            menuItem.Click += StateFilter_Click;
            StateFilterMenuItem.Items.Add(menuItem);
            statesMenuItems.Add(menuItem, dependencyState);
        }


        private Task RegisterRealtimeScanners() =>
            RealtimeScannerHost.RegisterAsync(package, GetType());

        /// <summary>
        /// Public method to register realtime scanners if authenticated.
        /// Called by SolutionEventHandler on solution open.
        /// </summary>
        public Task RegisterRealtimeScannersIfAuthenticatedAsync() =>
            RealtimeScannerHost.RegisterFromPackageAsync(package, GetType());

        /// <summary>
        /// Public method to unregister realtime scanners.
        /// Called by SolutionEventHandler on solution close.
        /// </summary>
        public Task UnregisterRealtimeScannersAsync() => RealtimeScannerHost.UnregisterAsync();

        private void OnAssistSettingsApplied()
        {
            _ = RegisterRealtimeScannersIfAuthenticatedAsync();
        }

        /// <summary>
        /// Check if panel should be redraw after applying new checkmarx settings
        /// </summary>
        private void CheckToolWindowPanel()
        {
            if (!CxPreferencesUI.IsAuthenticated())
            {
                CxPreferencesUI.AuthStateChanged -= OnAuthStateChanged;
                // This instance (and its child CxAssistIgnoredFindingsControl) is being replaced —
                // detach from static events now, otherwise both keep receiving IgnoreDataChanged/
                // CountChanged forever and the next login's Ignored Findings badge only updates
                // whenever some unrelated event happens to reach the new, currently-visible instance.
                ast_visual_studio_extension.CxExtension.CxAssist.UI.IgnoredFindingsWindow.CxAssistIgnoredFindingsControl.CountChanged -= OnIgnoredCountChanged;
                IgnoredFindingsControl?.DetachFromStaticEvents();
                _ = UnregisterRealtimeScannersOnLogoutAsync();
                Content = new CxInitialPanel(package);

                return;
            }

            cxToolbar.ProjectsCombo.Items.Clear();
            cxToolbar.ProjectsCombo.Text = CxConstants.TOOLBAR_LOADING_PROJECTS;
            cxToolbar.ProjectsCombo.IsEnabled = false;
            cxToolbar.BranchesCombo.Items.Clear();
            cxToolbar.BranchesCombo.Text = CxConstants.TOOLBAR_LOADING_BRANCHES;
            cxToolbar.BranchesCombo.IsEnabled = false;
            cxToolbar.ScansCombo.Items.Clear();
            cxToolbar.ScansCombo.Text = CxConstants.TOOLBAR_LOADING_SCANS;
            cxToolbar.ScansCombo.IsEnabled = false;
            cxToolbar.ResultsTreePanel.ClearAll();

            CxToolbar.redrawExtension = true;
            cxToolbar.Init();

        }

        /// <summary>
        /// JetBrains parity: GlobalScannerController.syncAll stops scanners when not authenticated.
        /// </summary>
        private async Task UnregisterRealtimeScannersOnLogoutAsync()
        {
            try
            {
                await UnregisterRealtimeScannersAsync();
            }
            catch (Exception ex)
            {
                OutputPaneWriter.WriteWarning($"Realtime scanners: unregister on logout failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Handle mouse wheel
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            HandleScrollViewer((ScrollViewer)sender, e);
        }

        /// <summary>
        /// Used to allow the user scroll the panel with the mouse wheel
        /// </summary>
        /// <param name="scrollViewer"></param>
        /// <param name="args"></param>
        private void HandleScrollViewer(ScrollViewer scrollViewer, MouseWheelEventArgs args)
        {
            scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset - args.Delta);
            args.Handled = true;
        }

        /// <summary>
        /// On change event for Projects combobox
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnChangeProject(object sender, SelectionChangedEventArgs e)
        {
            cxToolbar.ProjectsCombobox.OnChangeProject(sender, e);
        }
        private async void OnProjectTextChanged(object sender, KeyEventArgs e)
        {
            await HandleTextChangedAsync(() => cxToolbar.ProjectsCombobox.OnComboBoxTextChanged(sender, e));
        }

        /// <summary>
        /// On change event for Branches combobox
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnChangeBranch(object sender, SelectionChangedEventArgs e)
        {
            cxToolbar.BranchesCombobox.OnChangeBranch(sender, e);
        }
        private async void OnBranchTextChanged(object sender, KeyEventArgs e)
        {
            await HandleTextChangedAsync(() => cxToolbar.BranchesCombobox.OnComboBoxTextChanged(sender, e));
        }

        /// <summary>
        /// On change event for Scans combobox
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnChangeScan(object sender, SelectionChangedEventArgs e)
        {
            cxToolbar.ScansCombobox.OnChangeScan(sender, e);
        }

        /// <summary>
        /// On press enter or tab in Scans combobox
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private async void OnScanTextChanged(object sender, KeyEventArgs e)
        {
            await HandleTextChangedAsync(() => cxToolbar.ScansCombobox.OnComboBoxTextChanged(sender, e));
        }

        private async Task HandleTextChangedAsync(Action onTextChangedAction)
        {
            typingCts?.Cancel();
            typingCts?.Dispose();

            typingCts = new CancellationTokenSource();
            var token = typingCts.Token;
            try
            {
                await Task.Delay(500, token);
                if (!token.IsCancellationRequested)
                {
                    onTextChangedAction();
                }
            }
            catch (TaskCanceledException)
            {
                // Ignore the exception if the task was canceled
            }
        }

        /// <summary>
        /// On press triage update button
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnClickTriageUpdate(object sender, RoutedEventArgs e)
        {
            _ = resultInfoPanel.TriageUpdateAsync(TriageUpdateBtn, cxToolbar, TriageSeverityCombobox, TriageStateCombobox, (ResultTabControl.SelectedItem as TabItem).Name, TriageChangesTab, TriageComment);
        }

        /// <summary>
        /// On click triage changes
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnClickTriageChanges(object sender, MouseButtonEventArgs e)
        {
            _ = resultInfoPanel.TriageShowAsync(cxToolbar, TriageChangesTab);
        }

        /// <summary>
        /// On Focus comment field
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnFocusComment(object sender, RoutedEventArgs e)
        {
            if (TriageComment.Text.Equals(CxConstants.TRIAGE_COMMENT_PLACEHOLDER))
            {
                TriageComment.Text = string.Empty;
                TriageComment.ClearValue(TextBox.ForegroundProperty);
            }
        }

        /// <summary>
        /// On Lost Focus comment field
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnLostFocusComment(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(TriageComment.Text))
            {
                TriageComment.Text = CxConstants.TRIAGE_COMMENT_PLACEHOLDER;
                TriageComment.Foreground = new SolidColorBrush(Colors.Gray);
            }
        }
        private void SeverityFilter_Click(object sender, RoutedEventArgs e)
        {
            cxToolbar.SeverityFilterClick(sender as ToggleButton);
        }

        private void StateFilter_Click(object sender, RoutedEventArgs e)
        {
            MenuItem_Click(sender);
            cxToolbar.StateFilterClick(sender as MenuItem);
        }

        private void GroupBy_Click(object sender, RoutedEventArgs e)
        {
            MenuItem_Click(sender);
            cxToolbar.GroupByClick(sender as MenuItem);
        }

        private void MenuItem_Click(object sender)
        {
            MenuItem menuItem = (sender as MenuItem);
            menuItem.IsChecked = !menuItem.IsChecked;
        }

        private void RefreshBtn_Click(object sender, RoutedEventArgs e)
        {
            RefreshBtn.IsChecked = false;
            CxToolbar.currentProjectId = string.Empty;
            CxToolbar.currentBranch = string.Empty;
            CxToolbar.currentScanId = string.Empty;
            CxToolbar.resetExtension = true;
            cxToolbar.Init();
        }

        private void SettingsBtn_Click(object sender, RoutedEventArgs e)
        {
            SettingsBtn.IsChecked = false;
            package.ShowOptionPage(typeof(CxPreferencesModule));
        }

        private void ScanStartBtn_Click(object sender, RoutedEventArgs e)
        {
            ScanStartBtn.IsChecked = false;
            _ = cxToolbar.ScanStart_ClickAsync();
        }

        private void OnClickCodebashingLink(object sender, MouseButtonEventArgs e)
        {
            _ = resultInfoPanel.CodeBashingListAsync(cxToolbar);
        }
        private void OnClickLearnMoreRemediation(object sender, RoutedEventArgs e)
        {
            _ = resultsVulnPanel.LearnMoreAndRemediationAsync(cxToolbar);
        }
    }
}
