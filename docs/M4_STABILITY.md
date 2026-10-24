# M4 stability and test package evidence

Status: M4 and the final license-complete Windows x64 test package passed z-master's code, offline, and package review. Awaiting wukra's final hands-on acceptance; this is not a signed public release.

## Configuration recovery

`SettingsStore.Normalize` now handles explicit null strings, null service collections/items, unknown provider IDs, missing profile IDs/names/endpoints, and duplicate profile IDs. Invalid optional profiles are discarded and the default service falls back to a remaining profile. The legacy root-level endpoint/model/key shape continues to migrate into a Custom OpenAI-compatible profile. Save normalizes before writing.

`SettingsStoreTests` reads synthetic JSON containing nulls, missing/unknown values and invalid profiles; reads a legacy configuration; saves normalized settings; and reloads them to verify persistence. No real settings file or key was used.

## Developer preview isolation

`SettingsWindow` disables Test connection and Refresh models when `previewOnly` is true and both async handlers also return before creating an `HttpClient` or provider request. Save remains disabled. This closes the gap between the preview's no-network notice and its actual controls.

## Startup stability

- A named per-session mutex prevents a second tray instance from creating another controller or registering the global shortcut. The second launch receives a short already-running message.
- Startup calls `CoreWebView2Environment.GetAvailableBrowserVersionString()` before creating the tray controller. If it fails, the app gives a WebView2 Evergreen Runtime prerequisite message and exits.
- The test package is self-contained for .NET 8. Its only separately installed runtime prerequisite is WebView2 Evergreen.
- `ActiveCorrectionLifetime` retains the active request task and token. The tray Exit action begins an async shutdown path, cancels the request, awaits completion with an eight-second bound, then disposes the tray/hotkey and exits WPF. It does not synchronously block the dispatcher. A timeout is logged before exit proceeds; ordinary cancellation awaits the CLI provider's process-tree cleanup.
- Settings connection and model-refresh calls register leases in an application-owned `ApplicationOperationRegistry`. Closing Settings cancels its linked operation token, while the lease stays registered until the async handler finishes unwinding. The tray exit path closes Settings and awaits all registered service operations along with the active correction before disposing the host; already-closed Settings windows remain covered by the registry.
- `HostShutdownAfterCliHangWaitsUntilChildProcessIsCleanedUp` starts the fake Claude CLI in hang mode, waits for its explicit `hang-ready` marker, invokes the same active-request lifetime used by the tray host, awaits shutdown, and verifies the CLI PID is gone.
- `SettingsConnectionOperationRemainsTrackedAfterWindowCloseUntilCliCleanup` starts a fake hanging Claude connection test, simulates Settings closing (cancel only), confirms its lease remains registered while the async handler unwinds, then runs the app-wide wait and verifies the lease and CLI PID are gone before host exit.

The current validation computer runs Windows 11 build 26200 and has WebView2 Evergreen 155.0.4283.62 installed. The missing-WebView2 path and double-launch UI message have not been manually exercised in this session.

## Build and tests

Commands run with `global.json` SDK 8.0.416 and locked packages:

- `dotnet restore GhostEdit.sln --locked-mode`: passed.
- `dotnet build GhostEdit.sln -c Release --no-restore`: passed, 0 warnings and 0 errors.
- `dotnet test tests/GhostEdit.Core.Tests/GhostEdit.Core.Tests.csproj -c Release --no-build --no-restore`: 54/54 passed, including tray correction and closed-Settings CLI cleanup.
- `scripts/Build-TestPackage.ps1`: locked restore and self-contained win-x64 publish passed. z-master independently confirmed the published app DLL hash matches the package copy.

The x64 RID is fixed by `Directory.Build.props` so normal restores, builds, tests, preview runs and package publishing use the same locked target.

## Package inspection

The previous reviewed archive was `.artifacts/GhostEdit-win-x64.zip` (80,295,832 bytes), SHA256 `E1168575B9093C6AF615C5A653A0FF0F2B9497D197777F302F344C4BFBD554E4`; that hash is historical and no longer describes the current file.

The previous post-Codex candidate archive was `.artifacts/GhostEdit-win-x64.zip` (80,381,341 bytes), SHA256 `DCE78122608CE23CFEA48446F5221AFFA3B25C26D244E04EA05428DA4A02A626`. z-master found that the linked Magpie MIT license text was missing from that archive.

The current license-complete candidate archive is `.artifacts/GhostEdit-win-x64.zip` (80,382,148 bytes), SHA256 `2DCFA46C2A19B7A359E9C89EC49BFCAA72B90FF5E8505DD96148A4EA51D05F63`. Inspection found 634 entries, including 111 files under `Source/ThirdParty/EasyDict` and both linked license texts: `EasyDict-LICENSE.txt` and `MAGPIE-MIT-LICENSE.txt`. The archive contains `GhostEdit.App.exe` and `PACKAGE_README.md`; no UiPreview files, test files, `settings.json`, `EncryptedSecrets`, `.pfx`, or `.pem` entries. The packaged app DLL SHA256 `25F6B43995CEAFD212B5FDB7844CD3A29621F771FD2C8DCB2A86561CFA45329A` matches the Release publish directory. The package README explains that Codex users must add a Codex CLI profile, leave Model blank, set it as default, and save. The app configuration is created separately at `%APPDATA%/GhostEdit/settings.json` after the user runs the app.

z-master passed M4 after independently rerunning the Release build and all 54 offline tests, reviewing configuration normalization, preview isolation, the combined eight-second async shutdown wait (including services from closed Settings windows), and the previous package contents. After the license-copy script correction, z-master independently confirmed the final archive contents and hash; production source and tests did not change in that packaging-only correction.

Package contents were inspected, but the app was not launched from the extracted archive in this session because that would create tray/startup state in the current user profile. The build does not depend on sibling checkout paths.

## Manual checks still needed

These checks are not represented as passed by offline tests or package inspection:

- Run the package from an extracted, relocated folder and verify tray startup, duplicate-launch behavior, WebView2 prerequisite error handling, and clean Exit.
- Check selection reading in Notepad, browser text fields, VS Code and a terminal; unsupported controls must remain explicit and must not trigger synthetic Ctrl+C.
- Exercise monitor edges, multiple displays, 100%/150%/200% scaling, long Unicode/multiline input, foreground behavior, actual non-activating Copy pointer clicks, external-close cancellation, and rapid repeated requests.
- Compare floater visuals/motion with a running Mac reference. Current Mac runtime comparison, real provider requests, and the above hardware/input interactions remain unverified.
- Verify Windows Startup registration, notification and sound toggles with a human-visible run.
