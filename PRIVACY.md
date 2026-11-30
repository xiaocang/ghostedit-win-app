# Privacy

This notice describes GhostEdit for Windows. Your configured AI provider or gateway handles any data it receives under its own privacy and retention terms.

## Proofreading and AI services

- When you use the proofreading shortcut, GhostEdit reads the selected text in the focused app through Windows UI Automation. It sends the text needed for correction and any applicable writing instructions to your configured service or passes them to your configured CLI. A CLI can still use a remote provider. For local processing, choose a local endpoint and verify that the endpoint performs inference locally.
- API services receive the credentials needed to authenticate your requests. Refreshing the model list, testing a connection, or probing a gateway may contact that service even when you aren't proofreading. A connection test uses sample text and can include your writing instructions.
- GhostEdit does not require a GhostEdit account or upload proofreading history or diagnostic logs to a GhostEdit server.
- Copy and Replace put corrected text on the Windows clipboard. Windows clipboard history or sync can retain it if you have those features enabled.

## Data on your computer

- `%APPDATA%\GhostEdit\settings.json` stores preferences, service profiles, and custom instructions. Saved API keys are encrypted using Windows Data Protection API for the current Windows user.
- Optional diagnostic logging writes timestamps and event codes to `%LOCALAPPDATA%\GhostEdit\logs\diagnostics.log`. The app leaves it off by default.
- WebView2 may create local runtime data. AI CLIs can also keep their own settings, credentials, or history independently of GhostEdit.

To remove GhostEdit's saved preferences and credentials, exit GhostEdit and delete its `settings.json` file. You can remove its diagnostic log separately. Use Windows and your provider or CLI's controls to manage data they store.
