# Inno Setup / WinGet review

Reviewer z-master, task #16; implementation z-coding, task #17.
Source instruction 96faad0e in #ghostedit-app:b745064c supersedes Store release.

## Initial candidate review

Reviewed Inno definition, builder, lifecycle script, manifest generator, release
workflow and documentation. Active release has no Store/MSIX/MakeAppx dependency;
tag release now distributes only the setup EXE plus checksum. Manual publication
is suppressed; optional stable WinGet update requires explicit owner opt-in,
identifier and token and depends on release completion.

Changes requested in c343c09b:

- WinGet ProductCode must match the real Inno uninstall key, including `_is1`,
  rather than merely the GUID. The lifecycle script itself already constructs
  the suffixed key.
- Lifecycle recursive cleanup requires ancestor/target/subtree reparse-point
  checks as well as absolute containment. Use hidden Start-Process helpers and
  require disposable runner context or an explicit test opt-in.

The first candidate had never compiled a setup EXE, which remained an acceptance
gap despite 47 assertions and synthetic manifest schema validation. No install
or uninstall of GhostEdit was attempted on the user's working PC.

## Compiler validation tooling

Automatic approval rejected executing the official compiler setup in portable
mode with the sole reason `blocked by policy`. That setup was not executed.
Used the safer archive-only path: downloaded Tools.InnoSetup 6.7.3 NuGet package,
verified its NuGet.org repository signature with `dotnet nuget verify --all`,
checked extraction paths, and extracted compiler files under
`.artifacts/review-tools/inno-nuget-6.7.3`. No installer registration was used.

ISCC.exe runs and reports Inno Setup 6. Its help does not list the candidate's
`--no-ide-signtools/--no-signing` options. Passed the compiler path to z-coding in
131a3e00 for real compilation and compatibility fixes, requesting a pinned CI
compiler version. A compiler help invocation is not a successful app package
build; final installer evidence remains pending.

Primary references:
[Inno compiler parameters](https://jrsoftware.org/ishelp/topic_compilercmdline.htm),
[official 6.7.3 portable setup source](https://github.com/jrsoftware/issrc/blob/is-6_7_3/isportable.iss),
[Microsoft manifest guide](https://learn.microsoft.com/windows/package-manager/package/manifest).

## Final candidate review

Both requested fixes are present: WinGet uses GUID plus `_is1`; lifecycle
cleanup checks ancestor/target/subtree reparse points, helpers start hidden,
and ordinary local invocation is rejected before any installation. Independently
confirmed that local refusal. No lifecycle install was performed on this PC.

The real compiler exposed unsupported 7.x options in the first script. They
were removed for 6.7.3, numeric version resources were separated from SemVer,
and CI now downloads the pinned 6.7.3 NuGet package and verifies its repository
signature before extracting compiler files. No MSIX/Store job, variables,
symbols archive or MakeAppx requirement remains in the active release workflow.

Final stable candidate independently checked:

- File: `.artifacts/release-candidate/GhostEdit-v0.1.0-x64-setup.exe`
- Size: 55,486,851 bytes
- SHA256: `AB7FF9C2EEBE5368A90217A2657322058EFD3AF054502D61F34072C96E611E9B`
- Authenticode: NotSigned; ProductVersion: 0.1.0.0; description: GhostEdit installer.
- Adjacent checksum names and hashes the same EXE.

Also checked the real prerelease-label build `v0.1.0-review` exists (55,493,482
bytes) with numeric ProductVersion 0.1.0.0. Independent package contract run:
55 assertions passed. Both workflow YAML documents parse; git diff --check
passes. The actual candidate SHA and corrected ProductCode appear in the
verification-only manifests; independently ran `winget validate` successfully.
Those manifests use Test.GhostEdit and example.invalid, and were not submitted.

Reviewed payload preparation: self-contained publish, required license texts,
notice and corresponding vendored source, forbidden-file checks, and the Inno
recursive payload inclusion. This is compile-input evidence, not an extracted
post-install payload check: local 7-Zip could not open the setup as an archive.

Release chain remains validation -> offline regression -> installer build and
disposable-runner lifecycle -> tag-only release. Only release has contents:write;
manual runs do not publish. Optional WinGet update is stable-only, owner-enabled,
identifier/token-gated and downstream of successful release. Missing WinGet
configuration does not block creating the installer release. First package
onboarding remains a documented owner step.

Result: implementation/local build review approved. Existing 67 offline tests
were reported passing in this candidate and the packaging checks above were
independently repeated. Hosted Actions, actual install/reinstall/uninstall,
public release URL, registered package identity and WinGet submission are still
unverified. No remote is configured, no tag was pushed, and no release was made.
