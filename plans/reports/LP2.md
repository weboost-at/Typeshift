# LP2 report: MP2 review fixes (rulings 17 to 22) and the offline measurements (F3.2)

Branch `claude/exciting-edison-ez1nds`.

## Commits

| SHA | Subject |
|---|---|
| 6fbd0017 | Updated ChatClientResolutionTests, the cancel test proves the join |
| 1fdc70d1 | Updated provider pages, wording of the review rulings 19 to 22 |
| f367a443 | Added measure to Typeshift.Tools.Performance, scenarios M0 to M11 |
| f1ae5ffc | Updated check.sh, the full check runs measure --quick |
| a71ef3c6 | Updated MeasureChecks.cs, two long lines wrapped at 120 columns |
| 6f551430 | Updated Rig.cs and PolicyScenarios.cs, the experimental pragma is restored |

## Part 1: rulings 17 to 22

- 17: the waiting run now hands in a `ProbedProvider` (test support, `Hosting/Support/Connectors.cs`) whose `Probe`
  completes a task when the document is hashed, which is when `ProviderClients.Take` looks the document up in its
  dictionary under the lock. The test awaits `probe.Hashed`, asserts the connector's count is still 1
  (`Connections.Should().ContainSingle()`), then cancels. Proofs, `git diff src` empty afterwards: with the retry
  catch's filter made false (`connects && !connects`) the test failed (20 s gate timeout); with the waiting run started
  after the cancel the test failed at the `ContainSingle` (the new run had already connected a second time).
- 18: `Connections.Enter(connected)` adds and takes the index under one lock (the `_entered` lock).
- 19 to 22: `what-is-typeshift.md` before-you-ship line, `chat-endpoint.md` clause (links the rules of
  `models.md#how-a-run-finds-its-client-and-model`), `builders.md` `WithProvider` default cell (the default provider,
  linked, the repeat dropped from "Sets"), `glossary.md` "Provider document" (connector clause dropped).
  `npm run docs:check` green.

## Part 2: `measure`

`dotnet run --project tools/Typeshift.Tools.Performance -c Release -- measure [--quick | <id>]`.

New files: `Measuring/` (`Statistics`, `SpanClock`, `Sampler`, `Variant` with `Effort`, `Report`, `Rows`,
`MeasureCommand`), `Toolsets/OrderToolset`, `Agents/` (plain, tool, caller and order, triage and billing, compacting),
`Scenarios/` (`Rig`, `ScenarioContext`, `ScenarioList`, `Seeds`, and one file per scenario or pair),
`Checks/MeasureChecks.cs` (a partial of `SelfCheck`, 9 new checks, 29 in all), `Clients/LiveConnector.cs`.
`check.sh full` runs `measure --quick` after the tool's `check`.

### Decisions in the build (deviations are marked)

- A and B: A's options come from `host.ResolveOptionsAsync()`; its tools are the declarations Typeshift made, wrapped in
  a `DelegatingAIFunction` that invokes the static method and returns its result as JSON, as `AIFunctionFactory` does.
  Both sides record spans (`UseOpenTelemetry` for A, Typeshift's own instrumentation for B). The check
  `Given_A_And_B_The_Request_Bodies_Are_The_Same` compares the request bodies byte for byte, for the first request and
  for the one that carries a tool round. It found two differences, both Typeshift's behavior, which A now mirrors so the
  bytes are equal: the answering agent's name on each assistant message (`AuthorName`, a `"name"` field), done by a
  small client in A's pipeline, and the JSON-quoted tool result. The loopback's numbered tool call ids are normalized.
- Self time uses the `perf.run` activity's duration as the wall time of the run, so that it sits in the same clock as
  the spans (plan 2.1 says the tool's `GetTimestamp`); the table's wall columns use `GetTimestamp`.
- Statistics as 2.6: nearest rank in whole numbers, the order-statistic interval, thirds within 10%. Added to the plan:
  a row lasts at least 3 s (or 1,000 pairs) and a warm-up at least 5 s besides the 100 runs, since the thirds of a
  0.3 s row were decided by passing slow-downs of this machine. Scenarios that seed conversations (M5, M6) and M3
  (68 ms a run) take 100 pairs and a warm-up in runs alone.
- M2 pairs the Typeshift run without a conversation (A) with one with a conversation (B), so its difference is what
  storing costs. M6 pairs compaction by clearing alone with compaction by a summary call; the two histories differ, which
  the row's note says, and the check `Given_Each_Scenario_Its_Runs_Make_The_Model_Calls_It_Names` proves they make
  1 and 2 model calls (and a sub-agent run 3, a handoff run 2).
- M9: closed-loop workers (c workers, each its runs one after the other), `Delay` 200 ms; reports throughput against
  c / 200 ms, p50 and p95, CPU utilisation of the 4 cores, peak thread count, lock contention, work items, bytes and
  collections per run, self time p50, and a note when CPU is at or above 80%, when the server saw fewer in flight than
  the level, or when throughput is below 80% of ideal with the CPU not the limit.
- The experimental model policy is used in `Rig` (the failure classifier) and M10 behind a pragma with its restore.
- `Statistics` comment, rows, the JSON (`artifacts/performance/measure-<effort>.json`, source generated), numbers all
  invariant; the tool still reads no clock outside `Program.cs`'s `TimeProvider` (`grep` shows only that line).

## Results

- `check`: 29 of 29 pass (twice in a row after the fixes). `measure --quick`: 15 s inside `check.sh full`.
- `check.sh full`: FULL GREEN at 6f551430, 0 uncommitted; the suite 3 times and under da-DK, 2652 each, none failed.
- A full `measure` takes 2 to 3.5 minutes (118 s on the three recorded runs), well under 10.
- **Not met on this machine: stability.** Three full runs one after another (build servers shut down, nothing else
  running) all exited 1: 7, 4 and 2 rows `unstable` (thirds of one variant differing by more than 10%), and the medians
  of the three runs differ by more than 10% on most rows, with a steady downward drift run over run (M1 A 175, 162, 121
  us; M4 four rounds A 1011, 766, 717 us; M5 0 entries 123, 143, 104). Rows that agree within 10% across the runs: M2
  to M3, M4 one round, M5 400 entries, M10 404, M11. The machine is a shared 4-core VM, and the same scenario alone
  (M1 twice, back to back) gave 511 and 527 us, so the tool is repeatable where the machine is quiet, but a run's level
  moved by a factor of two between invocations. A row names its thirds when unstable, so a rerun shows what drifted.
  Reaching the done criterion needs a quieter machine or an owner call on the tolerance (below).
- Typical values of the last run (for orientation, not the recorded numbers): B minus A for a run without tools about
  150 us, a stored conversation adds 34 us over that, a tool round about 130 us per run and about 50 us per further
  round, a stored history 6 to 11 us per entry, streaming time to first update within the noise.

## Owner calls

- The stability rule (10% between thirds and between runs) cannot hold on this VM. Default taken: kept as the plan
  words it; `measure` exits 1 on an unstable row and `--quick` never does. Alternative: a floor of 10 us on a median's
  tolerance, or a run on a quiet machine for F3.3's recorded numbers.
- Window of warm-up and row length (5 s, 3 s) go beyond 2.6; default taken: keep.

## Not checked, slips, risks

- No request to a real provider, no TYPESHIFT_LIVE_* value read; `measure` takes none.
- Slips: the commit message of 6fbd0017 has body lines of 74 and 73 characters (lint failed, and my command went on
  to commit); 6f551430's subject has 74 characters (lint warning). Not amended, per the rules.
- The three recorded runs include M9 at levels 1 to 256; no row was flagged CPU-bound at 256 on the last run I read, but
  I did not read every level of every run; the notes column says so when it is.
- `README.md` proposal: none.
