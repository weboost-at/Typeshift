# Decisions: the three extras and the 1.0.0-beta.1 release

Answers and rulings, newest section last.

## Owner calls of the plan (ruled 2026-12-16, planning session)

1. **README beta wording (7.1):** E5 edits `docs/guide/what-is-typeshift.md` and `src/Typeshift/PACKAGE.md` and only
   proposes the README text of plan 4.4 item 9; the proposal goes into `plans/owner-calls.md`.
2. **The package validation baseline (7.2):** after each release the next session sets
   `PackageValidationBaselineVersion` to that release, `1.0.0-beta.1` first, so a later beta cannot take back an
   earlier beta's addition. E5 writes the rule into `docs/contributing/releasing.md`; the switch itself waits until
   nuget.org lists the package (release checklist, last item).
3. **Merging the build branch (7.3):** a pull request to `main`, merged without squashing, so CI's Windows and macOS
   legs and the pack run before the merge. The orchestrator opens it only when the owner says so.
4. **The changelog date (7.4):** E5 dates `## [1.0.0-beta.1]` with its own day; the owner fixes it on `main` when the
   tag comes later.
5. **E0 is built** in the planning session: `check.sh full` runs `dotnet pack` (package validation against the
   baseline) and the package consumer after the da-DK run.
6. **The order of the milestone** puts the owner's three items first: the extras (E1 to E4) run after the
   performance tool, before the release slice E5. Their files overlap the default-provider slices
   (`TypeshiftBuilder.cs`, `registration.md`, `CHANGELOG.md`), which land first.

## Review of the ledger (ruled 2026-12-16, planning session)

7. **Decision numbers:** LP3 lands first and takes D93, so the plan's D93 (6.1, its mentions in 1.6 and D81's
   amended sentence) is **D94** and its D94 (6.2) is **D95**. Code comments cite the numbers they land with.
8. **E5 is reviewed in its own session**: the orchestrator runs E5's reviewer right after the hand-back, rules, and
   has the accepted fixes built before it writes `STATE` `done`.
9. **E5 does not commit `plans/release-checklist.md`**: it reports the numbers, and the orchestrator writes them into
   the checklist. E5 spends nothing on the live provider.
