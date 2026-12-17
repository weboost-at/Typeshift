# Decisions: Typeshift against plain Microsoft.Extensions.AI (phase 7)

Answers and rulings on `plans/perf-compare/plan.md`, newest section last. Never write the endpoint's URL, its host
or the key into this file or any other file of the repository. The model ids and the owner's prices may stand here
(`plans/live-provider/decisions.md` 2 and "Endpoint").

## Owner calls of the plan (defaults taken 2026-12-17, planning; the owner may overturn any in `owner-calls.md`)

1. **Budget: 20 EUR for phase 7, at most 5 EUR per invocation**, enforced by the tool's EUR caps as compiled defaults:
   `RunEur` 5.00, `BudgetEur` 21.00 over the whole ledger (20 for phase 7, the about 0.02 EUR of earlier runs, the
   rest kept for the release-time smoke). A variable still only lowers a cap. Token caps become runaway guards (40
   million input and 4 million output per invocation, 200 million and 20 million in the ledger), 5,000 requests per
   invocation, 120 minutes of wall time. 5 EUR buys 75.8 million input or 12.6 million output tokens on
   `qwen/qwen4-35b-a3b` and 41.7 million or 10.4 million on `z-ai/glm-5.3-flash`, uncached; a planned invocation
   reserves about 8 million input and 0.67 million output tokens (0.79 EUR qwen, 1.28 EUR glm at worst).
2. **Prices are required for `--spend` and priced per model.** `TYPESHIFT_LIVE_PRICE_INPUT`, `_OUTPUT`, `_CACHED` for
   `TYPESHIFT_LIVE_MODEL` and the same with `_2` for `TYPESHIFT_LIVE_MODEL_2`, in EUR per million with a decimal
   point: qwen 0.066, 0.396, 0.012; glm 0.12, 0.48, 0.03. Each request is priced by the model it names; a request to an
   unpriced model never leaves. The orchestrator offers once to save the six variables on the environment.
3. **A is plain Microsoft.Extensions.AI as an app writes it.** The Typeshift-shaped raw pipeline (`Rig.RawAsync`,
   `AuthorNamed`, `RawPipeline`) is removed; the "same bytes" check becomes the printed list of what Typeshift adds.
4. **Handoff, the model policy, approvals and `ask_user` stay Typeshift-only rows**, labelled so: a hand-written
   equivalent would reimplement Typeshift rather than measure it.
5. **Compaction compares with M.E.AI's `SummarizingChatReducer`**, labelled "different algorithms, same job". If
   10.11.1 cannot summarize the seeded history in one call, M6 stays Typeshift-only with that reason.
6. **Live sizes:** both models, two invocations each, at the plan's §3 sizes, the longest history 1,600 entries (about
   72k input tokens) unless the model's context is smaller. A third invocation per model only when the first two
   disagree and the ledger allows.
7. **The comparison tables move to `docs/guide/performance.md`**, the canonical page; `status.md#measurements` keeps
   the smoke's verdicts, the ledger balance and a link. This rewrites a section, not a page.
8. **The page publishes EUR per 1,000 runs** at the dated prices, naming the model id, never the vendor or the URL.
9. **The page is "Performance" in the Concepts group**, after "How a run works", from the concept template.
10. **D93 is edited in place** in PC5's commit: A is plain Microsoft.Extensions.AI, the numbers live on the guide
    page, live caps are in EUR per model.
11. **Phase 7 lands after E5's release preparation and before the tag.** It touches no library code, public API,
    stamp or changelog; the orchestrator refreshes the release checklist's measurement line and `measure live`'s
    note (live-provider ruling 70) once PC6 has run.

## Orchestrator, 2026-12-17 (phase 6 session, after the plan)

12. **The owner said the tests "can use much more tokens" than expected.** The plan's expected 2.8 EUR stays the
    floor. PC6 adds invocations (up to four per model) while a row's confidence interval is wider than 10% of its
    median and the phase stays under 20 EUR; its report says how many ran and why.
13. **Rulings 1-11 are taken as the safe defaults** and listed in `owner-calls.md`; the owner reviews them with the
    release pull request.

## Orchestrator, PC1 hand-back (2026-12-17)

14. **`measure M1` alone exits 1 for instability only** (warm-up when M1 starts the process; stable after M0 in a full
    run). Default: warm-up unchanged (LP ruling 22); an exit for `unstable` rows is not a slice failure. Listed in
    `owner-calls.md`.
15. **C1's one allowed difference is `$.messages[n].name`**, the agent's name Typeshift sets on its answers; tool
    names, descriptions and schemas match byte for byte. Accepted; the page (PC5) lists it as what Typeshift adds.
16. **Live L2-L4 already use the plain pipeline** since `Rig.RawAsync` is gone; PC4 reworks them. Accepted.

## Review of PC1 (`cecf7cde..26840632`, reviewer sonnet, no high severity)

17. **C7 tokenizer holes (medium): accepted.** Handle `$"` interpolation holes, `"""` raw and `@""` verbatim strings,
    and recurse into subfolders of `Plain/` (no Roslyn reference in the tool, so no syntax tree). A test in `check`
    feeds each shape with a forbidden name and expects C7 to fail. Extension members outside the forbidden type names:
    rejected for now, C1's byte comparison catches what they would change on the wire.
18. **Outcome extraction inside the measured region (medium): accepted.** `Run` returns the raw response or the
    collected updates; the `RunOutcome` is built after wall, bytes and CPU are read. Time to first update from the
    Sampler's clock. Proven by `check` (the outcome path still yields parity) and an unchanged M1 call count.
19. **`Parity.Of` drops unequal counts and passes when no outcome was read (low): accepted.** A count mismatch is a
    diverging pair; a row with an A and no outcome fails `check`. The check covers every row with an A, PC2's
    included.
20. **C1's allowed `name` path on any role (low): accepted.** Allowed only where `role` at that index is `assistant`.
    Docs say "values match", not "bytes".
21. **C1 skips M4 at 8 rounds (low): accepted**, one more case in C1.

Fixes 17-21 go to PC3's builder as its first step (PC2 was already running).

## Orchestrator, PC2 hand-back (2026-12-17)

22. **C1 allows three differences, not ruling 15's one:** `$.messages[n].name` (agent name), M7's
    `$.messages[n].content` (M.E.AI sends a string tool result as quoted JSON text, Typeshift as text) and M12's
    `$.response_format.json_schema.schema.$schema` (M.E.AI writes it). Accepted: the plain side stays as an app
    writes it. PC5's page lists all three as what Typeshift sends differently. Listed in `owner-calls.md`.
23. **`Toolsets/ChainToolset.cs` not built** (only PC4's live 8-round M4 needs it): moved to PC4.
24. **`SummarizingChatReducer` is evaluation-only in 10.11.1** (MEAI001 suppressed with its reason) and marks the
    messages it summarizes, so each run clones the history: accepted; the page names the clone as harness cost.

## Review of PC2 (`26840632..b37ac981`, reviewer sonnet, no high severity)

25. **C1's `content` allowance applies to every message and throws on non-string content (medium): accepted.** Only
    for M7's `tool`-role messages; a `JsonException` is a difference, not a crash. A `check` case proves both.
26. **M11's sides do different work after the cancel (medium): accepted.** A keeps a message list that holds the
    cancelled turn and sends the next ask on it, as an app that keeps history would; the row's note says what it
    measures. Proven by equal model-call counts and a request-bytes ratio within the row's note.
27. **M6 compacts to different sizes (medium): accepted.** Choose `KeptMessages` and `Threshold` so plain's final
    request is about Typeshift's 2,000-token target, and print both final request sizes in the row's note.
28. **M12's gap is the reflection path (low): accepted**, a note on the row: plain builds its schema and parses by
    reflection per call, as `GetResponseAsync<T>` does.
29. **`$schema` allowance accepts any string (low): accepted**, pinned to the draft URL M.E.AI writes.
30. **Hand-copied `order_agent` literals; C10's M7 instruction differs from the scenario's (low): accepted in part.**
    The literals stay (C1 catches drift); C10 uses the scenario's instruction.
31. **The reducer runs on every model call (low): noted**, no change; a comment where it is wired says so.

Fixes 25-31 go to PC4's builder as its first step.

## Orchestrator, PC3 hand-back (2026-12-17)

32. **A missing cached price falls back to the input price** (errs high): accepted, listed in `owner-calls.md`.
33. **A median's CI uses exact binomial ranks** (the normal approximation was off by one rank at n = 60): accepted.
34. **`dry-run` exits 1 when a plan passes a EUR cap; smoke keeps 15 minutes of wall time, `measure live` 120**:
    accepted.
35. **`20809090`'s body has lines of 73 and 74 characters**: known, not rewritten (history is not amended).

## Review of PC3 (`b37ac981..1f9e31d0`, reviewer opus, no high severity)

Verified: `Caps.Eur` (`Configuration/Caps.cs:77`) accepts `0` (only `AllowDecimalPoint`, no lower bound).

36. **A price of 0, or one given per token, makes the EUR caps never bind (medium): accepted.** Input and output prices
    must be above 0 and at least 0.001 EUR per million (a plausibility floor; a per-token price fails it); the cached
    price above 0. `check` cases for 0, below the floor and a valid price.
37. **The smoke's fallback check to an unknown model is refused by `Reserve` (medium): accepted, safe default.** The
    unknown model is priced at the dearest priced model for reservation and settlement, and only for that check.
    Listed in `owner-calls.md`. A `check` case proves the smoke's fallback reserves and is not skipped.
38. **The dry run passes where `--spend` would refuse, and leaves out the smoke's retries (low): accepted.** The dry
    run calls `caps.Require(target.Models)` and adds `RetryRequests` to the smoke's worst case.
39. **Old ledger entries priced at today's dearest model (low): accepted.** An entry without EUR that names a model
    the price book does not hold is charged at a fixed ceiling of 1 EUR per million input and 4 per million output.
40. **Caps checked only at reservation; up to 4 in-flight reservations lost on a kill (low, pre-existing): rejected**
    as bounded by `Plan.WorstInput` and four requests; the page states the ledger is written at settle.
41. **Duplicate model ids with different prices (low): accepted**, `ReadPrices` throws.
42. **`@""""` read as a raw string by C7 (low): accepted**, a verbatim string's opening counts one quote; a `check`
    case.
43. **`UsageTap` loses usage of a stream disposed early (low): accepted**, `Seen` in a `finally`.

Fixes 36-39 and 41-43 go to PC5's builder as its first step, so PC5's reviewer sees them before PC6 spends.

## Orchestrator, PC4 hand-back (2026-12-17)

44. **Output cap per live request 512** (plan §7), raised from 384: accepted.
45. **M5's longest history stays 1,600 entries**; the context windows were not read offline. PC6 reads each model's
    context first and lowers `LiveSizes.HistoryEntries` if smaller (ruling 6).
46. **M12 live stops its rows on invalid JSON (`.Result`)**: accepted for now; PC6 reports it if it happens and the
    page says so.
47. **M6's plain side keeps 104 messages**, so both final requests are about 2.9k tokens (11,740 B and 11,785 B):
    accepted, closes ruling 27.

## Review of PC4 (`1f9e31d0..3c324fc8`, reviewer sonnet, two high)

Verified: `LiveSizes.ShapeRequests` is 12 (`Live/LiveSizes.cs:27`), its comment "up to three more calls".

48. **T1 is reserved at 12 requests but needs about 15 (high): accepted.** `ShapeRequests` counted per shape in its
    comment (9 first requests, +2 for the tools shape, +4 for the sub-agent shape) plus a margin for a model that
    calls a tool twice; a `check` case that counts T1's requests against the stand-in and compares with the plan.
49. **Nothing makes the plan bound what `measure live --spend` sends (high): accepted.** Before the first request,
    `measure live --spend` refuses unless `Plan.MeasureLive` fits the effective caps; and during the run, a row stops
    once its own requests pass its planned count by more than 50% (retries, extra tool rounds included). PC6 also sets
    `TYPESHIFT_LIVE_MAX_REQUESTS` and `TYPESHIFT_LIVE_RUN_CAP_EUR` at 1.5x the plan per model (lowering only). `check`
    cases for both refusals. The 5 EUR run cap and the 21 EUR ledger cap always held; this keeps runs near the plan.
50. **One live row's failure skips later rows and the loopback pass (medium): accepted.** A failure is recorded per
    row (M12's invalid JSON as a failed run) and the remaining rows go on; the loopback pass runs first.
51. **T1 discards its table on a later failure (medium): accepted**, each shape row printed as it completes.
52. **M6 and M5 sizes assume the happy path (low): covered by 49's per-row stop.**
53. **`UsageTap._byRun` entries outside a `perf.run` remain (low): accepted**, cleared at the end of each row.
54. **M11 plain keeps no partial assistant message (low): accepted**, the note says "the cancelled user turn".

Two high: 48-54 go to a fresh strongest builder alone, after PC5 and before PC6 (slice PC4-fix), reviewed beside PC6's
first offline steps. PC6 does not spend until the fix is reviewed.

## Orchestrator, PC5 hand-back (2026-12-17)

55. **`7004b6c2`'s subject is 76 characters**: known, not rewritten.
56. **`.claude/skills/add-runtime-feature/SKILL.md:46` still points the numbers at `status.md#measurements`**: PC4-fix
    points it at `docs/guide/performance.md` (a repository playbook, not the owner's instruction file).
57. **Ruling 46's note (M12 live stops on invalid JSON) is moot after ruling 50**: PC6 writes on the page what
    happened, if anything.

## Review of PC5 (`3c324fc8..fbb75336`, reviewer sonnet, no high severity)

Verified: (7,499 - 96.7) / 1,600 = 4.6 µs per entry of B - A; the page's "about 6" is the stored run's own slope.

58. **M5's slope on the page is B's, not B - A's (medium): accepted.** "About 4.6 µs per entry of B - A (6 of the
    stored run's own time)", and "Why the numbers drift" compares like with like or drops the comparison.
59. **Unstable rows stated as firm (medium): accepted.** Each bullet of an unstable row says so; M12 reads "no slower
    here", with the reflection note; M4's per-round as a range (25-34 µs).
60. **The lead's 130 µs holds for M1 only (low): accepted**, "a run without tools", one clause pointing at M5 and M6,
    and the tokens once PC6 has them.
61. **"Tool at commit `7004b6c2`" vs the run's header `52df114d` (low): accepted**, the page names the version the
    run printed.
62. **"An app that writes the tools by hand pays the same tokens" is unmeasured live (low): accepted**, cite M4's
    request bytes offline (2,577 vs 2,597, the 20 bytes the agent's name) here and in `how-a-run-works.md`, until PC6's
    live tokens replace it.
63. **M0's row reads as a plain run (low): accepted**, a line in "Rows that need a word": the POST is a floor.
64. **A cached price below 0.001 passes (low): accepted**, the same floor for cached.
65. **An old entry with an empty `Models` list gets today's dearest (low): accepted**, charged at the 1 and 4 EUR
    ceiling like an unpriced model.

58-63 (the page) go to PC6, which rewrites the page's live section; 64-65 go to PC6 as its first offline step,
before `check` and any spend.

## Orchestrator, PC4-fix hand-back (2026-12-17)

66. **`ShapeRequests` is 22** (9 first, 6 follow-ups, 7 margin incl. the stand-in's `ask_user` retry); dry-run 1,316
    requests, 0.7141 EUR qwen, 1.1366 EUR glm. Dry run and smoke share `Plan.Refusal` (requests and token caps too):
    accepted.
67. **M12's invalid JSON fails the whole row** (not one run): accepted; the page says so if it happens.
68. **PC6 sets `TYPESHIFT_LIVE_MAX_REQUESTS` to 1.5x the plan (1,974)** and `TYPESHIFT_LIVE_RUN_CAP_EUR` at 1.5x each
    model's worst case (1.08 qwen, 1.71 glm), lowering only.
69. **`check.sh full` ran on the tree before its commits**, not at `24ba495c`: PC6's own full check covers it.
70. **`docs/guide/performance.md:94` says "the cancelled turn" for M11**: PC6 writes "the cancelled user turn".

## Review of PC4-fix (`fbb75336..24ba495c`, reviewer opus, no high or medium)

Every live request path goes through `RowLimit` and the budget client; the refusal reads the caps after lowering.

71. **`Plan.Refusal` skips the lifetime token caps minus the ledger (low): accepted**, both comparisons beside the EUR
    ledger check, with `check` entries.
72. **`LiveRows.Exhausted` follows only `InnerException` (low): accepted**, also walks
    `AggregateException.InnerExceptions`.
73. **`smoke --spend` makes no preflight refusal (low): accepted**, it calls `Plan.Refusal` as `dry-run smoke` does.
74. **The refusal check misses the output-token cap and the ledger-left branch (low): accepted**, two theory entries.

71-74 go to PC6 as its first offline step with 64-65, before `check` and any spend.

## Orchestrator, PC6 hand-back (2026-12-17)

75. **Three invocations per model, not four**: accepted. The third was ruling 6's (second outside the first's
    interval in 3 qwen and 2 glm rows); more invocations do not narrow one invocation's interval.
76. **Smoke `cancellation` failed (the next run answered with no text)**: not rerun; read as the model's empty answers,
    which the live rows show too. Listed in `owner-calls.md`; the release smoke reruns it.
77. **glm's M12 failed every invocation** ("The response did not contain JSON to be deserialized"): the page says so;
    no library change in phase 7.
78. **Both models report 1,048,576 tokens of context**: M5's 1,600 entries stand (closes ruling 45).

## Review of PC6 (`24ba495c..4d0a9f68`, reviewer sonnet, no high)

Spend, ledger, prices and table numbers recomputed and hold. Verified: the saved glm output names no side for M12's
failure (`plans/tmp/pc6-live-g1.out`, "Failed: M12 ... InvalidOperationException").

79. **The page's "4 of 20 / 3 of 18" rows outside the interval match no count (medium): accepted**, "3 of 10 and 2 of
    9 provider rows" for the second invocation, as ruling 75.
80. **Live tables drop the `unstable` flags (medium): accepted**, a Flag column as in the loopback section.
81. **Divergence and the smoke's `cancellation` fail explained as the model's choice without evidence (medium):
    accepted.** The page says what the tool reports; the smoke's `cancellation` reruns once on model 1 (about
    0.002 EUR) and status.md records the rerun's verdict. Replaces ruling 76's "not rerun".
82. **glm M12: which side lacked JSON (low): accepted, raised.** The tool's "Failed:" line names the side (plain or
    Typeshift); M12 alone reruns once on model 2 (`measure live` restricted to M12, under 0.05 EUR, budget paths
    only). If Typeshift's `RunAsync<T>` fails where plain succeeds, it goes to `status.md` "Known gaps" and
    `owner-calls.md` as a library finding, no library change in phase 7.
83. **"Typeshift's input, EUR per 1,000 runs" undefined, priced at the uncached rate (low): accepted**, priced with the
    cache split the row reports, and defined on the page.
84. **The first-token claim cites no number (low): accepted**, the First column's figure or the claim cut.
85. **"Phase 7" in status.md (low): accepted**, "the live runs of 2026-12-17".

79-85 go to PC6-fix (strongest, it spends a little), before phase 8.

## Orchestrator, PC6-fix hand-back (2026-12-17), end of phase 7's builds

86. **The smoke's `cancellation` failed twice** (PC6 and its rerun): the run after a cancelled stream answered with
    empty text. The check uses `Require`, not `RequireAnswer`, so it cannot tell the model from the library. Not
    explained away: slice CX (row 24c, strongest) investigates before the tag. A library defect gets its fix, a
    regression test and a CHANGELOG Fixed line under beta.1; otherwise a Known gaps entry. Phase 7 spent 1.4602 EUR.
87. **PC6-fix is not reviewed on its own**: page wording and a tool flag, verified by its `check` and FULL GREEN;
    CX's reviewer reads `4d0a9f68..d7bdc679` with CX's range.
88. **glm M12: the plain side failed in the rerun, Typeshift's did not**; PC6's three failures stay unattributed (a row
    stops at its first failure). No Known gaps entry.

## Orchestrator, CX hand-back and review (2026-12-17, phase 7 resumed; owner: "Check cancellation first")

89. **CX's verdict is the model, not the library**: `bbf9fa6d..dac6e511` (5 commits), 2,692 tests x3 + da-DK, `check`
    102, FULL GREEN at `dac6e511`; `cancellation` alone on qwen passed (finish `stop`, 149 output tokens), 0.0002
    EUR, ledger 1.4770. Verified: no `src` change since PC6. After a cancel Typeshift sends the partial assistant text,
    plain M.E.AI does not; documented in `conversations.md`. No CHANGELOG line, no Known gaps entry. Owner call 24.
90. **Review finding 1 accepted (low):** the regression test also asserts the roles of the request's messages, in a
    statement of its own, so a partial text re-sent as a user message fails it. Rides first in R1.
    Done in R1 `95e06a63`.
91. **Review finding 2 rejected:** `RequireAnswer` turns an empty answer into inconclusive only with reasoning tokens
    or output at the cap, by design (ruling 56) and stated in `status.md`; it never reports pass on an empty answer.
92. **Review finding 3 accepted (low):** rewrap `docs/contributing/status.md:216-219` and drop the stray "and".
    Rides first in R1. Done in R1 `c19a6efb`.
93. **Review finding 4 done** by the orchestrator: `owner-calls.md`'s PC6 line now says the check reran alone.
94. **PC6-fix (`4d0a9f68..d7bdc679`) reviewed beside CX**, no finding of its own (ruling 87 closed).

