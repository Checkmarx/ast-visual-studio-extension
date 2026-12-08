# Severity Threshold for Realtime Scanners: Technical Design

| | |
|---|---|
| **Component** | Checkmarx One Visual Studio extension (ast-visual-studio-extension) |
| **Feature** | Severity Threshold setting for the realtime scanners |
| **Branch** | `feature/severity-threshold-realtime` (from `main` @ `82f4d72`) |
| **Layers** | CLI (done), Wrapper, Plugin |
| **Status** | Implemented, not yet committed. Wrapper and integration tests pending. |

## 1. Summary

Users can choose a minimum severity in **Tools > Options > Checkmarx One > Checkmarx One Assist**. Realtime scanners then show only findings at or above that level. Filtering is done by the CLI (`--severity-threshold`). The extension saves the setting and passes it through. Nothing else in the extension filters by severity.

## 2. Requirements

1. The user can pick a severity level from a dropdown in Settings.
2. After a level is picked, only findings at or above it are shown.

**Dropdown values:** Critical, High (default), Medium, Low. There is no "All" or "Info" entry: Low is the lowest level, so choosing it shows everything.

**Persistence:** the chosen level is saved with the other Assist user preferences in the Visual Studio settings store (`Checkmarx/CxAssist/UserPreferences`, key `SeverityThreshold`). It is kept across logout and login and is read back when the settings page loads.

## 3. Design decision

The CLI already supports `--severity-threshold <critical|high|medium|low|info>` on all five realtime commands. Verified with CLI **2.3.73**, the version now bundled in `Resources/cx.exe` (recorded in `checkmarx-ast-cli.version`):

| Scanner | CLI command |
|---|---|
| OSS | `cx scan oss-realtime` |
| Secrets | `cx scan secrets-realtime` |
| IaC | `cx scan iac-realtime` |
| Containers | `cx scan containers-realtime` |
| ASCA | `cx scan asca` |

Filtering in the CLI was chosen over filtering in the extension because it needs no change to the mapping code, the findings store or the Error List. It also keeps behaviour the same across IDE plugins.

**CLI behaviour to note:** malicious packages and images are always returned, whatever the threshold.

**Manual check:** a file with one Medium secret returned the finding with no flag. With `--severity-threshold critical` it returned `[]`.

## 4. Flow

```
Options page (dropdown)
  -> CxOneAssistSettingsModule.SeverityThreshold   (saved with the other Assist settings)
  -> Apply: PersistSettings() -> RealtimeAssistSettingsChanged
  -> RealtimeScannerHost.ResyncFromPersistedSettingsAsync
       stop scanners -> re-register -> rescan the active document, or every open document when the threshold changed
                                       + OSS manifest sweep of the solution
  -> scanner calls CxUtils.GetCxWrapper(package, type)
       copies SeverityThreshold into CxConfig
  -> CxWrapper.*RealtimeScan / ScanAsca
       adds --severity-threshold <level>
  -> cx.exe returns only findings at or above the level
  -> CxAssistDisplayCoordinator -> Error List, gutter icons, Findings window
```

## 5. Changes by area

All paths are under `ast-visual-studio-extension/`.

### 5.1 Wrapper

| # | File | Change |
|---|---|---|
| W1 | `CxWrapper/CxConstants.cs` | Added `FLAG_SEVERITY_THRESHOLD = "--severity-threshold"`. |
| W2 | `CxWrapper/Models/SeverityThresholdOptions.cs` (new) | Defines the dropdown `Options`. `ToCliValue()` returns the lowercase CLI value, or null for null, empty or unknown input. `Normalize()` returns a valid dropdown entry and defaults to "High". |
| W3 | `CxWrapper/Models/CxConfig.cs` | New `SeverityThreshold` property (string, default null). |
| W4 | `CxWrapper/CxWrapper.cs` | New private `AddSeverityThreshold(args, value)`. An explicit value wins, otherwise `cxConfig.SeverityThreshold` is used. Nothing is added when the result is null. |
| W5 | `CxWrapper/CxWrapper.cs` | Optional last parameter `severityThreshold` on `OssRealtimeScan`, `SecretsRealtimeScan`, `IacRealtimeScan`, `ContainersRealtimeScan`, `ScanAsca` and their `Async` versions. Each calls `AddSeverityThreshold`. Existing callers still compile. |
| W6 | `CxWrapper/Resources/cx.exe`, `checkmarx-ast-cli.version` | Bumped from 2.3.69 to the released CLI **2.3.73**, which accepts `--severity-threshold`. The earlier 2.3.69 rejected the flag (`unknown flag`), so every realtime scan failed once a threshold was set. |
| W7 | `ast-visual-studio-extension.csproj` | Added `Compile Include` for the new file (old-style project). |

**Security:** only the four known level names can become a CLI argument. Any other value is dropped. This is covered by a test using the input `high --apikey x`.

### 5.2 Plugin

| # | File | Change |
|---|---|---|
| P1 | `CxPreferences/CxOneAssistSettingsModule.cs` | New `SeverityThreshold` property, default "High". Saved by the `DialogPage` mechanism and also written to, and read back from, the user-preferences registry collection so it survives logout and login. |
| P2 | `CxPreferences/CxOneAssistSettingsUI.Designer.cs` | New "Severity Threshold" group box with a label and a read-only dropdown, between the container tool group and the MCP group. |
| P3 | `CxPreferences/CxOneAssistSettingsUI.cs` | Loads the value in `Initialize` and `RefreshCheckboxesFromModule`. `ApplyUiToModule` writes it back. The dropdown is enabled and disabled with the other controls, and shows the saved level (disabled) when not logged in. Added `CmbSeverityThreshold_SelectedIndexChanged`. |
| P3b | `CxPreferences/CxOneAssistSettingsUI.Designer.cs`, `CxOneAssistSettingsUI.cs`, `SeverityThresholdOptions.cs` | Static text above the dropdown: "Choose the lowest severity that the realtime scanners should report. Vulnerabilities at this severity and above are included. Changing severity threshold restarts the scan." Grey helper text under the dropdown, updated whenever the selection changes (`SeverityThresholdOptions.Describe`). Info: "Realtime scanners will report Critical, High, Medium, Low & Info vulnerabilities. Malicious vulnerabilities are always reported." High: "Realtime scanners will report Critical & High vulnerabilities. Malicious vulnerabilities are always reported." Critical: "Realtime scanners will report Critical vulnerabilities. Malicious vulnerabilities are always reported." |
| P4 | `CxExtension/Utils/CxUtils.cs` | `GetCxWrapper(package, type)` copies the confirmed level (`CxOneAssistSettingsModule.CurrentSeverityThreshold`, set on page load and on OK) into the `CxConfig`, not the dropdown value, so a scan never uses a level the user may still cancel. All five realtime scanners build their wrapper here, so one change covers them. |
| P5 | `CxPreferences/CxOneAssistSettingsModule.cs` | New internal event `SeverityThresholdChanged`, raised on Apply when the level differs from the one in effect, just before `RealtimeAssistSettingsChanged`. |
| P6 | `CxExtension/CxWindowPackage.cs` | Turns that event into a one-shot flag and passes it to `ResyncFromPersistedSettingsAsync(..., rescanAllOpenDocuments)`. |
| P7 | `CxExtension/CxAssist/Realtime/RealtimeScannerHost.cs`, `RealtimeScannerOrchestrator.cs` | `TriggerFullRescanAsync` takes `rescanAllOpenDocuments`. New `TriggerOpenDocumentsScanAsync` sends every open document (active first) to every scanner; each scanner skips files it does not handle. A failure on one file or scanner is logged and does not stop the rest. The sweep runs in the background after the gate is released, and stops as soon as the scanners are stopped or replaced (for example on logout). |

**Unchanged on purpose:** scanner services, `CxAssistDisplayCoordinator`, `CxAssistErrorListSync` and the editor tag providers. They only see findings that passed the CLI filter.

### 5.3 Ignored Findings tab (epic AST-195862, UI change 2)

Requirement: with the threshold at High, Medium and Low ignored findings are hidden from the Ignored Findings tab. They must **not** be deleted from the ignore file (`<solution>/.vs/.checkmarxIgnored`). They only disappear from the UI, and come back when the threshold is lowered, with no need to ignore them again.

| # | File | Change |
|---|---|---|
| I1 | `CxWrapper/Models/SeverityThresholdOptions.cs` | New `MeetsThreshold(findingSeverity, threshold)`. No threshold shows everything. "Malicious" and unclassified severities are never hidden. |
| I2 | `CxPreferences/CxOneAssistSettingsModule.cs` | New static `CurrentSeverityThreshold`, set when the page loads and on Apply. It lets the tab read the threshold without the package. |
| I3 | `CxExtension/CxAssist/UI/IgnoredFindingsWindow/CxAssistIgnoredFindingsControl.xaml.cs` | `Refresh()` skips entries that fail `MeetsThreshold`. The control also listens to `RealtimeAssistSettingsChanged` and refreshes when settings are applied. |
| I4 | `CxExtension/CxWindowControl.xaml.cs` | Loads the Assist settings page in the constructor, so the threshold is known before the tab builds its list. |
| I5 | `Realtime/Ignore/IgnoreManager.cs`, `IgnoreFileManager.cs`, `Core/CxAssistDisplayCoordinator.cs` | After every scan the existing line tracking deletes ignore entries whose finding is missing from the scan results. With a threshold the CLI no longer returns lower-severity findings, so their entries looked stale and were removed from `.checkmarxIgnored`. `UpdateLineNumbersForIgnoredEntries`, `RemoveIgnoreEntriesForFileIfEmpty` and `PruneStaleFileReferences` now take the confirmed threshold and skip entries whose severity is below it. Entries at or above the threshold, without a severity, or Malicious are cleaned up as before. |

**Nothing is deleted:** the ignore file is only read for the tab. The stale-entry cleanup that runs after scans (I5) skips entries below the threshold, so they stay in the file as they are. The tab's badge count follows the filtered list. The tab's own severity filter buttons still work on top of the threshold.

### 5.4 Items filtered out by the CLI (green gutter)

With a threshold, an OSS package or container image whose findings were all filtered out may come back with the Status of its worst finding (for example "Medium") and an empty vulnerability list. That case is shown as cleared (Ok). CLI **2.3.73** behaves differently on OSS: checked on a `package.json` at `--severity-threshold critical`, packages with only lower-severity findings (`express`, `jquery`, `on-headers`) were left out of the result entirely, so nothing is returned for them and no cleared item is shown. The empty-list mapping is kept because other CLI versions or scanners can still return it.

| # | File | Change |
|---|---|---|
| G1 | `CxExtension/CxAssist/Realtime/Utils/VulnerabilityMapper.cs`, `OssService.cs`, `ContainersService.cs` | `FromOss` and `FromContainers` take the confirmed threshold. A package or image with no vulnerabilities is mapped to Ok (green gutter, no Error List row) only when a threshold is set and its Status is below it. With no threshold, or a Status at or above it, the Status severity is kept, so a real risk is never hidden by an empty list. Malicious and Unknown are always kept. Before, it showed as a "Medium" finding with the text "No vulnerabilities found". |
| G2 | `ast-visual-studio-extension-tests/.../VulnerabilityMapperTests.cs` | Two tests that expected the old behaviour were changed. New tests cover each graded status and the Malicious case. |

## 6. Behaviour

| Scenario | Result |
|---|---|
| Default (High) | Only High and Critical findings, until the user picks another level. |
| Threshold raised (for example to High) | After Apply, every open document and the OSS manifests are rescanned. Medium and Low findings disappear from the Error List, gutter and Findings window. Files that are closed keep their old findings until they are opened again. |
| Threshold lowered | Same rescan. The lower findings come back for every open document and the manifests. |
| Ignored finding below the threshold | Hidden from the Ignored Findings tab. It stays in the ignore file and returns when the threshold is lowered. |
| Not logged in | Dropdown disabled and shows the saved level. The saved value is not overwritten. |
| Logout | The saved threshold is kept. |
| Log out, then log in again | The saved level is restored from the settings store. |
| Stored value is corrupt or unknown | Treated as "High". |

## 7. Caching

There are two in-memory stores. Nothing is written to disk except the ignore list.

| Store | Where | Role |
|---|---|---|
| `_lastScannedContentFingerprint` | `BaseRealtimeScannerService` | Per file, the SHA-256 of the last successfully scanned content. Skips the CLI call when the content is unchanged. Editor-typing scans bypass it. |
| `_rawFileToIssues` and `_fileToIssues` | `CxAssistDisplayCoordinator` | Raw and filtered findings per file. Used by the Error List, gutter icons and Findings window. The ignore and revive actions re-filter from the raw store without rescanning. |

**Why a threshold change is not blocked by the cache:** Apply stops the scanners, which resets each scanner instance (`SingletonScannerBase.ResetInstance`) and its fingerprint dictionary. Then it rescans the open documents and the OSS manifests (see below). Closed files get a fresh fingerprint dictionary, so they are not skipped when they are next scanned. The stored findings are already thresholded, because the CLI filtered them.

**What "rescan" means.** After Apply, `RealtimeScannerHost.ResyncFromPersistedSettingsAsync` runs three steps:

| Step | What happens |
|---|---|
| 1. Stop | `UnregisterAsync` unregisters every scanner (ASCA, OSS, Secrets, Containers, IaC) and clears the OSS sweep marker. |
| 2. Start | `RegisterFromPackageAsync` registers the scanners that are enabled in Settings. The OSS scanner starts a sweep of all dependency manifests under the solution folder. |
| 3. Rescan | Normally `TriggerCurrentDocumentScanAsync` sends the file in the active editor tab to every enabled scanner. When the Severity Threshold changed, `TriggerOpenDocumentsScanAsync` does this for every open document, active one first. Each scanner scans it only if the file type suits it, for example Secrets and ASCA for source files, IaC for Terraform or YAML, Containers for Dockerfiles. |

Only a threshold change rescans all open documents. A normal Apply, login or restore still rescans just the active document. The threshold change is signalled by `CxOneAssistSettingsModule.SeverityThresholdChanged`, which `CxWindowPackage` turns into the `rescanAllOpenDocuments` argument of `ResyncFromPersistedSettingsAsync`. Closed files are scanned again when they are opened.

## 8. How findings are shown in the Error List

`CxAssistErrorListSync` listens to `CxAssistDisplayCoordinator.IssuesUpdated`. On each update it clears its tasks and rebuilds the list.

- Only problem severities are included. Ok, Unknown and Ignored are dropped.
- IaC, ASCA, OSS, Secrets and Containers findings are grouped by line, with one row per line.
- Each row is created as an Error. The real severity appears only in the text.
- Rows navigate to the finding. The right-click menu uses `HelpKeyword = "CxAssist:<id>"`.

## 9. Testing

| Test | Status |
|---|---|
| `SeverityThresholdOptionsTests` (new): value mapping, the default, invalid input, injection attempt, `CxConfig` default. the editable-list guard, the helper text. | Done |
| Manual CLI check (see section 3) | Done |
| `CxWrapperSeverityThresholdArgumentsTests` (new): for OSS, Secrets, IaC, Containers and ASCA, the `--severity-threshold <level>` argument is added, an explicit value beats the configured one, and an unset or invalid value adds nothing. The wrapper builds the arguments in `BuildRealtimeScanArguments` and `BuildAscaArguments`, so no cx.exe is run. | Done |
| Integration test with a real scan and a threshold, next to `OssRealtimeTest.cs` | Not done |
| Manual test in Visual Studio (see section 10) | Not done |

**Manual test plan (in Visual Studio):**
1. Log in and enable the realtime scanners.
2. Open a file with findings of several severities, for example `package.json` with vulnerable packages, or a file with a secret.
3. Set the threshold to High and click Apply. Check that only High and Critical findings remain in the Error List and editor.
4. Set it to Low and click Apply. Check that the lower findings return.
5. Restart Visual Studio. Check that the dropdown keeps its value.
6. Log out and back in. Check that the value is kept.

## 10. Known limitations and open items

- **Closed files:** findings for files that were closed before the threshold changed stay as they were until the file is opened again.
- **Legacy ASCA service:** `CxExtension/Services/ASCAService.cs` builds its own wrapper from the main preferences page and does not apply the threshold. The newer realtime ASCA service does. Decide whether the legacy path is still live.
- **Malicious packages and images** always appear (CLI behaviour). Make sure the UI text does not promise otherwise.
- **Error List category** is always Error, so severity is visible only in the row text. This is existing behaviour.
- **Tests:** the pending wrapper and integration tests are listed in section 9.
- **Bundled CLI version:** `Resources/cx.exe` and `checkmarx-ast-cli.version` are now **2.3.73**. Older CLIs (2.3.69 and earlier) do not know `--severity-threshold`, and with the default level (High) every realtime scan sends it, so the bundled CLI must never go back below a version that supports the flag. `.github/scripts/update_cli.sh` and the `update-cli` workflow handle later bumps.
- **Filtered-out packages (CLI 2.3.73):** when a threshold hides every finding of an OSS package, the CLI leaves that package out of the result instead of returning it with an empty list. The ignore-file cleanup (item I5 in section 5.3) therefore has to skip entries below the threshold, or those entries would be deleted. This was reproduced in manual testing before the fix.
