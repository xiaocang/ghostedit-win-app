# GhostEdit for Windows

When drafting emails or messaging colleagues, select any sentence you want to double-check and press **Ctrl + Shift + G**. GhostEdit pops up right next to your active app, showing exactly what changed with clear red and green diff highlights. Review the improvements before deciding to replace your original text.

![GhostEdit for Windows preview: select a sentence, press Ctrl + Shift + G, and review the correction popup](docs/media/correction-walkthrough.gif)

*Illustrative animation, not a live screen recording. The correction popup is captured from the Windows app; the surrounding editor and transitions are a visual guide.*

## First Proofreading

1. Launch GhostEdit. In the Windows taskbar notification area (system tray), right-click the GhostEdit icon and choose **Settings**.
2. Go to **AI service** and select a provider you have access to, such as OpenAI, an OpenAI-compatible service, or Codex CLI. Follow the on-screen prompts, check **Use as default service**, and click **Save changes**. Future shortcut triggers will automatically use this profile.
3. Switch back to your editor or chat app, select a sentence, and press **Ctrl + Shift + G**. GhostEdit sends the selected text to your default AI service for proofreading.
4. Review the suggested changes in the floating window. Red strikethroughs indicate removed words, and green indicates additions. When satisfied, click **Copy** and press **Ctrl + V** to paste back into your application. You stay in full control of when your text is updated.

![Example correction popup with clear diff highlights for spelling and grammar](docs/media/result.png)

## Switch Providers or Customize Your Writing Style

**One shortcut, multiple AI providers.** Save multiple service profiles and switch between them anytime in Settings. Changing the default service seamlessly updates the provider used for all subsequent proofreading requests.

![AI service settings showing provider selection, saved profiles, and model options](docs/media/service.png)

**Keep your authentic voice.** Fix spelling and grammar while preserving your original language and tone. You can also configure target language translation, choose a writing style, or provide custom instructions.

![General settings showing the global shortcut, target language, and tone options](docs/media/general.png)

*Settings screenshots use the read-only developer preview and example service configuration.*

## Getting GhostEdit

Compatible with 64-bit Windows 10 (version 2004 or later) and Windows 11. Run the installer to start GhostEdit from the Windows Start menu.

## Project and License

GhostEdit for Windows is a native Windows adaptation of the original GhostEdit project. [Original GhostEdit repository](https://github.com/nareshnavinash/GhostEdit) · [Original native macOS repository](https://github.com/nareshnavinash/GhostEdit-mac-app)

The Windows project is licensed under GNU GPL v3.0. Third-party components retain their own licenses. [License](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md) · [Privacy](PRIVACY.md) · [Security](SECURITY.md)
