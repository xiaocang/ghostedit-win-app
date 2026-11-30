# Third-party notices

## EasyDict .NET correction service

GhostEdit vendors the following source projects from `easydict_win32.release` commit `3ae6d735f297c664c3b94b3233a8ef27ee8a92a8`:

- `dotnet/src/Easydict.TranslationService`
- `dotnet/src/Easydict.Llm.Streaming`

The source is under the GNU General Public License v3.0 (GPL-3.0); its license text is included at [docs/third_party/licenses/EasyDict-LICENSE.txt](docs/third_party/licenses/EasyDict-LICENSE.txt). Project references now point to the vendored relative paths under `src/ThirdParty/EasyDict`, so builds do not depend on a sibling checkout or a developer-machine absolute path. GhostEdit extends EasyDict's `GrammarCorrectionRequest` with per-request system and user prompt overrides, and adds an explicit executable-path option to its Codex CLI service. These modifications are contained in the vendored source tree. The encrypted upstream `Resources/EncryptedSecrets.json` file is intentionally excluded and is not embedded. GhostEdit does not import EasyDict user settings, credentials, or shared secrets.

The vendored projects currently include the upstream TranslationService project sources required to compile EasyDict's correction providers. GhostEdit registers only the 13 correction integrations documented in [docs/M3_SERVICE_MATRIX.md](docs/M3_SERVICE_MATRIX.md); translation APIs, OCR, browser extensions, local model workers and model weights are not used by the app. Review GPL-3.0 compliance for any future distribution; this notice is not a substitute for release review.

## Microsoft WebView2

The WPF app uses the `Microsoft.Web.WebView2` NuGet package at version `1.0.3967.48`. The package is obtained from NuGet and remains unmodified. Its license and notices are included in the restored package metadata.

## Magpie provider icons

The AI provider marks in Settings are rasterized from the corresponding SVG files in `yetone/magpie`'s `internal/gui/assets/icons` directory. The original Magpie project is MIT licensed; its license is included at [docs/third_party/licenses/MAGPIE-MIT-LICENSE.txt](docs/third_party/licenses/MAGPIE-MIT-LICENSE.txt). `scripts/Generate-ProviderIcons.ps1` records the conversion process. The GhostEdit mascot and the fallback marks for providers without a Magpie icon are original GhostEdit assets.

## Completion sound

The completion sound is `glass_001.ogg` from Kenney's [Interface Sounds](https://opengameart.org/content/interface-sounds), dedicated to the public domain under [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/). It was obtained as `Glass.aiff` from [Darling](https://github.com/darlinghq/darling/blob/faf2aca8d2e88cd156f8d0b4d1860772ab5fd6ec/src/sounds/SOURCES.txt) and converted to WAV. This is not the macOS system sound.

## .NET package dependencies

The app also references `System.Security.Cryptography.ProtectedData` `8.0.0` for Windows DPAPI. Test-only dependencies are declared in `tests/GhostEdit.Core.Tests/GhostEdit.Core.Tests.csproj`. No dependency includes model weights or a local inference engine.
