# Windows CI and release plan

> Superseded for active distribution by `docs/INNO_WINGET_PLAN.md` following
> wukra's 96faad0e instruction. Store/MSIX is now disabled; Store identity and
> successful MSIX packaging must no longer gate the active tag release.

Source: wukra's request d9953850 in #ghostedit-app:4e8e57df (2026-10-25).
Implementation: z-coding, task #15. Planning/review: z-master, task #14.

## Contract and reference

Build on the existing .NET 8 WPF x64 application. Reference EasyDict's
`.github/workflows/ci.yml`, `release-publish.yml`, and
`dotnet/scripts/New-StoreUpload.ps1`, without copying its identity, credentials,
workers, unrelated services, Store submission or WinGet publishing.

Current branch is master; no Git remote is configured. Implement and validate
locally without inventing a repository URL, pushing tags, or publishing a release.
The workflows must be ready to run when the owner configures the GitHub remote.
Do not report a hosted Actions run as passed without an actual run.

The requested portable product is an unpack-and-run, self-contained x64 ZIP,
retaining the current AppData settings behavior and WebView2 prerequisite.
Changing settings storage or adding arm64 support is outside this request.

## C1: regression gate

- PRs and pushes to master run on a supported Windows hosted runner, with manual
  verification available. Pin SDK from global.json and restore in locked mode.
- Build Release and run all existing offline tests (currently 67), without API
  keys, live AI calls, desktop input or reading the runner user's saved settings.
- Always upload TRX diagnostics, including on failure. Zero matched tests and
  nonzero native command exit codes must fail the gate.
- PR jobs use read-only repository permissions. No pull_request_target execution
  of untrusted checkout with write access. Keep checkout credentials unpersisted.

Acceptance: clean checkout restores/builds/tests; existing tests stay enabled;
failure propagation and artifact paths are reviewed; workflow syntax validated.

## C2: portable and Store upload builds

- Provide reusable PowerShell entry points with explicit version/output options,
  repository-relative inputs and Windows SDK discovery. Preserve the existing
  local test-package entry point or document a compatible wrapper.
- Emit versioned portable ZIP, checksum manifest, and a real .msixupload archive.
  ZIP includes license texts, notices and corresponding vendored source, excludes
  preview/test programs, user settings, secrets and PDBs.
- Create validated unsigned x64 MSIX with GhostEdit assets, executable entry,
  architecture/version/OS floor consistent with the application. Use SDK MakeAppx
  validation and inspect/reopen the package instead of renaming a ZIP to MSIX.
- The .msixupload contains the genuine MSIX (or a genuine bundle) plus .appxsym
  containing matching application PDBs from the same build. Symbol-bearing Store
  upload remains a separate Actions artifact, following EasyDict; public portable
  release assets contain no symbols. Fail on absent/mismatched payloads.
- Make Store identity configurable from repository variables/script parameters.
  Clearly separate a local development identity from a real Partner Center
  Name/Publisher/PublisherDisplayName. Missing official identity must not yield a
  purported Store-ready artifact. No secrets or certificates required for an
  unsigned Store build, no installation or certificate trust changes on this PC.
- Store startup registration and executable paths must be reviewed for packaged
  operation. Record any untested runtime behavior; packaging validation alone is
  not installation or Store certification approval.

Acceptance: build portable and development-identity MSIXUpload locally if SDK is
available; inspect actual nested archive, symbols, manifest, executable, licenses
and hashes. Official-identity path fails with a useful error when required values
are absent. Tests cover version/tag parsing and meaningful packaging failure
boundaries without duplicating implementation mechanically.

## C3: tag release wiring and handoff

- Strictly validate vMAJOR.MINOR.PATCH and optional SemVer prerelease. Reject
  invalid/overflowing versions before any publishing; map Store version to
  MAJOR.MINOR.PATCH.0 with valid numeric ranges. Derive filenames/assembly/package
  version from this single validated value. Prerelease tags set prerelease=true.
- Tag workflow runs regression before packaging, and creates GitHub Release only
  after every required artifact is built and verified. Upload portable ZIP and
  SHA256 checksums; keep Store symbols/upload in a separate Actions artifact.
- Scope contents:write to the final release job. Pass tag data through environment
  or structured inputs, not unsanitized shell source. Set concurrency to avoid
  duplicate releases for one tag and fail on missing artifact files.
- Manual verification builds artifacts without creating a release. Failed tests,
  invalid tags, or failed required packaging cannot publish a partial release.
- Document required GitHub variables, architecture, SDK/runtime prerequisites,
  workflow triggers, local reproduction commands and tag/release procedure.
  No Store auto-submission, signing keys, auto-update or WinGet flow.

Acceptance: syntax/static validation, local regression and both artifact builds;
negative version/configuration cases; minimal permissions/dependencies reviewed.
No remote presently exists, so hosted execution and actual tag release remain
explicitly unverified until the owner configures GitHub and triggers them.

## Review checkpoints

Send C1/C2 implementation for review as soon as usable; C3 can proceed alongside
fixes that do not change the artifact contract. Final handoff includes changed
files, exact verification results, output paths/hashes and unresolved runtime or
remote limitations. Do not wait for human approval between implementation steps.

## Primary documentation checked

- [Microsoft: packaging desktop apps and upload files](https://learn.microsoft.com/en-us/windows/msix/package/packaging-uwp-apps)
- [Microsoft: package numbering and upload contents](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/package-version-numbering)
- [GitHub: workflow syntax and job permissions](https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax)

Microsoft distinguishes the upload container from an installable package and
describes symbols for Store crash analytics. GitHub documents contents:write for
release creation. This plan applies those details to GhostEdit's current scope.
