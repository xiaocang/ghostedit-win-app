# GhostEdit Windows delivery record

Updated 2026-10-25. This records the reviewed local test build; it is not a public release.

## Reviewed package

- File: `.artifacts/GhostEdit-win-x64.zip`
- Size: 80,277,613 bytes
- SHA-256: `DD8387B23E8A11B3D2E73E1D22C79B7060BB4A38C5C81F005B514B6FA42504A6`
- Contents: 630 entries, including 110 vendored EasyDict source files; no PDB, user settings, credentials, UI preview, or test projects.
- License texts: EasyDict GPL-3.0 and Magpie MIT are included with `THIRD_PARTY_NOTICES.md`.
- `GhostEdit.App.dll` matches the publish output (SHA-256 `74E95620BC123AE57BBECEBD692837A08C826A4FFB755F3974F234D826EEEA59`).

The archive is the package rebuilt after z-master's final visual review. Its contents and hashes were independently checked.

## Build and verification

- `dotnet build GhostEdit.sln --configuration Release --no-restore`: 0 warnings, 0 errors.
- `dotnet test GhostEdit.sln --configuration Release --no-build`: 67 passed, 0 failed.
- `git diff --check`: passed.
- Package was built with `scripts/Build-TestPackage.ps1`; Release PDB generation is disabled for the package.

## Real synthetic correction and screenshots

The selected test input was `I has recieve the report yesterday, and it don't include the final number.` The local Codex CLI model `gpt-6-luna` returned `I received the report yesterday, and it doesn't include the final number.` The request ran through GhostEdit's production `EasyDictProviderFactory` and `CorrectionWorkflow`, with target language English. The input is synthetic; no user selection or user settings were read or changed.

- Provenance record: [final-codex-gpt-6-luna-run.json](evidence/final-codex-gpt-6-luna-run.json)
- Settings screenshot: [final-settings-codex-gpt-6-luna.png](evidence/final-settings-codex-gpt-6-luna.png)
- Corrected floater screenshot: [final-correction-gpt-6-luna.png](evidence/final-correction-gpt-6-luna.png)

The floater screenshot replays the verified result in an isolated preview. It does not represent a second model request or a real global-hotkey capture.

The follow-up Settings alignment review is documented in [o4-magpie-ghostedit-settings-compare.png](evidence/o4-magpie-ghostedit-settings-compare.png) and [o4-review-settings-codex-gpt-6-luna.png](evidence/o4-review-settings-codex-gpt-6-luna.png). The reviewer checked actual sidebar expansion/collapse, dropdown selected text, provider icon menu, and editable Codex model field. The screenshot's Settings window is a read-only preview.

## User acceptance limits

The package is for local Windows testing and is not code-signed or configured for public distribution or automatic updates. WebView2 Evergreen Runtime is required. The user should close an older GhostEdit instance, extract this archive to a writable folder, and run `GhostEdit.App.exe`.

The reviewed evidence does not claim real non-activating Copy behavior, confirmed horizontal-wheel movement, broad compatibility across all UI Automation controls, multi-display/DPI coverage, or runtime parity with macOS. The Windows reduced-motion branch was checked in source; the system preference was not changed for testing. Final screenshots used an isolated preview, not an actual selected-text hotkey flow.
