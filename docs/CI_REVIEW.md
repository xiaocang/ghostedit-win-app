# CI review

Reviewer: z-master, task #14. Implementation: z-coding, task #15.
Request: d9953850 in #ghostedit-app:4e8e57df.

## Initial C1/C2 review (2026-10-25)

Reviewed Windows regression/release YAML, shared version/identity module,
Publish-GhostEditArtifacts.ps1, Assert-TestResults.ps1 and packaging assertions.
Independently ran the 20 packaging contract assertions successfully. Inspected
the actual development-identity MSIX at `.artifacts/ci-local`: 515 entries, no
PDBs, but no license/NOTICE entries and no corresponding source entries.

Changes requested in 8099ee45 and follow-up:

1. Include third-party notices, license texts and corresponding vendored source
   in MSIX as well as portable, then inspect the actual package.
2. Check absolute containment of computed recursive cleanup targets under the
   explicit output directory, reject source/root targets and reparse-point
   escapes before deletion; use LiteralPath.
3. TRX validation must reject zero executed tests and aborted/error outcomes,
   rather than treating total>0 and failed=0 as execution proof. Add synthetic
   negative cases.
4. Version parser accepts a final newline because its regex ends with `$`.
   Independently reproduced with `v1.2.3\n`; require strict whole-string anchors
   and whitespace/newline negative cases before C3 acceptance.

No hosted Actions run, tag push, GitHub Release, Store submission, MSIX install
or certificate trust change was performed. The repository has no remote.
Packaging success alone is not proof of installed app behavior or Store approval.

## C1/C2 re-review

The four requested fixes are present. Independently ran 29 packaging/validation
assertions and validated the real TRX: 67 executed, 67 passed, Completed. Reviewed
strict repository/.artifacts containment, reparse-point rejection, cleanup
LiteralPath use, strict whole-string version parsing, and strengthened TRX checks.

Inspected the actual regenerated development-identity artifacts:

| Artifact | Bytes | SHA256 |
|---|---:|---|
| `GhostEdit-win-x64-v0.1.0-ci-portable.zip` | 80280731 | `6C587E8C72D7BCE6B5F952128D844C13F219C1FDB79115C3DA90E1666C38491B` |
| `GhostEdit-win-x64-v0.1.0-ci.msix` | 79142382 | `A67DF25F5B856C1B7F49DF184E28BD0B42627157C9077AB7955E13EA94E029CF` |
| `GhostEdit-win-x64-v0.1.0-ci.msixupload` | 78556893 | `4228D799584732CB5BCD90327EE43F77C4BF2168D6A079E37C6DAB87C0CA2CBF` |

MSIX: 628 entries, now includes notices, both license texts and 110 corresponding
vendored source files; no PDB/test/configuration/credential file names. Portable:
630 entries, includes the same notices/licenses/source, no PDBs or forbidden
file names. MSIXUpload contains exactly MSIX plus appxsym; independently hashed
the nested MSIX stream and verified it equals the standalone MSIX. The nested
symbol archive contains GhostEdit.App.pdb (45016 bytes). The build script checks
that nested PDB bytes match the PDB from the same publish.

C1/C2 result: approved locally, communicated in bee1c802. C3 dependency chain,
manual-versus-tag guard and final-job-only write permission look consistent with
the plan; final documentation/verification handoff is still pending. No hosted
execution or installed-package runtime result is implied.

## Final C3 and artifact review

Final candidate frozen after the 23:36 UTC rebuild; earlier hashes above are
historical and are superseded by these independently checked final bytes:

| Artifact | Bytes | SHA256 |
|---|---:|---|
| Portable ZIP | 80280731 | `6B01F8494271A4C5DC7DC2DC0FAE0D2A124F3ABFE720F172CFDC1DABDCE12993` |
| Unsigned MSIX | 79142382 | `4F079450217DE3B5F31E468220A85B6E30F9E44E1F96134022C9E60DE6E0AE20` |
| Development MSIXUpload | 78556893 | `A5CEADB831220F9AD6F95182CE8691513BA227C836816067795E3BCF051ED640` |

Rechecked final archive license/NOTICE presence and exclusion checks, matching
nested/standalone MSIX bytes, checksum manifest contents and nested symbol entry
`x64/GhostEdit.App.pdb` (45016 bytes). Separately validated both YAML documents
with a YAML parser, all PowerShell scripts with the PowerShell syntax parser,
and missing official Store identity rejection before constructing output.

Reviewed the final release dependency chain: prepare -> reusable regression ->
package -> release. Packaging requires Store identity for tag pushes; a failure
prevents release creation. Manual runs select Development identity and skip the
release job. Tag input flows through an environment variable into strict
validation; prerelease classification and four-part package version derive from
the same result. Only the final release job has contents:write. That job checks
exact portable/checksum asset count and verifies SHA256 before publishing.
Store upload/symbols are separate Actions artifacts, not GitHub Release assets.

Result: C1/C2/C3 implementation and local checks approved. Documentation records
required Store variables, WebView2 prerequisite and current AppData behavior.
No remote exists, so actual hosted execution/tag release remains unverified;
the generated development upload is not a Partner Center-ready package. MSIX
installation/startup behavior and Store certification remain unverified.
