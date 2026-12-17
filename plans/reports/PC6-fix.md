# PC6-fix report: rulings 79-85 of the PC6 review

## Commits (branch claude/exciting-edison-ez1nds)

| sha | subject |
|---|---|
| 02658a4d | Fixed performance tool, live failures name their side and M12 runs alone |
| dad2917f | Updated performance tool ledger, the smoke rerun on qwen of PC6-fix |
| ea410542 | Updated performance tool ledger, M12 alone on glm of PC6-fix |
| d7bdc679 | Updated performance page, live flags, priced input and the M12 side |

## Step 1: tool (rulings 82, 83, M12 alone)

- 82: `Sampler.MeasureAsync` wraps a failure of a variant's run (prepare included, cancellation excluded) in
  `Measuring/SideFailedException` with the variant's name. `LiveMeasureCommand.Failed` prints
  `Failed: <row>: the <side> side: <redacted inner>`; the budget's `Exhausted` walks inner exceptions, so a budget stop
  still stops the command. Check `Given_A_Pair_Whose_One_Side_Fails_The_Failed_Line_Names_The_Side`.
- M12 alone: `measure live --spend [--model 2] --row <id>` and `dry-run measure live [--model 2] --row <id>`.
  `Plan.MeasureLiveRow(id)` sums that id's `LiveSizes` rows (none for an id measure live does not run, refused with
  exit 2), the command refuses through `Plan.Refusal` on that plan, `LiveRows` skips other ids (loopback and provider)
  and T1 is skipped; `RowLimit` and the budget client unchanged. The ledger entry's command reads `measure live M12`.
  Check `Given_A_Row_Id_Measure_Live_Runs_Its_Rows_Alone_Within_Their_Plan`.
- 83: `Report.Added` prices each side's input with its median cached split, B minus A, per 1,000 runs. Check
  `Given_Cached_Tokens_On_Each_Side_Typeshift_s_Input_Is_Priced_With_Each_Side_s_Split` (0.0222, where the uncached
  rate gave 0.0330).
- Tool `check`: 101 of 101, five runs green (`plans/tmp/pc6fix-check{1..5}.log`).

## Step 2: spend (prices of ruling 68, run cap 0.10 EUR, `plans/tmp/pc6fix-live.sh`)

| Invocation | Dry run worst case | Requests | Input (cached) | Output | EUR | Exit |
|---|---|---|---|---|---|---|
| smoke --spend (qwen, both priced) | 0.0042 / 0.0056 | 35 | 5,653 (0) | 4,138 | 0.0021 | 1: 16 pass, 1 fail, 1 inconclusive, 1 blocked |
| measure live --spend --model 2 --row M12 (glm) | 0.0315 | 15 | 525 (0) | 3,593 | 0.0018 | 1: M12 failed |

- Spend of this slice: 0.0039 EUR. Ledger as the tool reads it: 13 entries, 7,867 requests, 1.4768 EUR of 21.00.
  The live runs of 2026-12-17 in all: 1.4601 EUR.
- Outputs: `plans/tmp/pc6fix-smoke.out`, `plans/tmp/pc6fix-m12.out`, dry runs `plans/tmp/pc6fix-dry-{smoke,m12}.out`.
- Host grep empty before every commit.

### Verdict 1, smoke `cancellation` (ruling 81): fail again

The run after the cancelled stream answered with empty text, as in PC6; its other findings held (cancelled, charged
its worst case, slot given back, no retry). The check uses `findings.Require(next.Text.Length > 0, ...)`, where the
other answer checks use `RequireAnswer`, which reads an empty answer as inconclusive when the model reasoned or hit the
output cap. So the tool cannot say whether the model or the library left the text empty. 2 of 2 spends on 0.1.0-alpha.8
.181 and .192 failed; .113 passed. Recorded in status.md as "fail in both" with that explanation. Also new:
`structured-output` was inconclusive in the rerun (the answer did not fill the result after the blunter retry); it
passed in PC6.

### Verdict 2, glm M12 (ruling 82): the plain side failed

`Failed: M12 structured output, z-ai/glm-5.3-flash: the plain side: InvalidOperationException: The response did not
contain JSON to be deserialized.` 15 requests: seven warm-up pairs in which both sides answered, then plain's eighth
run failed. Microsoft.Extensions.AI's `GetResponseAsync<T>` failed, not Typeshift's `RunAsync<T>`, so no Known gaps
entry and no `owner-calls.md` entry. The earlier three failures named no side.

## Step 3: docs

- `docs/guide/performance.md`: tables regenerated from `pc6-live-{q,g}1.out` by `plans/tmp/pc6fix-table.py`, with a
  Flag column (80: 8 of 10 qwen rows and 8 of 9 glm rows `unstable`) and "Typeshift's input" recomputed with the
  cache split (83: qwen M6 -0.0139 instead of -0.1314; glm M6 -0.0060 and M7 0.0004 unchanged; all other rows
  0.0000). Both columns defined in a list above the tables. Parity bullet says what the tool reports, the first
  difference and not the side (81); "output tokens and EUR move with the model's choices" replaced by what the
  tables show. M12 bullet names the plain side of the rerun (82). First update: 758 / 811 ms of 980 / 1,024 ms (qwen)
  and 2,892 / 2,560 of 3,335 / 3,000 ms (glm) instead of the reasoning claim (84). "3 of 10 provider rows ... and 2 of
  9" for the second invocation, one row each for the third (79). Commands table: `--row <id>`.
- `docs/contributing/status.md`: versions, rerun line, verdict table split (structured-output, cancellation), ledger
  paragraph with "The live runs of 2026-12-17" (85) and the new totals.
- `npm run docs:check` green. No CHANGELOG line.

## Checks

`.claude/scripts/check.sh full` FULL GREEN at d7bdc679: build -warnaserror, suite 2,691/0 three times (51-52 s) and
under da-DK, pack against the baseline, consumer, docs scenarios, AOT and trimmed publishes and runs, slopwatch,
docs check, demos built and run, performance tool build, check, smoke --offline, measure --quick. Snapshots: none.

## Owner calls, defaults taken

- The cancellation check's empty-answer rule: left as is (no tool change asked); a later slice could make it use
  `RequireAnswer` like the other answer checks, then rerun the smoke (0.002 EUR) to get a verdict that separates the
  model from the library.
- structured-output inconclusive in the rerun: recorded, not rerun.

## Not checked, risks

- Which side failed in PC6's three glm M12 failures is unknown; the rerun shows plain failing first, but the row stops
  at its first failure, so a later Typeshift failure would not show.
- The Failed line's side is checked offline only; live it was seen once (plain).
- `SideFailedException` also wraps failures in the offline `measure`, which has no catch: an offline crash now reads
  "the X side failed" with the original as inner exception.
