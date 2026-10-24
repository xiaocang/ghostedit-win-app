# GhostEdit Windows

GhostEdit Windows is a tray application for correcting explicitly selected text. The only correction entry point is a global keyboard shortcut. Results appear in a non-activating floating window; GhostEdit never writes back to the source app. The user copies the complete corrected text and pastes it manually.

## Current candidate status

M1 passed code review and user manual validation. M2 passed z-master's Windows preview review for all five settings pages, the four floater states, opacity control, long-text work-area containment, and actual settings-page scrolling. Actual Copy pointer behavior, click-time foreground behavior, and Mac runtime visual parity remain unverified; see [docs/M2_VISUAL_QA.md](docs/M2_VISUAL_QA.md).

M3 adds independent AI service profiles for the EasyDict correction providers, per-service DPAPI key storage, prompt overrides across HTTP/Gemini/CLI adapters, model suggestions/catalog refresh, and an explicit connection test. The offline suite covers provider routes and simulated CLI processes. Service details and evidence are in [docs/M3_SERVICE_MATRIX.md](docs/M3_SERVICE_MATRIX.md). No online provider account was used for verification.

M4 passed z-master's code and offline review: settings recovery, second-instance prevention, WebView2 startup checks, and bounded asynchronous cleanup for active correction and Settings service operations are implemented. Release build and 54/54 offline tests passed. The self-contained x64 test package is ready for final user acceptance; see [docs/M4_STABILITY.md](docs/M4_STABILITY.md) for its SHA256 and the manual checks that remain unverified.

## Requirements

- Windows 10 version 2004 (build 19041) or newer / Windows 11, x64.
- .NET 8 SDK 8.0.416 (pinned by `global.json`) to build. The test package bundles the .NET 8 runtime.
- Microsoft Edge WebView2 Evergreen Runtime.
- The EasyDict correction service source is vendored under `src/ThirdParty/EasyDict`; project references are repository-relative. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for upstream revision and license details.

## Build and run

Run these commands from the repository root in PowerShell:

```powershell
dotnet restore GhostEdit.sln --locked-mode --artifacts-path .artifacts
dotnet build GhostEdit.sln --no-restore --artifacts-path .artifacts -p:Platform=x64
```

Start the tray application:

```powershell
Start-Process .\.artifacts\bin\GhostEdit.App\debug\GhostEdit.App.exe
```

Right-click the GhostEdit tray icon to open Settings or exit. The default shortcut is **Ctrl+Shift+G**. In **AI service**, select a provider type and add one or more independent profiles. Configure the default profile and any key required by that service. OpenAI-compatible gateways may accept an optional key regardless of hostname. Saved keys are protected using Windows DPAPI for the current Windows user at `%APPDATA%\GhostEdit\settings.json`; the app never displays a saved key again. **Test connection** sends a short synthetic correction request only when clicked. Model catalog refresh is also explicit; it does not install or download model weights.

To run offline core tests:

```powershell
dotnet test tests\GhostEdit.Core.Tests\GhostEdit.Core.Tests.csproj --artifacts-path .artifacts
```

Build a portable x64 test package (application and runtime files, third-party notices and vendored EasyDict source; no preview app, tests, or user settings):

```powershell
.\scripts\Build-TestPackage.ps1
```

The output is `.artifacts\GhostEdit-win-x64.zip`. The z-master reviewed test package is 80,382,148 bytes with SHA256 `2DCFA46C2A19B7A359E9C89EC49BFCAA72B90FF5E8505DD96148A4EA51D05F63`. Extract it to any writable folder and run `GhostEdit.App.exe`. Microsoft Edge WebView2 Evergreen Runtime must be installed. Settings are stored under `%APPDATA%\GhostEdit`; the package contains no user configuration or API keys. See `PACKAGE_README.md` inside the archive.

### Developer UI preview

To inspect the real Settings window and synthetic loading/unchanged/corrected/error floaters without starting the tray app:

```powershell
dotnet run --project tools\GhostEdit.UiPreview\GhostEdit.UiPreview.csproj
```

This development-only tool writes a temporary key-free settings file, opens Settings in read-only preview mode, and uses only synthetic text. It does not create a tray icon, register a global shortcut or startup entry, contact an AI service, or alter the product settings file. The temporary directory is removed when the preview exits. Do not include the preview tool in the distributable package.

## M2 manual check

Use a local text editor and a test provider you are authorized to use. Do not put API keys in chat or logs.

1. Start GhostEdit and confirm the tray icon appears. Open all five Settings pages in light/dark themes. Configure an authorized provider, save, restart, and confirm settings persist without revealing the saved key.
2. In Notepad, select `She go to school yesterday.` and press **Ctrl+Shift+G**. Confirm loading appears without changing text or focus.
3. Confirm the result has red struck deletions, green additions and a Copy control. Click Copy, paste manually, and confirm the complete corrected sentence is copied without diff markup and the icon changes to a green check.
4. Check no selection and an unchanged selection. Confirm each result is clear and the unchanged card disappears after about 1.2 seconds. Trigger a service error and confirm the failure card disappears after about 2.5 seconds.
5. During loading, click outside. Confirm it closes/cancels and a late result does not return. Try a long multi-line selection near a screen edge at 100% and 150% scaling; verify readable scrolling and no work-area overflow.
6. Adjust background opacity and confirm only the floater background changes. Save and restart; confirm the value persists. Change language/tone/custom prompt and timeout, then confirm the request uses those choices with a safe test endpoint.
7. Verify startup, sound, notification, shortcut conflict rollback, and diagnostic logging if needed. Diagnostics should contain timestamps and fixed event codes only.

If no authorized provider account is available, leave online verification pending. Windows runtime visual and pointer checks are not claimed as passed; compare the candidate against the items in [docs/M2_VISUAL_QA.md](docs/M2_VISUAL_QA.md) and report any issues to the M2 reviewer.

## Configuration and logs

- Settings: `%APPDATA%\GhostEdit\settings.json`.
- Saved provider keys are DPAPI-protected for the current Windows account.
- The app does not create correction history. Optional diagnostic logs contain timestamps and fixed event codes, not selected text, provider keys, or model responses.
- A corrupt/unreadable settings file currently falls back to defaults; restore the configuration manually if this happens.

## Known limits

- Generic UI Automation `TextPattern` is the only selection reader. Controls that do not expose a selected range return an explicit unavailable/no-selection message; there is no Ctrl+C fallback, OCR, or app-specific reader.
- Live provider requests and model catalogs have not been tested with real service accounts. Use the explicit connection test with an account you control; check provider billing and model availability in that provider's service terms.
- Claude Code and Codex rely on the user's own CLI installation and sign-in. GhostEdit does not run account discovery on startup; configure an optional executable path if automatic PATH discovery does not find the CLI.
- External Ollama is only an HTTP connector to an already-running service. GhostEdit does not install, start, or download models.
- Recognized settings fields containing `null`, unknown values, and null/invalid service profiles are normalized or discarded; malformed JSON falls back to defaults. If the file itself cannot be parsed, restore or recreate it manually.
- No Mac runtime comparison capture is included. Floater and settings appearance/motion need manual comparison; the code source mappings and known differences are in `docs/M2_VISUAL_QA.md`.
- Actual Copy pointer behavior, click-time foreground behavior, outside-close cancellation, stale-result handling, long-text scrolling, and 100%/150% DPI still need manual confirmation.
- This repository vendors EasyDict under `src/ThirdParty/EasyDict`; no sibling checkout is needed. The test package includes this source and license notice. Review GPL-3.0 obligations separately before public distribution.
- Multi-display/DPI checks, other-app selection compatibility, actual Copy pointer behavior, and Mac runtime comparison remain unverified in this environment; see [docs/M2_VISUAL_QA.md](docs/M2_VISUAL_QA.md).
