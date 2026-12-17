# LP3 report

Branch `claude/exciting-edison-ez1nds`.

## Commits

- 7ae23f1c Updated the live budget, ledger and guard, review fixes 16-21
- 34998f0c Updated the measure tool, warm-up, bytes, traces and ids, fixes 26-31
- 0d359f70 Updated M9 and the same-bytes check, review fixes 23-25 and 27
- ff67f600 Added D93 and the performance tool to AGENTS.md and the release steps
- 97070903 Added Status measurements and the guide's What a run costs section
- 679346c4 Updated the performance tool, comments wrapped at 120 columns (a guard test failed on four lines)

## Part 1: review fixes (each check shown failing with its fix reverted, then restored)

- 16 missing ledger refused (`Ledger.Read` throws; `Ledger.Empty` for a first file). 17 unpriced entries priced from
  tokens (`Ledger.Read(path, prices)`, `Program` passes `caps.Prices`). 18 `BudgetAccount.Settle` keeps the slot and the
  request's outcome when the ledger write throws; the failure is kept in `RecordFailure` and refuses later requests
  (fail closed). The commands LP4 and LP5 build must report `RecordFailure` at their end. 19 cancelled slot wait check.
  20 `FileStream` with `Flush(true)`, unique temporary name. 21 `HostGuard(endpoint, allowLoopback)`, the live guard
  false.
- 23 per-level peak (`LoopbackProvider.ResetMostInFlight`, row field `ServerMostInFlight`). 24 per-level warm-up,
  raw and Typeshift take turns going first in 3 repetitions, the row is the median repetition, a spread over 10%
  marks it unstable and `Report.AnyUnstable` counts it. 25 `PeakGauge` samples the thread count on a timer of the
  injected clock. 26 `Limited` keeps `WarmupTime`. 27 same-bytes check compares every request of A and B for M1, M2,
  M3, M4 (0, 1, 4 rounds) and M5 (0, 3, 100 entries); it found no difference. 28 bytes and CPU read before
  `run.Stop()`. 29 `SpanClock` drops a trace whose root is not `perf.run`. 30 `measure M2` runs M1, an unknown id
  exits 2. 31 M10's note says its self time holds the wait. 32 docs: Status says `--quick` is a smoke of the tool.
- Checks not proven by a revert: the wiring of `Verdict` into the level's note (the function and the peak are
  checked on their own); the one-stage fix 28 and 29 were proven.
- `check`: 46 checks pass (was 22 plus the measure ones).

## Part 2

- D93 (In force) with anchor and index row, after D91 in "Repository". AGENTS.md: layout row, clock sentence, the
  fact-map row of `how-a-run-works.md` (the cost, `status.md#measurements` under "Also mentioned in"), the
  run-pipeline row, the release row. `releasing.md` step 5: `measure`, and `smoke --spend` "when a key is at hand".
  `add-runtime-feature` playbook: a "Run cost" line. `status.md#measurements`: the run below.
  `how-a-run-works.md#what-a-run-costs`: facts in words, no number.
- The recorded run (ruling 22): 2026-12-17, 0.1.0-alpha.8.76 with the tool at 0d359f70, 4 cores, Ubuntu 24.04.5 LTS,
  .NET 11.0.0, about 3 minutes, exit 1 with 7 of 17 rows `unstable` and no unstable concurrency row. B minus A: a run
  117 us [115, 119], a stored conversation 24 us more, a tool round trip 131 us, each further round 44 us, streaming
  within noise with the first update 131 us later. Concurrency at 256 within 2.2% of the ideal, at most 5% CPU.

## Findings and risks

- M5 shows the stored run growing with the history: B - A is 85 us empty, 530 us at 100 entries and 11.9 ms at 1,600
  (9.4 us per entry against about 1.7 for the raw call). Status records the numbers; no gap entry was written. The
  orchestrator may want one, and a look at what a run does per stored entry.
- `releasing.md` names `smoke --spend`, built in LP4; the line reads as present tense until then.
- The VM does not meet the 10% rule, as ruled (22).
