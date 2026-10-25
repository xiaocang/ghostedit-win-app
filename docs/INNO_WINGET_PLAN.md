# Inno Setup and WinGet plan

Source: wukra 96faad0e in #ghostedit-app:b745064c, 2026-10-25.
Planning/review: z-master task #16. Implementation: z-coding task #17.

This overrides the Store/MSIX distribution requirements in CI_PLAN.md. Preserve
offline regression, strict version parsing and minimal permissions. Do not run
Store/MSIX builds in ordinary PR/manual/tag CI; remove the active release's
dependency on SDK MakeAppx and all Store identity variables. Historical MSIX
scripts may remain explicitly disabled/opt-in for future work, with docs clear.

## I1: real x64 Inno installer

- Reference EasyDict's dotnet/installer/Easydict.iss and release-publish.yml,
  adapting only installation/release concerns. Use a new fixed GhostEdit AppId;
  never copy EasyDict product identity, URLs, protocols, browser bridge or tasks.
- Compile a self-contained Release payload with Inno Setup 6 into a versioned
  x64 setup EXE and SHA256. Include existing notices, both license texts and
  corresponding vendored source; exclude PDBs, previews/tests/config/credentials.
- Per-user install without elevation by default, consistent x64/Windows19041
  floor. Stable AppId, uninstall entry, publisher/display version and executable
  path must match WinGet metadata across upgrades. Support documented silent
  install/uninstall without reboot or launching the app. No forced process kill,
  no startup registration or configuration overwrites by the installer. Retain
  user settings and protected keys on uninstall.
- Preserve existing portable script as a local helper; Inno EXE is the active
  public distribution product. Reuse clean publish/payload preparation where
  practical without requiring MSIX tooling. Outputs/cleanup remain contained in
  repository .artifacts and reject reparse-point escapes.

Acceptance: actual ISCC compilation, version/architecture metadata and payload
inspection, checksum, syntax and negative-input checks. In CI's disposable
Windows runner, add silent install/upgrade/uninstall checks if practical; do not
install or uninstall on the user's working PC for review. If runtime lifecycle
cannot be checked, report that boundary explicitly.

## I2: CI and tag release switch

- PR/master regression remains offline locked Release build plus all tests/TRX
  guard and packaging contract tests.
- Manual workflow produces installer artifacts but never publishes. Tag workflow
  validates version, passes regression, compiles/verifies installer, and only
  then publishes EXE+SHA256. Contents write permission stays in release job.
- Disable/remove MSIX jobs and uploads from active workflow. No Store variables,
  MakeAppx, symbols upload or certificates required for Inno/tag path.
- Configure/check Inno on the disposable hosted runner. Discovery errors locally
  should clearly name compiler prerequisite, never trigger a system installation
  implicitly. Retain source/notice checks on final payload and exact asset/hash
  verification before release. Keep unsigned status explicit.

Acceptance: workflow syntax/static dependencies reviewed, no remaining active
Store gates, all offline tests and packaging assertions pass, real installer
output inspected. Current checkout has no remote: hosted runs and release remain
unverified; do not push a tag or publish as part of this implementation.

## I3: WinGet handoff

- Use InstallerType inno, x64 and per-user scope, with stable ProductCode/AppId
  and upgrade behavior matching the installer. Use actual setup EXE SHA256,
  valid version and an immutable HTTPS release download URL.
- Do not invent a public repository URL, publisher identity or registered
  PackageIdentifier. Parameterize these non-secret owner values. A locally
  generated sample must be marked verification-only, not submitted metadata.
- Follow EasyDict's stable-release-only WinGet submission pattern; prerelease
  skips submission. Optional automated submission must depend on successful
  release, have explicit repository configuration/credential gating, and skip
  cleanly with actionable setup instructions if not enabled. A missing WinGet
  token must not break the installer release. Never expose/create credentials.
- Document first-package onboarding versus updating an existing package, required
  variables/secrets, exact local generation/validation and later owner actions.
  No actual microsoft/winget-pkgs PR or other external submission in this task.

Acceptance: real installer SHA and generated sample agree; manifest schema and
installer metadata checked with available tooling. Do not claim online URL,
package registration, successful submission, acceptance or installed WinGet
behavior without evidence. Missing remote/package identity is a documented
configuration prerequisite, not a blocker to building the installer.

## Review handoff

Send actual installer and workflow candidate with verification results to the
source thread. Reviewer owns only plan/review files; coding owns implementation
and CI.md/README. After fixes and final review, commit locally; no push/release.

References: EasyDict installer/release sources above;
[Microsoft manifest guidance](https://learn.microsoft.com/windows/package-manager/package/manifest)
and [Inno command-line parameters](https://jrsoftware.org/ishelp/topic_setupcmdline.htm).
