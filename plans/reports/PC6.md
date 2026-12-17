# PC6 report: live spend and the performance page

## Commits (branch claude/exciting-edison-ez1nds)

| sha | subject |
|---|---|
| 16ff6cde | Fixed performance tool caps, the accepted fixes of PC5 and PC4-fix |
| 2065fb83 | Updated performance tool ledger, the smoke on qwen of PC6 |
| 705cbf8c | Updated performance tool ledger, the first measure live on qwen of PC6 |
| fcb6b3e0 | Updated performance tool ledger, the first measure live on glm of PC6 |
| dca33ae2 | Updated performance tool ledger, the second measure live on qwen of PC6 |
| beb36a14 | Updated performance tool ledger, the second measure live on glm of PC6 |
| 88a696ef | Updated performance tool ledger, the third measure live on qwen of PC6 |
| 6cdb22e3 | Updated performance tool ledger, the third measure live on glm of PC6 |
| 4d0a9f68 | Updated performance page, live rows of both models with EUR and tokens |

## Step 1 (rulings 64-65, 71-74)

- 64: `TYPESHIFT_LIVE_PRICE_CACHED*` takes the same 0.001 floor (`Caps.Floor`; `Above` removed). Check: 0.0005 refused.
- 65: `PriceBook.Dearest` charges an entry with an empty `Models` list at the 1/4 EUR ceiling. New check
  `Given_An_Entry_Without_Eur_Naming_No_Model_It_Is_Charged_At_The_Ceiling`.
- 71: `Plan.Refusal` takes `LedgerTotals` and checks the lifetime input and output caps minus the ledger. Callers:
  dry-run, measure live, smoke.
- 72: `LiveRows.Exhausted` walks `AggregateException.InnerExceptions` (switch expression). No check of its own
  (private; ruling asked none).
- 73: `smoke --spend` refuses with `SmokeCatalog.WorstCase.Refusal` before anything is sent. New check
  `Given_Caps_Under_The_Plan_Smoke_Spend_Refuses_Before_Sending`.
- 74: the refusal theory gained the output-token cap, both lifetime caps and the ledger-left EUR branch, each set so it
  refuses only because of the ledger's entry (7 entries now).
- Tool `check`: 98 of 98, five runs green.

## Step 2: invocations (prices and caps per ruling 68, via plans/tmp/pc6-live.sh)

Context windows (`GET /models`, only the lengths printed): both models report `max_model_len` 1,048,576, so
`LiveSizes.HistoryEntries` stays 1,600 (ruling 45).

| # | Invocation | Requests | Input (cached) | Output | EUR | Exit |
|---|---|---|---|---|---|---|
| 1 | smoke --spend (qwen, both priced) | 34 | 5,664 (0) | 3,707 | 0.0019 | 1: 17 pass, 1 fail, 1 blocked |
| 2 | measure live, qwen #1 | 1,282 | 6,032,961 (5,272,448) | 147,371 | 0.1718 | 0 |
| 3 | measure live --model 2, glm #1 | 1,228 | 4,848,679 (3,921,152) | 170,947 | 0.3110 | 1: M12 failed |
| 4 | measure live, qwen #2 | 1,298 | 6,040,105 (5,270,272) | 145,548 | 0.1717 | 0 |
| 5 | measure live --model 2, glm #2 | 1,225 | 4,850,249 (3,921,152) | 171,251 | 0.3113 | 1: M12 failed |
| 6 | measure live, qwen #3 | 1,273 | 6,026,957 (5,255,040) | 141,908 | 0.1702 | 0 |
| 7 | measure live --model 2, glm #3 | 1,229 | 4,849,259 (3,851,520) | 173,101 | 0.3184 | 1: M12 failed |

- Dry runs before spending: 0.7141 EUR qwen, 1.1366 EUR glm worst case, under the 1.08 / 1.71 caps and the ledger.
- **Phase 7 total: 1.4563 EUR** (limit 20); largest invocation 0.3184 EUR (limit 5). Ledger as the tool reads it:
  11 entries, 7,817 requests, 1.4730 EUR of 21.00 (the four pre-price entries charged at the dearer model).
- Why seven: the smoke once; two per model (ruling 6); a third per model because the second disagreed with the first
  (B - A outside the first's CI in 3 of 10 qwen rows and 2 of 9 glm rows; ruling 6, and ruling 12's CI rule holds for
  every live row). No fourth: one invocation's CI does not narrow with more invocations (the live B - A medians sit
  near 0, so no row can meet "CI under 10% of the median"), the third runs agreed better (1 row outside each), and the
  tool-call budget of the slice. Ruling 12 allowed up to four; owner may ask for more (each 0.17 qwen / 0.32 glm).
- Smoke `cancellation` fail: the run after the cancelled stream answered with empty text; its other findings held.
  The same models give empty answers in live rows (parity "first by an empty answer"), the 0.1.0-alpha.8.113 smoke
  passed it. Read as the model's; not rerun. `fallback-unknown-model` blocked by the provider's 401 as before.
- glm M12 failed the whole row in all three invocations ("The response did not contain JSON to be deserialized"),
  ruling 67; the page says so.
- Host grep (plans tools docs src samples .claude, saved outputs under plans/tmp included) empty before every commit.

## Step 3: docs

- `docs/guide/performance.md`: lead (ruling 60: "a run without tools", M5/M6 link, tokens); loopback version as
  printed `0.1.0-alpha.8.172+52df114d` (61); M0 floor bullet (63); M2, M4, M5, M11, M12 bullets say unstable (59); M4
  per round 25-34 µs and the 2,577/2,597 request bytes (62); M5 slope 4.6 µs of B - A, 6 of Typeshift's own (58);
  "the cancelled user turn" (70); drift section no longer compares slopes of different kinds (58). Live section
  rewritten: version, date, prices, both models' T1 table, one table per model (first invocation) with tokens, cached,
  output, EUR per 1,000 runs, Typeshift's input EUR, self time, B - A with CI, parity; bullets incl. agreement of the
  later invocations. Old warning callout and old L2-L4 tables removed.
- `docs/guide/how-a-run-works.md`: the tools claim cites the measured requests by link, no number (ruling 62, one
  fact one page).
- `docs/contributing/status.md`: smoke verdicts and the ledger balance.
- Tables generated from the saved outputs by `plans/tmp/pc6-table.py` (ms from µs, rounded), so they match the
  outputs; the outputs are `plans/tmp/pc6-live-{q,g}{1,2,3}.out` (ignored).
- No CHANGELOG line (tool and docs only).

## Checks

`.claude/scripts/check.sh full` FULL GREEN at 4d0a9f68: build -warnaserror, suite 2,691/0 three times and
under da-DK, pack against the baseline, consumer, docs scenarios, AOT and trimmed publishes and runs, slopwatch,
docs check, demos built and run, performance tool build, check, smoke --offline, measure --quick. Snapshots: none.

## Owner calls, defaults taken

- Stopped at three invocations per model (above).
- Smoke not rerun after the cancellation fail (0.002 EUR would confirm a flake).

## Not checked, risks

- No `check` entry for ruling 72 (`Exhausted` is private).
- The page shows the first invocation; the later two are summarized in one bullet, not tabled.
- The README and PACKAGE.md hold no live numbers; nothing proposed.
- Finished slice: `plans/progress/PC6.md` removed.
