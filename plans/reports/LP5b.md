# LP5b: the live smoke rerun, observed verdicts

## Commits (branch claude/exciting-edison-ez1nds)
- cd4ea722 Updated measure live, an offline self-check against a loopback (ruling 57)
- 620f27a4 Updated measure live, a provider failure stops it with a redacted reason (ruling 59)
- 1c344ddc Updated the smoke, an empty answer is inconclusive only when reasoned (ruling 60)
- 0d2a6c4b Updated the performance tool, cancels excuse only unsent requests (ruling 63)
- 8066449e Updated measure live, an L4 row names runs that called no tool (ruling 64)
- b29cbc7f Updated releasing.md, lifting a mark needs each check to pass (rulings 61, 65)
- 30c7cd08 Updated the smoke, one-word checks get 256 output tokens (ruling 56)
- d42c443f Updated ledger.json, the spend of the LP5b smoke (ruling 11, alone)
- 951c71d0 Updated status.md, the smoke table holds the observed verdicts

All rulings of "Review of LP5" landed before the spend, so the smoke ran once, with 60 in force.

## Self-checks added (`check`: 62 -> 67, all pass)
- `Given_A_Loopback_For_The_Provider_Measure_Live_Fills_Every_Row` (57, 64): `measure live` with a second
  loopback as the provider (`LiveMeasureCommand.RunOfflineAsync`): exit 0, six L1 rows with input tokens, two L5
  rows with usage, two rows each of L2-L4, no "no tool call". Proven to fail: L1 usage nulled -> "an L1 row has no
  input tokens"; L4 condition inverted -> "an L4 run answered without calling the tool". Both restored.
- `Given_A_Provider_That_Cannot_Be_Reached_Measure_Live_Stops_And_Prints_Its_Spend` (59): stand-in stopped before
  the first request; exit 1, `Stopped:` with `[endpoint]`, `Spent:` printed, no `127.0.0.1`. Proven to fail without
  the new catch (the ClientResultException escaped naming 127.0.0.1:port).
- 60: `..._Without_Reasoning_Under_The_Cap_The_Check_Fails` (output 5, reasoning 0, no text -> fail),
  `..._That_Reached_The_Cap_The_Check_Is_Inconclusive`, `Given_One_Update_Without_Reasoning_Under_The_Cap_The_Stream_Check_Fails`;
  the former "spent output tokens" check renamed `..._That_Reasoned_...`.
- 63: `Given_A_Request_Cancelled_After_The_Guard_It_Does_Not_Excuse_A_Bypass`. The guard marks the call's request
  through an AsyncLocal box (`HostGuard.Watch`); `Cancelled` counts only requests the guard never let through;
  `Reconciles` is now `sent == counted - cancelled` (was a range).

## Smoke --spend (2026-12-17, 0.1.0-alpha.8.113, exit 0)
dry-run first: 35 requests, 12,000 input and 8,672 output tokens worst case, up to 14 retry requests; caps 512
output per request, 300 requests, 150,000/40,000 per run, 800,000/200,000 in the ledger: within ruling 7 (prices
unknown, token caps bound the spend, ruling 53).
Result: 18 pass, 1 blocked; 34 requests, 5,643 input and 4,273 output tokens, 3 charged at worst case; guard and
budget counts reconciled (exact rule of 63); no overrun of the plan.

| Check | Verdict |
|---|---|
| probe, run, stream (16 updates, first after 554 ms), structured-output, raw-path, tool-call, approval, question, resume, compaction, sub-agent, handoff, connector, resolved-default-provider, timeout-fallback, timeout, cancellation, burst | pass |
| fallback-unknown-model | blocked (401 for an unknown model, read as Auth; ruling 58) |

No `fail`: no bug-fix slice proposed.

## Ledger totals (after this run)
4 entries: 248 requests, 53,589 input, 0 cached, 21,381 output tokens, 5 charged at worst case, EUR null (prices
unknown). This run: 34 requests, 5,643 / 4,273. Against 5 EUR: not computable; token caps bound it.

## Docs
status.md "Against a real provider": the smoke table replaced with the observed verdicts, the smoke's version
0.1.0-alpha.8.113, the ledger totals; LP5's run kept as one sentence. releasing.md: exit 0 is not every check
passing; lifting a mark needs each check of the feature to read pass (61, owner call 18). how-a-run-works.md: the
ask_user conversation-id rule no longer repeated (65); the second link to the same section was refused by the docs
lint, so the sentence points at the section linked earlier in the bullet. No CHANGELOG line: tool and docs only.

## Deviations, owner calls
- Ruling 61 and 65 share one docs commit.
- 64: chose "mark the row" (a note `no tool call in N of M runs`) rather than failing the command.
- 56: the 256 cap is `SmokeCheck.OneWordOutput`; structured-output and compaction keep 160.
- `measure live` was not rerun live (not asked); its L4 marking applies from the next live run.

## Not checked, risks
- `HostGuard.Watch` relies on the AsyncLocal flowing from the budget client into the SDK's HTTP call, also inside the
  streaming iterator; the offline smoke (cancellation, timeout) and the live run reconciled exactly, but a client
  that sends from a fresh execution context would count a cancelled request as unsent.
- The exact reconcile flags a counted request that failed before the guard for a reason other than cancellation.

## Checks
`.claude/scripts/check.sh full`: FULL GREEN at 951c71d0, `artifacts/check/summary.txt` reads "951c71d0 full, 0
uncommitted". Suite 2,652 tests (1,477 runtime + 1,175 generator), 0 failed, three runs (56 s, 51 s, 56 s) and da-DK
(59 s); build -warnaserror, slopwatch, docs:check, demos built and run, console AOT and trimmed publishes, tool
check / smoke --offline / measure --quick all pass. No snapshot accepted, no public API change. Every commit's
staged diff held the endpoint's host 0 times. `dotnet build-server shutdown` run.
