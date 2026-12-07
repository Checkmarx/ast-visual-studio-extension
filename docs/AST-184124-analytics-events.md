# AST-184124: Visual Studio IDE — Emit Event Data for Analytics & Gainsight Dashboard

| | |
|---|---|
| **Epic** | AST-184124 (parent delivery: CX-3221, initiative CX-3281) |
| **Component** | Checkmarx One Visual Studio Extension (VS 2022 / VS 2026) |
| **Status** | Draft for review |
| **Upstream design** | Enhance Dev Assist Analytics Dashboard For Customers With ROI & Metrics Usage — Technical Design |

## 1. Overview

The Dev Assist analytics dashboard needs consistent, per-developer usage data from every IDE plugin.
This document describes how the Visual Studio extension emits four events — **Installation, Login, Scan, Remediation** —
through the Checkmarx CLI (`cx.exe telemetry ai`), which forwards them to the Realtime Scanner API (`POST /api/realtime-scanner/log`)
and from there to RabbitMQ.

The extension never calls the REST API directly (project rule). It only builds CLI arguments; the CLI adds the token-derived
identity (tenant, user) and sends the request.

### 1.1 In scope
- Emit Installation, Login, Scan and Remediation events with the common envelope.
- Replace the current per-severity scan events with a single event per scan.
- Capture the repository URL for scan and remediation events.
- Keep the existing click events (`viewDetails`, `Ignore`, `ignoreAll`) working on the new path.

### 1.2 Out of scope
- Metric calculation, aggregation, dashboard UI, Gainsight integration (Analytics/Platform teams).
- Logout, Uninstall, Disable events (not capturable from a VS extension).
- Feature-flag evaluation (`DEV_ASSIST_ANALYTICS_ENABLED`, `USAGE_DEV_ASSIST_API_ENABLED`) — enforced server-side; the extension always emits.

## 2. Current State

| Area | Location | Behaviour today |
|---|---|---|
| CLI telemetry call | `CxWrapper/CxWrapper.cs` `TelemetryAIEvent` | Sends only `--ai-provider --type --sub-type --engine --problem-severity --scan-type --status --total-count`. |
| Click events | `CxAssist/Core/TelemetryService.cs` | `fixWithAIChat`, `viewDetails`, `Ignore`, `ignoreAll`. `aiProvider` is hardcoded to `"Copilot"`. |
| Scan events | `BaseRealtimeScannerService.LogRealtimeDetectionTelemetry` | Only sent when issue count > 0; no severity breakdown, no failure event, no repo URL. |
| Fix with AI | `CxAssistCopilotActions.SendFixWithAssist` | Event is logged **before** the prompt is built/sent, so it records intent, not delivery. |
| Authentication | `CxPreferences/CxPreferencesUI.cs` (`AuthValidate` at two call sites), `CxPreferencesUI.IsAuthenticated()` | No telemetry on login. |
| `--agent` flag | `CxConstants.FLAG_AGENT` / `EXTENSION_AGENT` | Added to every CLI call by `ExecuteCliCommand`; must stay unchanged. |
| Bundled CLI | `checkmarx-ast-cli.version` | `2.3.69` — does not yet accept the new flags (see §8). |

## 3. Event Catalogue

| Event | `type` | Trigger in Visual Studio | Event-specific data |
|---|---|---|---|
| Installation | `install` | Once per installation, after the first successful login (a token is required to send) | `installationId`, `installationTimestamp` |
| Login | `authentication` | Successful or failed credential validation initiated by the user (API key or OAuth) in the settings page. Not the silent validation at startup | `authMethod`, `loginTimestamp` |
| Scan | `Scan` | Once per realtime scan completion, for all five engines (OSS, Secrets, IaC, ASCA, Containers), including failures and zero findings | `engine`, `totalCount`, highest `problemSeverity`, `statusResult` severity breakdown, `repoUrl`, `apiVersion` |
| Remediation | `click` / `fixWithAIChat` | After the "Fix with Checkmarx One Assist" prompt has been delivered to the AI assistant | `aiProvider`, `vulnerabilityId`, `remediationMode`, `engine`, `problemSeverity`, `repoUrl` |

### 3.1 Common envelope (every event)

| Field | Value for Visual Studio | Source |
|---|---|---|
| `agent` | `Visual Studio` | constant |
| `agentVersion` | Running VS version, e.g. `17.12.3` | `IVsAppId`/DTE `Version` at runtime |
| `cxPluginVersion` | Extension version | VSIX manifest / assembly version |
| `pluginType` | `IDE` | constant |
| `uniqueId` | `<uuid>_<OsUserName>` — generated once, persisted | new `TelemetryIdentity` |
| `machineUniqueId` | Windows machine GUID | `HKLM\SOFTWARE\Microsoft\Cryptography\MachineGuid` |
| `sessionId` | UUID generated per VS session | new, in-memory |
| `status` | `success` or `failure` (lowercase; the CLI only creates a session id for lowercase `success`) | per event |
| `statusResult` | Message per design §5.3; empty on success except scan | per event |
| `timeStamp` | RFC 3339 | set by CLI/server |

`tenantId` and `userId` are derived server-side from the token; `userEmail` and tenant name are intentionally not sent.

### 3.2 Scan `statusResult`
One event per scan. The severity breakdown is carried as a comma-separated list, e.g. `Critical=10, High=2, Medium=4, Low=8, Info=6`.
`problemSeverity` is the highest severity present. On failure: `Scan failed. Reason: {reason}, Error Code: {code}`.

## 4. Design

### 4.1 Components

```
CxWrapper/
  Models/TelemetryEvent.cs   model: event fields + EventAttributes dictionary
  CxConstants.cs             new flags
  CxWrapper.cs               SendTelemetryEvent(TelemetryEvent) builds args, runs `cx telemetry ai`,
                             falls back to the legacy format when the CLI says "unknown flag"
CxAssist/Core/
  TelemetryService.cs        single entry point: Send(TelemetryEvent); fire-and-forget, never throws
  TelemetryContext.cs        agentVersion (devenv.exe version), cxPluginVersion, pluginType=IDE
  TelemetrySanitizer.cs      redacts tokens/keys and caps free text at 256 characters
  RepoUrlResolver.cs         .git/config origin -> credential-free https URL (cached per folder)
  (installationId storage is added with the Installation event, see subtask 2)
```

`TelemetryService` becomes the only class that other code calls. `LogFixWithCxOneAssist`, `LogViewDetails`,
`LogIgnoreThis`, `LogIgnoreAll` remain as thin methods so existing call sites do not change; internally they build a `TelemetryEvent`.
The old `TelemetryAIEvent` / `LogUserEventTelemetry` / `LogDetectionTelemetry` wrapper methods are removed once all call sites migrate.

### 4.2 CLI invocation

```
cx.exe telemetry ai
  --type "Scan" --sub-type "scantriggerd"
  --engine "Oss" --problem-severity "High" --total-count 14
  --agent-version "17.12.3" --cx-plugin-version "2.0.x" --plugin-type "IDE"
  --repo-url "https://github.com/acme/repo"
  --status "success" --status-result "Critical=0, High=14, Medium=0, Low=0, Info=0"
  --api-version "v2" --event-attributes "apiVersion=v2;pluginName=Checkmarx One Assist"
  --agent "Visual Studio_<version>"
```

Flags verified against ast-cli branch `feature/AST-186973-tele` (`internal/commands/telemetry.go`): `--agent-version`, `--cx-plugin-version`,
`--plugin-type`, `--repo-url`, `--status-result`, `--api-version`, `--event-attributes` (`key=value;key=value`, values must not contain `;`).
The CLI has **no** `--unique-id`, `--machine-unique-id` or `--session-id` flags; its request struct carries `uniqueId` and `sessionId` itself
(the upstream design says the CLI adds these). The extension therefore does not send them, and `machineUniqueId` is not in the CLI request struct at all.
`installationId` and `authMethod` travel inside `--event-attributes`. Final names must be re-checked against the released CLI (§8). Constants are centralised in `CxConstants.cs`
so a rename is a one-line change. All calls keep the mandatory 30-second timeout.

### 4.3 Identity and persistence

| Value | Lifetime | Storage |
|---|---|---|
| `uniqueId` | Permanent per OS user | `HKCU\Software\Checkmarx` (same hive as existing settings) |
| `installationId` (`visual-studio-<uuid-v4>`) | Permanent per installation | same |
| `installationEventSent` flag | Permanent | same |
| `machineUniqueId` | Read on demand | Windows machine GUID |
| `sessionId` | One VS process | in memory |

The values are identifiers, not credentials, but are never written to the log pane in full.

### 4.4 Event flows

**Installation.** Visual Studio provides no install callback. On the first successful authentication, if `installationEventSent` is false,
generate/read `installationId`, send the event, and set the flag only after the CLI call succeeds (`SendTelemetryEvent` returns true only on exit code 0).
A failed send is retried on the next sign-in. The check also runs after the silent startup sign-in, so users who already had the extension before this release
report their installation on the next start. State is stored under `HKCU\Software\Checkmarx\AST\Telemetry` (`InstallationId`, `InstallationTimestamp`, `InstallationEventSent`).
The event uses `subType=installation` (RabbitMQ catalogue); `installationId` and `installationTimestamp` travel in `--event-attributes`.

**Login.** Hook both `AuthValidate()` call sites in `CxPreferencesUI` that run from user action (Apply / validate button). Send `success`
with `authMethod` (`APIKey` | `OAuth`), or `failure` with `Authentication failed. Reason: …, Error Code: N/A` (or the CLI exit code). A failed sign-in has no valid credential, so it is kept in the registry (`PendingLoginFailures`, newest 10, at most 30 days) with its original `loginTimestamp` and sent after the next successful sign-in, before the Installation event. The startup check in
`CxPreferencesUI.IsAuthenticated()` is not instrumented.

**Scan.** In `BaseRealtimeScannerService`, replace `LogRealtimeDetectionTelemetry(int)` with a call that receives the per-severity counts of the scan result.
Emit exactly one event per completed scan, including zero findings; emit a `failure` event from the existing `catch` block. Scanners
(`Oss`, `Secrets`, `Iac`, `Asca`, `Containers`) report to the base class through `ReportScanFindings`, `ReportScanFailure` and `ReportScanSkipped`.
The base class keeps one `ScanTelemetryContext` per running scan (`AsyncLocal`, so concurrent scans do not mix) and calls `ScanTelemetry.Emit` once when the scan ends.
Scans that did not really run (empty file) send nothing. A missing Docker/Podman is reported as a Containers scan failure.

**Remediation.** `SendFixWithAssist` now calls `SendPromptToCopilotDetailed`. Full or partial success is reported as `success`;
Copilot not installed, chat not opening or a failed hand-off is reported as `failure` with the reason. An empty prompt is also reported as a failure.

**Remediation.** In `CxAssistCopilotActions.SendFixWithAssist`, move the telemetry call to after
`CopilotIntegration.SendPromptToCopilot` returns, and set `aiProvider` from the integration actually used (`Copilot`; the clipboard fallback is reported as `failure`/not sent).
Include `vulnerabilityId` (CVE/rule id from the `Vulnerability`) and `remediationMode=DevAssist`. `viewDetails`, `Ignore`, `ignoreAll` keep the click shape.

### 4.5 Repository URL
`RepoUrlResolver` finds the git root of the open solution and reads `remote.origin.url` via `git config --get` (timeout-bound) or by parsing `.git/config`.
It strips embedded credentials (`https://user:token@…`), converts `git@host:org/repo.git` to `https://host/org/repo`, and removes the `.git` suffix.
The result is cached per solution. If no remote exists the field is omitted (optional in the contract). The "most reliable source" POC from the upstream design applies here; this resolver is the proposed outcome.

### 4.6 Threading and failure handling
- All sends run on a background thread (`Task.Run` under `ThreadHelper.JoinableTaskFactory.RunAsync`); the UI thread is never blocked (FR-07).
- `TelemetryService.Send` catches every exception, logs at WARN to the Checkmarx pane, and returns. Telemetry never breaks scanning, login or remediation.
- No automatic retry except the Installation flag (§4.4). Events are not queued across VS restarts.

### 4.7 Compatibility with older CLIs
If the CLI exits with `unknown flag`, the service sets a session-level `_legacyMode` flag and resends the event once in the previous format
(`--ai-provider/--type/--sub-type/--engine/--problem-severity/--scan-type/--status/--total-count`). Installation and Login have no legacy format and are skipped in this mode.
This keeps the extension working with the last two supported CLI versions.

### 4.8 Privacy and security
- No tokens, API keys, file paths or source code in any field. `statusResult` failure reasons pass through a sanitizer that redacts anything resembling a token/key and truncates to 256 characters.
- `repoUrl` has credentials removed (§4.5). `userEmail` is not sent; the analytics team resolves it from `userId`.
- `uniqueId` includes the OS user name as required by the upstream design; it is sent only to the Checkmarx tenant via the CLI.

## 5. Field Mapping Summary

| Design field | Visual Studio source |
|---|---|
| `sessionId`, `uniqueId`, `machineUniqueId`, `installationId` | `TelemetryIdentity` |
| `agent`, `agentVersion`, `cxPluginVersion`, `pluginType` | constants + runtime VS/VSIX version |
| `type`, `subType` | per event, §3 |
| `aiProvider` | `CopilotIntegration` result (remediation only) |
| `problemSeverity`, `engine`, `totalCount`, `statusResult` | scanner result |
| `repoUrl` | `RepoUrlResolver` |
| `eventAttributes.apiVersion` / `authMethod` / `vulnerabilityId` / `remediationMode` / `aiAgentSessionId` | per event; `aiAgentSessionId` not applicable (CLI agents only) |

## 6. Testing

### 6.1 Unit tests (xUnit + Moq, in `ast-visual-studio-extension-tests`)
- Identity: `uniqueId`/`installationId` created once and reused; `sessionId` stable within a process.
- `RepoUrlResolver`: https with credentials, SSH, `.git` suffix, no remote, non-git folder.
- Argument builder: each event produces the expected flag set; optional fields omitted when empty.
- Scan: one event per scan, correct highest severity and `statusResult` string, zero-finding and failure cases, all five engines.
- Remediation: event sent only after prompt delivery; clipboard fallback not reported as success.
- Legacy fallback: `unknown flag` triggers one resend in the old format and sets legacy mode.
- Sanitizer: tokens/keys redacted; length capped.
- `Send` never throws, including when the wrapper is null or the CLI times out.

### 6.2 Manual checklist (experimental hive, VS 2022 and VS 2026)
- [ ] Fresh profile: login sends one Installation event; second login does not.
- [ ] API-key login success and failure send Login events; startup does not.
- [ ] Save a file in each engine's file type: exactly one Scan event per scan.
- [ ] Scan with 0 findings and a forced scan failure both send events.
- [ ] Fix with AI sends a Remediation event with the correct `aiProvider` and `vulnerabilityId`.
- [ ] Block network access: UI stays responsive, no error dialogs.
- [ ] Verify payloads reach RabbitMQ in a test tenant with the feature flag on; no events with both flags off.

## 7. Requirement Traceability

| FR | Coverage in Visual Studio |
|---|---|
| FR-01 common envelope | §3.1 |
| FR-02 install | Installation only; Uninstall not capturable |
| FR-03 login with session id | §4.4, `sessionId` in envelope |
| FR-04 scan trigger flagging | Realtime scans only emitted; no automated scan source exists in this extension |
| FR-05 / FR-06 remediation, verification | Remediation event only; verify event pending the upstream POC |
| FR-07 no performance impact | §4.6 |
| FR-08 / FR-10 IDE support, common identifiers | §3.1 |

## 8. Dependencies, Risks and Open Questions

| # | Item | Impact | Owner / action |
|---|---|---|---|
| 1 | The new CLI flags are on an unreleased AST-CLI branch (`feature/AST-186973-tele`, epic AST-182268), not merged to `main` and in no tag as of 2026-12-01 (latest tag 2.3.73). Bundled CLI is 2.3.69 | Installation and Login events cannot be delivered, and scan/remediation lose the new fields, until a CLI with the flags is bundled | Confirm release version; bump `checkmarx-ast-cli.version`; §4.7 keeps old events working meanwhile |
| 2 | Exact flag names and the `--event-attributes` format | Constants may change | Verify against the released CLI help |
| 3 | Resolved: the CLI creates the session id only for lowercase `success`, so all events now send lowercase `success` / `failure` (same as the JetBrains plugin, ast-jetbrains-plugin#476) | None | Closed |
| 4 | A failed login cannot be sent without a valid credential | Failure would be lost | Kept locally (max 10, 30 days) and sent after the next successful sign-in, as JetBrains does |
| 5 | No install callback in Visual Studio | Installation is detected on first login, not at VSIX install time | Accepted; same limitation applies to other IDEs |
| 6 | Repo URL source POC still open upstream | Field may change | `RepoUrlResolver` is isolated for easy replacement |
| 7 | Verify / accept-change event | If the upstream POC fails, `fixWithAIChat` is the accept signal | No VS work until decided |
| 9 | The Confluence field table gives the install `subType` as `visual-studio-<uuid>`, while the routing-key table says `installation` | Wrong value would break routing/aggregation | Using `installation`; confirm with the Analytics team |
| 10 | The only sign-in in this extension is the API-key page; OAuth exists only for the MCP connection | `authMethod` is always `APIKey` | Revisit if an OAuth login to Checkmarx One is added |
| 11 | Resolved with item 3: lowercase status values | None | Closed |
| 12 | Scan `subType` is `scantriggerd`, the same spelling the JetBrains plugin sends | A wrong spelling breaks aggregation | Confirm once with the Analytics team |
| 13 | `apiVersion` is sent both as `--api-version` and as an event attribute (same as JetBrains) | None | Closed |
| 14 | Severity mapping (Malicious = Critical, Unknown = Info, Ok/Ignored not counted) is the same as JetBrains | Totals can differ from the UI | Closed unless Analytics disagrees |
| 15 | Realtime scanners also run once per file, so a solution with many files produces many Scan events | Higher volume than one event per user action | Matches "one event per scan" in the design; watch volume after release |
| 8 | Which AI assistants VS supports beyond Copilot | `aiProvider` values | Currently Copilot only |

## Alignment with the JetBrains plugin (ast-jetbrains-plugin#476)

The extension sends the same event shapes as the JetBrains plugins so the dashboard can aggregate across IDEs:

- Lowercase `status` (`success` / `failure`); failure text ends with `Error Code: N/A` when there is no CLI exit code.
- Click events (`viewDetails`, `Ignore`, `ignoreAll`) carry `status`, `statusResult` ("Vulnerability details opened successfully.", "Vulnerability ignored successfully.", "All vulnerabilities of this type ignored successfully."), `repoUrl` and the `vulnerabilityId` attribute.
- Every event carries `agentVersion`, `cxPluginVersion`, `pluginType=IDE` and the `pluginName` attribute (`Checkmarx One Assist`).
- Free-text reasons have tokens, URL credentials, JWTs and local file paths removed.
- Open points shared with JetBrains: every `click` event is published on the remediation routing key with `remediatedResults: 1`, so consumers must filter on `eventSubType` and `status`; `machineUniqueId` is not sent until the CLI supports it.
