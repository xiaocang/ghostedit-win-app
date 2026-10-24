# GhostEdit Windows test package

This is an x64, self-contained .NET 8 test build. Extract the archive to a writable folder and run `GhostEdit.App.exe`. It requires Windows 10 version 2004 (build 19041) or newer and Microsoft Edge WebView2 Evergreen Runtime. If WebView2 is missing, GhostEdit displays an installation prerequisite message and exits.

GhostEdit is a tray app. Right-click its notification-area icon to open Settings or exit. The default correction shortcut is Ctrl+Shift+G. Settings and DPAPI-protected service keys are stored in `%APPDATA%\GhostEdit\settings.json`; no user configuration or API key is included in this archive. A second launch reports that GhostEdit is already running and does not create another tray icon or register another shortcut.

`THIRD_PARTY_NOTICES.md` identifies the vendored EasyDict commit and license. The relevant source is included under `Source/ThirdParty/EasyDict`, and the GPL-3.0 text is under `docs/third_party/licenses`. The package omits the development UI preview and all test projects.

## Quick manual check

1. Start GhostEdit and confirm one tray icon appears. Right-click it and open Settings; switch through all five pages and confirm the navigation and Save area stay fixed while page content scrolls.
2. To use the Codex CLI, add a **Codex CLI** service profile, leave **Model** blank to use the model selected by your local Codex CLI, mark the new profile as the default, and click **Save**. The hotkey uses only the saved default service; merely selecting a provider type in the editor does not switch it. Codex CLI must already be installed and signed in. To use an API provider instead, add its profile, set it as default, enter the key directly in Settings, save, and use **Test connection**. Do not share API keys in chat or screenshots. Without an account, keep the online check untested.
3. In Notepad, select `She go to school yesterday.` and press Ctrl+Shift+G. Confirm the source text remains unchanged, the floater shows a loading/result state, and Copy yields the complete correction for manual paste.
4. Close a request while it is loading and confirm no late result reopens. Restart the app and confirm the selected service/settings persist. Launching it a second time should report that the first instance is already running.

This package is for local testing and is not code-signed or configured for public release or automatic updates. Multi-display/DPI behavior, compatibility across other selected-text controls, true non-activating Copy clicks, online provider behavior without your own account, and Mac runtime visual parity are not claimed as verified. Detailed visual limits are in `docs/M2_VISUAL_QA.md`; provider coverage is in `docs/M3_SERVICE_MATRIX.md`.
