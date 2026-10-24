# Windows CI and release

The workflows target Windows x64 and use the SDK pinned in `global.json`.
`.github/workflows/ci.yml` runs for pull requests and pushes to `master`, and can
also be started manually. It performs a locked restore, Release solution build,
and all offline tests. API credentials, user settings, desktop input, and live AI
requests are not used. TRX results are uploaded even when a build or test fails;
the gate also rejects missing results and zero executed tests.

`.github/workflows/release.yml` can be run manually to build artifacts under a
clearly marked development package identity. Manual runs never create a GitHub
Release. A pushed `vMAJOR.MINOR.PATCH` tag, optionally followed by a SemVer
prerelease suffix such as `-rc.1`, first runs the same regression workflow. It
then builds and verifies all artifacts. Only after both succeed does the final
job create the GitHub Release. Stable tags create a regular release; tags with a
prerelease suffix create a prerelease. Windows package numeric components must
fit the 0–65535 AppX version range.

## Outputs

- `GhostEdit-win-x64-vX.Y.Z-portable.zip`: self-contained x64 app, third-party
  notices, license texts, and corresponding EasyDict source. It omits PDBs,
  tests, UI preview, credentials and user settings. Settings continue to live
  under `%APPDATA%\GhostEdit`; WebView2 Evergreen Runtime remains a prerequisite.
- `GhostEdit-win-x64-vX.Y.Z.msixupload`: a ZIP-format Store upload container
  holding a real unsigned x64 `.msix` and `GhostEdit.appxsym` with the PDB from
  that same publish. MakeAppx packs and semantically validates the package by
  reopening it with `unpack`; the build also checks the manifest, executable,
  logo files, symbols and nested archive hashes.
- Each output has a separate SHA-256 manifest. The public GitHub Release contains
  only the portable ZIP and its checksum. The symbol-bearing `.msixupload` is a
  separate Actions artifact and is not published as a public release asset.

Local reproduction from the repository root (Windows with .NET 8 and Windows
SDK packaging tools installed):

```powershell
dotnet restore GhostEdit.sln --locked-mode
dotnet build GhostEdit.sln --configuration Release --no-restore
dotnet test GhostEdit.sln --configuration Release --no-build
.\scripts\Test-CiPackaging.ps1
.\scripts\Publish-GhostEditArtifacts.ps1 `
  -VersionTag v0.1.0-manual `
  -OutputDirectory .artifacts\release `
  -IdentityMode Development
```

The development identity (`GhostEdit.Windows.Development`, publisher `CN=GhostEdit
Development`) exists only to build and inspect the package. It is unsigned, cannot
be installed as a Store package, and must never be described as Store-ready. To
build a Store-identity upload, supply the exact identity assigned to this app in
Partner Center as repository **variables**:

- `GHOSTEDIT_STORE_IDENTITY_NAME`
- `GHOSTEDIT_STORE_PUBLISHER`
- `GHOSTEDIT_STORE_PUBLISHER_DISPLAY_NAME`

The tag workflow uses `IdentityMode=Store`; a missing or malformed value fails
the packaging job before any GitHub Release is created. It does not sign,
install, or submit the upload to Partner Center. Store acceptance and
certification remain a separate owner action.

When the repository is connected to GitHub, create a version tag only after the
intended commit is reviewed, then push that tag to start CI and release jobs.
This checkout currently has no Git remote configured, so no hosted Actions run,
tag push, or online release has been performed here.

## Packaging runtime review

The package manifest declares `Windows.Desktop`, minimum build 19041, x64, the
`GhostEdit.App.exe` full-trust entry point, and `runFullTrust`. The portable ZIP
and MSIX use the same Release publish. Package construction and MakeAppx
validation do not install or launch the MSIX. In particular, packaged startup
registration has not been runtime-tested: `Launch at sign-in` currently writes
the current-user Run registry key, and the MSIX does not declare a Windows
startup task. The Windows SDK package check is not a Store certification run.

## Local validation on 2026-10-25

The C1 Release build and offline regression run passed locally: 67/67 tests.
All 29 packaging, version, identity, output-path and TRX-guard assertions passed.
The development-identity build under `.artifacts/ci-local` produced:

- Portable ZIP: 80,280,731 bytes, SHA-256
  `6B01F8494271A4C5DC7DC2DC0FAE0D2A124F3ABFE720F172CFDC1DABDCE12993`.
- Unsigned x64 MSIX: 79,142,382 bytes, SHA-256
  `4F079450217DE3B5F31E468220A85B6E30F9E44E1F96134022C9E60DE6E0AE20`.
- Development-identity MSIXUpload: 78,556,893 bytes, SHA-256
  `A5CEADB831220F9AD6F95182CE8691513BA227C836816067795E3BCF051ED640`.

The portable archive had 630 entries and no PDBs. The MSIX had 628 entries,
including its manifest, executable, third-party notices, both license texts and
vendored EasyDict sources. MakeAppx packed and reopened the package; the upload
archive contained only that MSIX and `GhostEdit.appxsym`, with the x64 PDB hash
matching the same publish. This was local packaging evidence only: no GitHub
remote/hosted workflow, pushed tag, public release, MSIX installation, or Store
submission was performed. The development identity is not Store-ready.
