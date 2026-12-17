# PC4-fix report

## Commits
- `13bfa66b` Fixed performance tool live rows, the accepted fixes of PC4's review (rulings 48-54)
- `24ba495c` Updated add-runtime-feature playbook, run cost compares with perf page (ruling 56)

## Tests and checks
- `check.sh full`: FULL GREEN on the working tree identical to `24ba495c` (suite 2691/0 three times and da-DK,
  pack, consumer, docs scenarios, AOT and trimmed publishes and runs, slopwatch, docs check, demos, tool build,
  check, smoke --offline, measure --quick). 0 uncommitted afterwards (ledger files under `plans/` untouched).
- Tool `check`: all 96 passed, five runs (one manual, one in check.sh, three after the commits), about 16 s each.
- `npm run docs:check` green after the playbook edit.

## What changed (tools/Typeshift.Tools.Performance)
- 48: `LiveSizes.ShapeRequests` is now 22 = `ShapeFirstRequests` 9 + `ShapeFollowUps` 6 (tools shape 2, sub-agent
  shape 4) + `ShapeMargin` 7 (a second tool call on each side of both tool shapes, 2 + 4, and `AskUserRetry` 1).
  Check `Given_The_Stand_In_T1_Makes_The_Requests_Its_Plan_Counts` runs T1 against a stand-in and expects
  exactly 16 requests = 9 + 6 + 1. Found while writing it: the stand-in calls `ask_user` with the order's
  arguments, the run sends them back as an error and the questions agent asks again; a real model that
  misformats `ask_user` does the same, so the retry is in the margin.
- 49: `Plan.Refusal(caps, models, ledgerEur)` is the single test of a plan against the caps (requests, input
  tokens, output tokens, run EUR, ledger left), used by `DryRunCommand` and by `LiveMeasureCommand.RunAsync`,
  which throws `ConfigurationException("The plan cannot run: ...")` (exit 2) before writing or sending anything.
  `RowLimit` (new, `Live/RowLimit.cs`) sits between `UsageTap` and `BudgetChatClient`: `Begin(planned)` per row,
  and the request past `planned + planned / 2` throws `RowLimitExceededException` before the budget sees it.
  A row's planned count is `Row.RequestsAt(effort)` = 2 x (warm-up + max pairs) x calls per run, the same formula
  `Row.Requests` uses for the plan, so the plan's source stays `LiveSizes`. Checks:
  `Given_Caps_Under_The_Plan_Measure_Live_Refuses_Before_Sending` (requests, input tokens, run EUR each one under
  the plan; command refuses with no output, dry-run exits 1) and
  `Given_A_Row_That_Passes_Its_Plan_By_Half_It_Fails_And_The_Next_Rows_Go_On` (stand-in with 4 tool rounds: T1,
  M4 1 round and M7 fail at their limit, the 3 M5 stand-in rows still fill).
- 50: `LiveRows.GuardedAsync` runs each row; a failure prints `Failed: <row>: <redacted reason>` at once and the
  next row goes on; a budget refusal (also wrapped, by inner exception) or the wall time stops the command as
  before. Exit is 1 when any row failed. The loopback pass runs first, then T1, then the live rows. M12's
  invalid JSON fails the M12 row (the whole row, not a single run inside the sampler).
- 51: T1 prints its header first and each shape's line once both sides ran.
- 53: `UsageTap.Clear()` (both the ordered queue and `_byRun`) at each row's end, in `GuardedAsync`'s finally.
- 54: M11 note says "the cancelled user turn".
- Existing check changed: the unreachable-provider check is now
  `Given_A_Provider_That_Cannot_Be_Reached_Each_Live_Row_Fails_And_It_Prints_Its_Spend` (11 failed rows, each
  redacted to `[endpoint]`, no address, 10 loopback lines, spend printed). The dry-run 5 EUR check uses 40M
  input + 1M output at model 2's prices (5.28 EUR), since its old 80M input plan now trips the 40M token cap
  first.

## Dry-run worst cases (prices 0.066/0.396/0.012 and _2 0.12/0.48/0.03)
- Plan: 1,316 requests (was 1,306), 6,776,400 input and 673,792 output tokens.
- Model 1: 0.7141 EUR. Model 2: 1.1366 EUR. Both within the 5 EUR run cap.
- With ruling 49's PC6 caps at 1.5x: `TYPESHIFT_LIVE_MAX_REQUESTS` 1,974, run cap 1.08 / 1.71 EUR.

## Deviations
- 49/50 together: the row limit's failure and a provider's failure share one path (`Failed:` line, next row goes
  on) instead of a separate stop.
- Dry-run now also fails on the request and token caps, not only on EUR (shared `Plan.Refusal`), smoke's dry-run
  included; smoke itself does not check them before its first request (outside this slice).

## Owner calls (default taken)
- Ask_user retry counted in T1's margin rather than its happy path.
- A failed row is reported on its own line, not as a row of the report's table.

## Not checked, risks
- `docs/guide/performance.md:94` still says "the cancelled turn" for M11; the brief limited this slice to the
  tool and the playbook.
- The per-row limit counts a request when it is asked, so a model policy retry or a summary call counts; a
  request the Typeshift run makes on a client other than the rig's (none today) would bypass it.
- The limit allows up to 1.5x a row's plan; the plan total times 1.5 is what PC6's request cap must be.
- `Budget/BudgetExhaustedException.cs` comment says the command exits 3; measure live exits 1 on it (pre-existing).
