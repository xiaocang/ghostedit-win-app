# Interactive UI regression checks

The provider picker has one desktop UI regression check because the reported failure
depends on real mouse input to a WPF popup item. It runs only the isolated developer
preview, which uses a unique temporary settings file and makes no provider requests.

Build the preview and run the test from an interactive Windows user session:

```powershell
dotnet build tools/GhostEdit.UiPreview/GhostEdit.UiPreview.csproj -c Release
./scripts/Test-GhostEditProviderDropdown.ps1
```

The test opens the production Settings window on the AI service page. Its preview-only
startup path expands profile management and service advanced options; the script also
uses the Settings window, provider picker, and setting-row AutomationIds to locate
controls and scroll them into view. It clicks OpenAI and Codex CLI with pointer input,
then verifies the active provider and provider-specific endpoint/key/executable rows.
It terminates only the preview process it started. Run it manually on a desktop;
unattended CI agents may not have an interactive desktop for pointer input.

The preview also supports repeatable internal captures without desktop input:

```powershell
tools/GhostEdit.UiPreview/bin/Release/net8.0-windows10.0.19041.0/win-x64/GhostEdit.UiPreview.exe `
  --capture "$env:TEMP\settings.png" --page service --ui-language zh-CN `
  --provider magpie --width 760 --height 540
```

Use `--width 900 --height 640` for the standard size, `--ui-language en` for English,
and `--provider codex` or `--provider openai` for the other supported preview profiles.
