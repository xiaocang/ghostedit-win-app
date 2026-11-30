# Windows CI and Inno / WinGet release

The active public distribution is an unsigned per-user x64 Inno Setup installer.
The old Store/MSIX workflow is disabled and removed from active release jobs.
The portable ZIP script remains a local test helper and is not a release asset.

## Regression and workflow behavior

`.github/workflows/ci.yml` runs locked Release restore/build, offline tests, TRX
failure/empty-result checks and packaging-contract assertions on pull requests,
master pushes, and manual runs. No credentials, user settings, desktop input or
live AI requests are used.

Pushing `vMAJOR.MINOR.PATCH` triggers a GitHub release. Pushing
`vMAJOR.MINOR.PATCH-rcN` (such as `v1.2.3-rc10`) triggers a GitHub prerelease.
All version components and `N` use decimal digits. The installer requires
`MAJOR`, `MINOR`, and `PATCH` to be in the range 0–65535 with no leading zeroes.

Tag pushes and manual runs use the same regression gate, download and verify
the pinned Inno Setup 6.7.3 NuGet
compiler package, extract it on the disposable Windows hosted runner, build the
versioned setup EXE and SHA256, and upload those two artifacts.
Manual runs never publish. A tag creates a GitHub Release only after exact asset
and checksum verification. Stable tags can optionally submit an update to
WinGet after the release succeeds; prereleases never do. Only the release job
has `contents: write`.

The installer uses a fixed GhostEdit AppId, x64 installation mode, Windows 10
build 19041 minimum, and a per-user default directory under
`%LOCALAPPDATA%\Programs\GhostEdit`. Silent install skips the post-install
launch. Silent uninstall does not reboot, force-close GhostEdit, or delete
`%APPDATA%\GhostEdit` settings or protected keys. The installer is unsigned;
Windows may show its normal download/security prompts.

## Local installer build

Requirements: Windows, .NET SDK 8.0.416 from `global.json`, and Inno Setup 6.7.3.
The script discovers `ISCC.exe` through `INNO_SETUP_ISCC`, the usual Inno Setup
installation paths, or `PATH`. It reports a clear prerequisite error and never
installs software automatically. Set `GHOSTEDIT_PUBLISHER` only after the owner
has chosen the actual publisher label; an empty value does not block a local
installer build.

```powershell
dotnet restore GhostEdit.sln --locked-mode
dotnet build GhostEdit.sln --configuration Release --no-restore
dotnet test GhostEdit.sln --configuration Release --no-build --no-restore
./scripts/Test-CiPackaging.ps1
./scripts/Build-GhostEditInstaller.ps1 -VersionTag v1.2.3 -OutputDirectory .artifacts/release
```

The build creates `.artifacts/release/GhostEdit-v1.2.3-x64-setup.exe` and a
matching `.sha256` manifest. It publishes a self-contained Release x64 payload,
then adds `THIRD_PARTY_NOTICES.md`, both license texts and the corresponding
vendored EasyDict source. PDBs, test projects, preview tools, settings and
credentials are excluded. It does not require Windows SDK MakeAppx. Outputs and
staging are constrained to `.artifacts` and reparse points are rejected.

The candidate compiled locally with the NuGet-signature-verified Inno Setup
6.7.3 compiler archive. Its payload is checked before compilation and its
Authenticode signature is required to be `NotSigned`. I did not install or
uninstall the candidate on the owner's working PC. Hosted CI compiles and runs
silent install, same-version reinstall, and uninstall only on a disposable
runner; that does not verify an older-to-newer version upgrade. Local lifecycle
testing is blocked unless the caller explicitly passes
`-AllowLocalDisposableRunner`, and should only run in a disposable account or
VM. The repository has no Git remote configured, so hosted workflow runs, tag
release, public download URLs and WinGet submission remain unverified.

## WinGet onboarding and updates

The installer is compatible with `InstallerType: inno`, x64 and user scope. Its
WinGet ProductCode is the Inno uninstall registry key derived from the fixed
AppId: `{F4D0D32A-4A5B-48AB-9A87-C5DCAC3B25A1}_is1`. The manifest generator
takes the real versioned setup file and computes its SHA256; the package identifier, publisher,
license and immutable HTTPS URLs must come from the owner. It refuses prerelease
versions and never submits anything.

Once those values are known, generate a local review-only three-file manifest
sample from the actual release asset:

```powershell
./scripts/New-GhostEditWinGetManifest.ps1 `
  -VersionTag v1.2.3 `
  -InstallerPath .artifacts/release/GhostEdit-v1.2.3-x64-setup.exe `
  -InstallerUrl '<owner-confirmed immutable HTTPS release URL>' `
  -PackageIdentifier '<registered dotted PackageIdentifier>' `
  -Publisher '<owner-confirmed publisher>' `
  -PackageUrl '<owner-confirmed project URL>' `
  -License '<confirmed product license>' `
  -LicenseUrl '<owner-confirmed license URL>'
```

The output under `.artifacts/winget-manifest-sample` is explicitly a local
verification sample and is not submitted. Run `winget validate` on that folder
when the Windows Package Manager client is available. Before first publication,
the owner must choose/register the package identity, confirm publisher/license
metadata and public immutable release URL, review the generated manifests, and
submit the first version through the WinGet community repository's onboarding
process. The automated `winget-releaser` path only updates an already-existing
package; it cannot bootstrap the first listing.

After first listing, optional stable-release update submission is disabled by
default. To enable it, configure repository variable
`GHOSTEDIT_WINGET_PUBLISH_ENABLED=true`, set
`GHOSTEDIT_WINGET_PACKAGE_IDENTIFIER` to the registered identifier, and add
`WINGET_TOKEN` as a repository secret. The EasyDict-referenced WinGet Releaser
action requires a classic GitHub PAT with `public_repo` scope and a fork of
`microsoft/winget-pkgs` owned by the repository account; configure it only after
the package exists in the community catalog. Missing identifier or token skips
only the WinGet update and writes setup instructions to the workflow summary; it does
not fail the already-published installer release. Never put the token in a
workflow variable, source file, command line, or manifest.

## Current identity and release limits

No public repository URL, registered WinGet PackageIdentifier, publisher,
product license declaration, or release URL has been supplied. Therefore this
checkout contains no fake production manifest values, and no WinGet package or
submission is claimed. The `AppPublisher` field is left empty unless the owner
sets `GHOSTEDIT_PUBLISHER`; the owner should configure that value before a public
release so Add/Remove Programs and the WinGet locale manifest agree.

The installer setup executable itself is unsigned. No code-signing identity or
certificate is configured. Existing `scripts/Build-TestPackage.ps1` remains
available for local portable-package checks only.
