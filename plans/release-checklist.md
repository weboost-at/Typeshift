# Release checklist: 1.0.0-beta.1

What the owner does to ship what the build branch holds. The build keeps it current slice by slice; E5, the last
slice, fills in its numbers. The owner pushes the tag; no agent does.

**At a glance**

1. E5 landed and reviewed: changelog section `[1.0.0-beta.1]` with its lead, wording, API diff clean, pack and
   consumer green, measurements compared, FULL GREEN.
2. Merge the branch into `main` (pull request recommended); CI green on `main`, including the pack and the consumer.
3. Run the `demos` workflow on `main`; green.
4. Date in `CHANGELOG.md` is the tag's day (fix it on `main` if not).
5. `git tag -a v1.0.0-beta.1 -m "Typeshift 1.0.0-beta.1"` on `main`, `git push origin v1.0.0-beta.1`.
6. Approve the `release` environment.
7. Check nuget.org (1.0.0-beta.1, prerelease), the GitHub release (prerelease, the section as notes, packages
   attached) and the docs site (version beside the logo).
8. README: apply or decline the proposed text.
9. Next session's first commit: `PackageValidationBaselineVersion` to `1.0.0-beta.1` (owner call 12 of `owner-calls.md`).

**In detail**

1. **Before merging.** Read E5's report: the changelog lead and lines, `PublicApi` diff (no `-` lines but experimental
   members, each with its Changed line), the generated contract unchanged, stamp 25, package validation passed for
   both the branch pack and the simulated `1.0.0-beta.1` pack, the consumer ran, `measure` and `fuzz` results.
   Nothing may land after E5's commit.
2. **Merge.** Open a pull request from the build branch to `main` (or ask the orchestrator to open one); wait for
   `ci` (Linux, Windows, macOS; the second run of the suite on `main` after the merge) and `docs`; merge without
   squashing.
3. **Demos.** Actions > `demos` > Run workflow on `main`; a red demo is fixed before the tag, or the release notes say
   so.
4. **Changelog date.** If the tag's day differs from the heading's date, change the date in one commit on `main` and
   wait for CI. The docs site shows `1.0.0-beta.1` from the merge on; that is by design (`releasing.md` step 1).
5. **Tag.** `git checkout main && git pull`, then `git tag -a v1.0.0-beta.1 -m "Typeshift 1.0.0-beta.1"` and
   `git push origin v1.0.0-beta.1`. Never `v1.0.0-beta1` or `v1.0`: MinVer and the workflow read only
   `vMAJOR.MINOR.PATCH[-prerelease]`, and the dot keeps betas in numeric order.
6. **Release workflow.** `tag` checks the tag is on `main` and the changelog has `## [1.0.0-beta.1]`; `build` runs CI
   on the tag and packs `1.0.0-beta.1` (package validation against 0.1.0-alpha.8 again); `publish` waits for your
   approval of `release`, pushes the package and symbols by trusted publishing (`NUGET_USER`, unchanged since the
   alphas) and creates the GitHub release marked prerelease. A failed GitHub release step is rerun alone; the push
   skips what nuget.org has.
7. **Check.** nuget.org lists 1.0.0-beta.1 as the newest prerelease; `dotnet add package Typeshift --prerelease` in an
   empty project takes it; the GitHub release holds the section's text and the packages; the docs site's version
   reads 1.0.0-beta.1.
8. **Nothing to do** for MinVer, trusted publishing, the analyzer release files (prerelease) or the stamp.
9. **README** (`README.md:26-28`), proposed text, yours to apply or decline:

   ```markdown
   > [!NOTE]
   > Typeshift is in beta: from 1.0.0-beta.1 on, each release only adds to the API, and members marked experimental
   > may still change. [Status](docs/contributing/status.md) lists what is open.
   ```

**The live smoke, optional**

When a key is at hand and its ledger leaves at least 1 EUR, run the smoke against the tagged build before or after
the tag (`live-provider/plan.md` 2.5, `smoke --spend`); it is required only before an `[Experimental]` mark is lifted
(`live-provider/decisions.md` 8). E5 spends nothing.

`measure live`'s table in `docs/contributing/status.md` is from 0.1.0-alpha.8.100 and was not rerun after
`live-provider/decisions.md` 59 and 64 (stop message, L4 marking; no numbers changed). Rerun it with the smoke when
a fresh table is wanted. The smoke itself was observed on alpha.8.113: 18 pass, 1 blocked, 0 fail.

**E5's numbers (2026-12-17, shared 4-core VM, not chased: owner call 15)**

- API: no `-` line in `PublicApi.verified.txt` since `v0.1.0-alpha.8`, 11 added; only new interface
  `IDefaultProviderResolver`; `GeneratedContract` unchanged, `StampVersion` 25; no analyzer release row added.
  Changelog section has only `### Added`.
- Packs: branch pack and a simulated `1.0.0-beta.1` pack (`MinVerVersionOverride`) both pass package validation
  against 0.1.0-alpha.8; the consumer ran against the branch pack.
- Generator `measure`: bytes match `status.md` (per pair at 100: 256,868 B); ten-tool shape 724,713 B per pair, 1.4%
  under the page's "about 735 KB". `fuzz 4`: 0 of 8497 cuts threw.
- Performance `measure` (offline): run 1 crashed in M10 on a 50 ms model-policy timeout over the loopback (exit 134);
  run 2 finished with unstable rows. Medians (us, B - A): M1 116.7, M2 36.3, M4 101.6 for 1 round, 276.7 for 4.
  Bytes equal `status.md`. `status.md` unchanged. The M10 crash is a tool flake under load; owner call 20.
- Demos built and ran offline; AOT and trimmed runs check the trace (ruling 28: the traced answer equals the first).

- **Before the tag:** slice CX settles the smoke's `cancellation` empty answer (perf-compare ruling 86): a fix with
  its CHANGELOG line, or a Known gaps entry.
