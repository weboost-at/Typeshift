# Owner calls

## To start the build

Merge the planning branch into main, then start a cloud session on this repository (model Opus) with:

> You orchestrate Typeshift's 1.0.0-beta.1 build. Read `plans/RESUME.md`, follow its "First session only", then run
> phase 1 of `plans/master-sequence.md`, keep the ledger and end your session as RESUME.md says.

Its first message asks you for the endpoint (call 1 below). Answer it, save the key in the form it opens, and you can
leave.

## What only the owner can do or decide

Every call has a safe default the build took, so nothing waits on it unless it says "waits". The owner reviews this
list at the end, in one pass.

## Needed during the build

1. **The live endpoint** (waits: the live slices). Base URL, model ids and prices, asked in the first session's
   first message; then the key through the secure credential form. Ruling 2 of `live-provider/decisions.md`. Without
   it, LP5 is reported as "not run: no key" and the release goes ahead without live numbers.
2. **Saving the endpoint as environment variables** (offered once, one approval card). Declined: each later session
   asks for the URL again.

## Defaults taken; overturn any

| # | Call | Default taken | Alternative | Where |
|---|---|---|---|---|
| 3 | The resolved provider: a default or an override? | A default: an agent's `WithProvider(key)` and stored settings win; only runs that name no provider ask the resolver | An implicit call-site provider that serves the whole run and wins over the agent's code | `default-provider/decisions.md` 1 |
| 4 | An agent's declared fallback to another provider while the run is on a document | Applies, as in alpha.8; a call site that must stay on its document hands a policy | Skip such fallbacks on documents (a Breaking line on the experimental policy) | `default-provider/decisions.md` 2 |
| 5 | "In general, a more technical oriented docs page" | `docs/guide/models.md` only; the rules of its rewrite offered for `writing.md` | Every guide page in the technical register | `models-page/decisions.md` 1 |
| 6 | The model policy on a page of its own | No, it stays on models.md | A new page for the policy | `models-page/decisions.md` 2 |
| 7 | The old anchor `#providers-your-customers-bring` | Kept as an explicit anchor for alpha.8's XML docs | Dropped; old tooltips land on the page top | `models-page/decisions.md` 3 |
| 8 | `TYPESHIFT001` on the model policy | Stays for 1.0.0-beta.1; lift after a smoke against two kinds of provider | Lift in beta.1 once the smoke passes (`live-provider/plan.md` 6.6) | `live-provider/decisions.md` 3 |
| 9 | Live spending caps | 4 EUR over the ledger, 1 EUR per run, the fifth euro for the release-time smoke | Spend more on live pairs | `live-provider/decisions.md` 7 |
| 10 | Published numbers name | The API shape and the model id, never the URL or the vendor | Name the vendor too | `live-provider/decisions.md` 6 |
| 11 | Convention tests from `csharp-code-structure` | Two: no `#region`, the generator's namespaces follow its folders | More rules with shrink-only exemption lists | `conventions/plan.md` 2 |
| 12 | The package validation baseline after beta.1 | Moves to each release, `1.0.0-beta.1` first, once nuget.org lists it | Stays 0.1.0-alpha.8 until 1.0, so a beta may take back a beta's addition | `extras-and-release/decisions.md` 2 |
| 13 | Merging the build branch | A pull request, merged without squashing; the orchestrator opens it only on your word | A direct merge or fast-forward; CI then runs on main only | `extras-and-release/decisions.md` 3 |
| 14 | The changelog date | E5's own day; you fix it on main if the tag comes later | `[Unreleased]` left for you to rename | `extras-and-release/decisions.md` 4 |
| 15 | The offline numbers on this shared cloud VM drift more than 10% between runs (LP2: 7, 4, 2 `unstable` rows) | LP3 records them with their `unstable` flags and B minus A within a run, says they come from a shared 4-core VM, and leaves the 10% rule as the plan's | Rerun `measure` three times on a quiet machine before quoting absolute numbers, or widen the tolerance | `live-provider/decisions.md` 22 |
| 16 | **Settled 2026-12-17: prices given (`live-provider/decisions.md` Endpoint).** The live runs' EUR caps apply only when prices are known; none were given | `--spend` runs without prices; the per-run token caps (150k in, 40k out) bound each run, far under 1 EUR at the models' public prices | Give the prices, or have `--spend` refuse to run without them | `live-provider/decisions.md` 53 |
| 17 | The smoke's model is a reasoning model; one-word checks ran out of output tokens | LP5b gives those checks 256 output tokens and reruns once | Pick a non-reasoning model for `TYPESHIFT_LIVE_MODEL` | `live-provider/decisions.md` 56 |
| 18 | What "a passing smoke" means before an `[Experimental]` mark is lifted | Each check of that feature passes in the smoke's table; the exit code alone is not enough | Exit non-zero unless every check passes | `live-provider/decisions.md` 61 |
| 19 | A ruling-18 test that cannot fail on .NET 11 | Kept as a contract test, its comment saying so (only if E5's revert check shows green) | Drop the test | `extras-and-release/decisions.md` 30 |
| 20 | `measure`'s M10 crashed once on its 50 ms policy timeout under VM load (E5) | Left; a rerun finished | Widen M10's timeout in the tool | `plans/reports/E5.md` |
| 21 | **Settled 2026-12-17: owner gave the go; A1 applied it.** AGENTS.md rows on the beta promise (plan 4.2 item 6) | Not edited: agents never edit the instruction files; proposed text in `plans/reports/E5.md` "Not done" | Apply the proposal | `extras-and-release/plan.md` 4.2 |
| 22 | Phase 7's defaults: 20 EUR for the phase, 5 per run; plain M.E.AI as A; Typeshift-only rows labelled; a new guide page "Performance" holds the comparison | As in `perf-compare/decisions.md` 1-13 | Overturn any ruling there | `perf-compare/decisions.md` |
| 23 | Merge and tag (phase 8) | Merged by the owner 2026-12-17 (`73167dfc`); the tag is next. The orchestrator opens the PR and gets CI green, then asks you once before merging and pushing the tag; you approve the `publish` environment | Merge and tag yourself | `master-sequence.md` 25-26 |
| 24 | Should a cancelled stream's partial answer go to the model on the next run? (CX) | Kept: the updates that arrived are stored and sent, the error left out, as `conversations.md` documents | Drop the partial text, as plain M.E.AI does | `perf-compare/decisions.md` 89 |

## At the end of the build

- Read `release-checklist.md` and ship: merge the branch into main, tag `v1.0.0-beta.1`, approve the release.
- Proposals for your own text, never edited by the build: `README.md` (the beta note of `release-checklist.md`, a
  models and providers row, "See it run"), the rules of the models page's rewrite for `writing.md` (call 5), the
  pages beyond models.md (`models-page/plan.md` 5.3).
- Delete `plans/` from main after the release, or keep it as the build's record.

- **PC1 (perf-compare ruling 14):** `measure M1` run alone flags its rows unstable on a shared VM (warm-up). Default:
  warm-up unchanged; full `measure` runs M0 first and M1 is stable there.
- **PC2 (perf-compare ruling 22):** the performance page lists three request differences between plain M.E.AI and
  Typeshift (agent name, a string tool result's quoting, the schema's `$schema`). Default: list them as they are.
- **PC3 (perf-compare ruling 32):** without `TYPESHIFT_LIVE_PRICE_CACHED`, cached input is priced as full input.
- **PC3 review (perf-compare ruling 37):** the smoke's fallback check to an unknown model is reserved and charged at
  the dearest priced model.
- **PC6 (perf-compare rulings 75-77):** phase 7 spent 1.4563 EUR. The smoke's `cancellation` check failed once
  (an empty answer after a cancel; CX reran it alone and it passed, perf-compare 89), and glm never returned JSON for M12.
- **Phase 7 done (perf-compare 86-88):** 1.4602 EUR spent of 20. The smoke's `cancellation` check failed twice (an
  empty answer after a cancelled stream); slice CX investigates before the tag.
- **CX (perf-compare 89-94; owner 2026-12-17: "Check cancellation first"):** the model, not the library; the check
  passed alone, 0.0002 EUR. Phase 7 total 1.4604 EUR; ledger 1.4770 of 21.
