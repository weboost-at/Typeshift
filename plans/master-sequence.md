# Master sequence: 1.0.0-beta.1

One row per slice, in build order, grouped into phases; one phase per orchestrator session. Update the status after
every hand-back: the commits, the test count, the model it ran on, the review's outcome. "Strongest" means
`model: "opus"`; the definitions' default is `sonnet`.

| # | Slice | Plan | Model | Status |
|---|---|---|---|---|
| **1** | **Phase 1: the loop's dry run, then the default provider** | | | |
| 1 | C1 two convention tests: no `#region`, the generator's namespaces follow its folders | conventions §2-4 | sonnet | landed `770c404` (1 commit), 2596 tests green x3 + da-DK, FULL GREEN; sonnet; reviewed (sonnet): 0 high/medium, 1 low accepted, rides in DP1a |
| 2 | DP1a the resolver API and per-run resolution: `IDefaultProviderResolver`, `DefaultProviderRequest`, `WithDefaultProviderResolver`, `RunDefaultProvider`, the handovers, the start-of-run check, D92, the changelog line; 4.2's first fourteen tests | default-provider §2, §3, §4.1-4.3, §4.4 (registration only), §5.3, §5.5 (Added only), §6.1; decisions 5 | strongest | landed `3407f91` (+ C1 fix `8a82f70`), 2619 tests green x3 + da-DK, FULL GREEN, PublicApi +6 lines; opus; reviewed (opus): 0 high/medium, 3 low accepted (decisions 7-9), ride in DP1b |
| 2b | DP1b the other twelve resolver tests and the run-time error rows | default-provider §4.2, §5.2 (slice-1 rows); decisions 5 | strongest | landed `f1da7ff..fa411b8` (4 commits, DP1a fixes 7-9 included), 2632 tests green x3 + da-DK, FULL GREEN, no bug found; opus; reviewed (sonnet): 0 high/medium, 1 low docs fix accepted (decisions 14), rides in DP2 |
| 3 | DP2 multi-agent, summary, telemetry and `TypeshiftRuntime.Create` coverage, plus the test of ruling 2 (a declared fallback applies on a document) | default-provider §4.4, §6.2; decisions 2 | sonnet | landed `abd1e4e..d3bdaea` (8 commits, DP1b fix 14 included), 2647 tests green x3 + da-DK, FULL GREEN, tests only, no bug found; sonnet; reviewed (sonnet): 0 high, 3 low accepted (decisions 18-20), ride in DP4 |
| 4 | DP4 the samples of the resolver and the pages around models.md | default-provider §5.1-5.2, §6.4; decisions 6; models-page decisions 5 | sonnet | landed `b775974..be1aa6a` (3 commits, DP2 fixes 18-20 included), 2648 tests green x3 + da-DK, FULL GREEN, docs and samples only; sonnet; reviewed (sonnet): 0 high, 2 medium + 5 low, 6 accepted (decisions 22-26, 28), 1 rejected (27), ride in MP1 |
| **2** | **Phase 2: the models page** | | | |
| 5 | MP0 tests that pin the client cache's edge cases the page will state | models-page §4.1, §6 slice 0 | strongest | landed `b82b044..3f44f80` (2 commits), 2651 tests green x3 + da-DK, FULL GREEN, tests only, no bug found; opus; reviewed (sonnet): 0 high/medium, 3 low accepted (models-page decisions 8-10), ride in MP2 |
| 6 | MP1 models.md in the technical register, the sample renames, the resolver's section, the fact-map row | models-page §2, §3, §5.1, §5.5, §6 slice 1; default-provider §5.1 (facts only); models-page decisions | strongest | landed `c94db63..c5f025a` (6 commits, DP4 fixes 22-26, 28 included), 2652 tests green x3 + da-DK, FULL GREEN, models.md 1006 lines; opus; reviewed (sonnet): 0 high, 1 medium + 5 low accepted (models-page decisions 11-16), ride in LP1 |
| 7 | MP2 the links and sentences on other pages, the glossary, the XML docs links, the `writing.md` anchor rule | models-page §5.2, §5.4, §6 slice 2; decisions 3, 7 | sonnet | landed `8b2cf59..3c9675f` (3 commits, MP0 fixes 8-10 included, MP1 finding 15 done), 2652 tests green x3 + da-DK, FULL GREEN; sonnet; reviewed (sonnet): 0 high/medium, 6 low accepted (models-page decisions 17-22), ride in LP2 |
| **3** | **Phase 3: the performance tool, offline** | | | |
| 8 | LP1 the tool: loopback provider, clients, guards, budget, ledger, `check`, `dry-run`, OpenAI shape only, its steps in `check.sh` | live-provider §2.2, §2.7-2.11, §3, §4, §6.1; decisions 1, 10 | strongest | landed `60c88a6..3ec31a1` (3 commits, MP1 fixes 11-14 included), 2652 tests green x3 + da-DK, FULL GREEN, tool `check` 20 self-checks; opus; reviewed (opus): 2 high, 4 medium, 3 low accepted (live-provider decisions 13-21); 13-15 fixed by LP1-fix `bd7a8d6..21e75aa` (3 commits, opus, FULL GREEN, tool `check` 31; reviewed (sonnet): 0 high/medium, 5 low, decisions 34-38, 34/36/37 ride in LP4), 16-21 ride in LP3 |
| 9 | LP2 the offline measurements, M0 to M11 | live-provider §2.1, §2.3, §2.6, §6.2 | sonnet | landed `6fbd001..6f55143` (6 commits, MP2 fixes 17-22 included), 2652 tests green x3 + da-DK, FULL GREEN, tool `check` 29; stability NOT met (decisions 22, owner call 15); subject of `6f55143` 74 chars (ruling 16); sonnet; reviewed (sonnet): 0 high, 6 medium + 6 low, 10 accepted, 1 no-code, 1 rejected (live-provider decisions 23-33), ride in LP3 |
| 10 | LP3 the offline numbers recorded, the tool documented, `## What a run costs`, D93 | live-provider §2.13, §5, §6.3; decisions 5, 12 | sonnet | landed `7ae23f1..679346c` (6 commits, LP1 fixes 16-21 and LP2 fixes 23-31 included), 2652 tests green x3 + da-DK, FULL GREEN, tool `check` 46, D93; recorded run 7/17 unstable (ruling 22); sonnet; reviewed (sonnet): 0 high, 1 medium + 5 low accepted (live-provider decisions 41-46), ride in the next builder |
| 11 | LP4 the smoke, offline first, the resolver check included, `smoke --offline` in `check.sh` | live-provider §2.5, §6.4; decisions 10 | sonnet | landed `0ae37a6..7286c15` (6 commits, LP1-fix fixes 34, 36, 37 and LP3 ruling 39 included), 2652 tests green x3 + da-DK, FULL GREEN, tool `check` 54, `smoke --offline` 19 pass; `smoke --spend` built, never run; sonnet; review: next session, beside LP5 |
| **4** | **Phase 4: against the real provider** (waits: the key and a passed probe) | | | |
| 12 | LP5 probe, `smoke --spend`, `measure live --spend`, the results recorded, the spend ledger committed after each run | live-provider §2.4, §2.12, §6.5; decisions 2, 6, 7, 9, 11 | strongest | landed `fa020f7..fbc31b5` (15 commits, rulings 42-46 and 49-54 included; `measure live` built, L1-L5), 2652 tests green x3 + da-DK, FULL GREEN, tool `check` 61 x8; smoke live 9 pass, 4 fail (tool misreads, none Typeshift's), 6 inconclusive (reasoning model ate 16/64-token caps); ledger 3 entries, 214 requests, 47,946 in / 17,108 out tokens, EUR unknown; opus; reviewed (sonnet): 0 high, 4 medium + 4 low accepted (decisions 59-66), 59-65 ride in LP5b, 66 in E1 (done `438ba1c`) |
| 12b | LP5b the smoke rerun with output caps a reasoning model can answer in, observed verdicts in status.md, an offline self-check for `measure live`, LP5 review fixes | live-provider §6.5; decisions 56-65 | strongest | landed `cd4ea72..951c71d` (9 commits, rulings 57, 59-61, 63-65), 2652 tests green x3 + da-DK, FULL GREEN, tool `check` 67; smoke live (alpha.8.113) 18 pass, 1 blocked (`fallback-unknown-model`, 401, ruling 58), 0 fail, observed; ledger 4 entries, 248 requests, 53,589 in / 21,381 out tokens, EUR unknown; opus; reviewed (sonnet): 0 high/medium, 5 low (live-provider decisions 67-71), 67/69/71 ride in E2 |
| **5** | **Phase 5: the small extras** | | | |
| 13 | E1 decision content outside Typeshift: `AddTypeshiftContentTypes()`, `DecisionRequestContent.CallId`, D94 | extras-and-release §1, §2.2 (library part), §5.2, §6.1; decisions 7 | strongest | landed `438ba1c..d41028d` (4 commits, LP5 ruling 66 included), 2668 tests green x3 + da-DK, FULL GREEN, PublicApi +4 lines, D94; opus; reviewed (opus): 0 high, 2 medium + 2 low, 3 accepted (extras decisions 10, 11, 13), 1 rejected (12), ride in E3 |
| 14 | E2 AG-UI's own approval interrupts in the docs sample | extras-and-release §2, §5.3 | sonnet | landed `d867b25..00a1c64` (2 commits, LP5b fixes 67, 69, 71 included), suite green x3 + da-DK, FULL GREEN, tool `check` 67, docs scenarios S1-S3, no public API; the plan interrupt has no scenario, so the page leaves it out; sonnet; reviewed (sonnet): 0 high/medium, 4 low, 3 accepted (extras decisions 15-17), 1 rejected (14), ride in E4 |
| 15 | E3 `WithConsoleTrace`: library, tests, docs, docs sample, D95 | extras-and-release §3, §5.4, §6.2; decisions 7 | strongest | landed `74c369c..cde5dbe` (4 commits, E1 fixes 10, 11, 13 included), 2684 tests green x3 + da-DK, FULL GREEN, PublicApi +1 line, D95, allocation budgets unchanged; catch widened to `Exception`; opus; reviewed (opus): 0 high, 1 medium + 7 low, 7 accepted (extras decisions 18-24), 1 rejected (25), built by E3-fix |
| 16 | E4 the console trace in the Native AOT sample and the demos | extras-and-release §3.7, §5.5 | sonnet | landed `b4320d5..488c144` (4 commits, E2 fixes 15-17 included), FULL GREEN, AOT and trimmed runs check the trace, `ConsoleSpans.cs` deleted, no public API; sonnet; reviewed (sonnet): 0 high/medium, 3 low + 1 note; 28 accepted, rides in E5; 26, 29 rejected; 27 no code |
| 16b | E3-fix: extras decisions 18-24 (the listener disposed inside the stop loop first) | extras decisions 18-24 | strongest | landed `17094dc..aeea0e2` (6 commits), 2691 tests green x3 + da-DK, FULL GREEN, no public API; ruling 18's test never failed on .NET 11 (fix kept as contract); `traceparent` sentence dropped; opus; review: next session, beside E5 |
| **6** | **Phase 6: the release** | | | |
| 17 | E5 prepare 1.0.0-beta.1: `releasing.md` steps 1 to 5, the beta wording, the consumer's float, the numbers for the release checklist; reviewed in the same session | extras-and-release §4, §5.6; decisions 1, 2, 4, 8, 9 | sonnet; strongest if the API diff has a `-` line | |
| — | E0 pack and package consumer in `check.sh full` | extras-and-release §5.1 | — | built in planning (decisions 5) |

## Defaults taken (read these first)

The owner's answers and the calls ruled in planning are in `request.md` and each topic's `decisions.md`; the open
ones with their defaults are in `owner-calls.md`. In short: the resolved provider is a default, not an override; an
agent's declared provider fallback applies on a document as in alpha.8; only models.md is rewritten, and the
resolver's section sits under "The default provider"; the model policy keeps `TYPESHIFT001`; the live tool builds the
OpenAI-compatible shape only and never stores the URL; the package validation baseline moves to each release.

## Rules of the sequence

- Phase 4 runs once the probe has passed, at the earliest after LP4. If the key has not come by then, phase 5 runs
  first and phase 4 follows when it comes. If the probe has not passed when phase 6 starts, LP5 is "not run: no key"
  for 1.0.0-beta.1, and E5's report and the release checklist say so; it never runs between E5 and the tag.
- Nothing lands after E5 but the review fixes of E5 itself, which the last session builds before `STATE` `done`.
- Decision numbers follow the order of landing: D92 (DP1a), D93 (LP3), D94 (E1), D95 (E3).
- Line numbers in the plans are at `d05279f`; slices before yours move them. Find a row or member by its text.
- The reviewer of a phase's last slice runs beside the next phase's first builder, in the next session: write its
  range under "Latest state" in `RESUME.md`.
- A review's accepted fixes ride at the front of the next builder's slice; a high-severity one goes alone to a fresh
  strongest builder first.
- A bug the live smoke finds in the library becomes a slice of its own before E5: a regression test offline first,
  then the fix, on the strongest model.
