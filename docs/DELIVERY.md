# GhostEdit Windows delivery record

Updated 2026-10-25. This records the reviewed local test build; it is not a public release.

## Reviewed package

- File: `.artifacts/GhostEdit-win-x64.zip`
- Size: 80,277,702 bytes
- SHA-256: `6A2CFEE46FD4F804165D839D2AC733A8CA313FC66A049D9EE31386EBEF0EE710`
- Contents: 630 entries, including 111 vendored EasyDict source files; no PDB, user settings, credentials, UI preview, or test projects.
- License texts: EasyDict GPL-3.0 and Magpie MIT are included with `THIRD_PARTY_NOTICES.md`.
- `GhostEdit.App.dll` matches the publish output (SHA-256 `112472E1D3DDFD642D5FA22617C66E51D0B23B18C9A262A3E4F0EC8793E66038`).

The archive is the exact package reviewed by z-master. Documentation updates after package verification did not rebuild or replace it.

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

## User acceptance limits

The package is for local Windows testing and is not code-signed or configured for public distribution or automatic updates. WebView2 Evergreen Runtime is required. The user should close an older GhostEdit instance, extract this archive to a writable folder, and run `GhostEdit.App.exe`.

The reviewed evidence does not claim real non-activating Copy behavior, confirmed horizontal-wheel movement, broad compatibility across all UI Automation controls, multi-display/DPI coverage, or runtime parity with macOS. The Windows reduced-motion branch was checked in source; the system preference was not changed for testing. Final screenshots used an isolated preview, not an actual selected-text hotkey flow.
