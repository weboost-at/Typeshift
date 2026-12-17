# LP5: the performance tool against the real provider

Branch claude/exciting-edison-ez1nds, 15 commits fa020f77..fbc31b5a (7d62315b in between is the orchestrator's).

## Commits
- fa020f77 Updated Ledger.cs, a failed move deletes its temporary file (ruling 44)
- ad4b06dc Updated the thread-peak check, a hand-fired timer proves the sampling (ruling 46)
- 44905c96 Updated releasing.md, measure links status.md for its reading rules (ruling 42)
- e72766f4 Updated how-a-run-works.md, What a run costs links in its own words (ruling 43)
- 439285bb Updated status.md, the Threads column keeps earlier levels' threads (ruling 45)
- 2d1aae92 Updated the smoke's verdicts, model variance reads as inconclusive (rulings 49-52, 54)
- 9b1b9daf Updated ledger.json, the first live smoke's spend
- e8b3a421 Updated the smoke's checks, a refused unknown model reads as blocked (triage of the smoke)
- c17b7385 Added measure live to the performance tool, L1 to L5 of the plan
- f3e58deb Updated ledger.json, the first live measurement's spend
- 3c68bd9b Updated measure live, the token rows run on a conversation
- 289737b1 Updated ledger.json, the second live measurement's spend
- 9b9109c7 Updated status.md, the smoke and measure live against a provider
- 5b1fb976 Updated how-a-run-works.md, the tokens each built-in tool adds
- fbc31b5a Updated releasing.md, measure live and the ledger commit

## Review fixes
- 44: Record deletes the temp file in a catch and rethrows. Check Given_A_Ledger_Move_That_Fails_No_Temporary_File_Stays
  (a directory at the ledger path); fails without the delete (proved, restored).
- 46: the burst check drives PeakGauge with ManualTimers (Checks/ManualTimers.cs) and fires by hand; fails with the
  timer's callback emptied (proved, restored). No real delay left in it.
- 42, 43, 45: docs as ruled. 43: link text in own words, the 127-column line rewrapped, "the steps above" replaced by
  the steps named.
- 49: the timeout is 20 ms; BudgetAccount counts Cancelled requests; Reconciles(sent, counted, cancelled) tolerates
  counted - cancelled <= sent <= counted; the worst-case charge is required only when the request had its slot.
  Check Given_A_Request_Cancelled_Before_The_Guard_The_Counts_Still_Reconcile (client cancels before sending).
- 50: cancellation requires ChargedAtWorstCase growth and all slots free when the next run starts (deterministic
  "without waiting").
- 51: Findings.RequireAnswer: empty text with output or reasoning tokens reported is inconclusive (probe, run, stream,
  raw-path; later timeout's retry and burst). Checks for inconclusive and for empty-with-nothing-spent = fail.
- 52: Findings.Expect (model-decided conditions -> inconclusive): tool-call's chat count, sub-agent's span count,
  approval/question with not exactly one decision; resume notes a skipped usage comparison.
- 53: no code. 54: spend exits 1 when no check passed or the wall time ran out; two checks.
- Mutations of 49, 51, 52, 54 together: 5 of 61 checks failed, restored.
- 48: `check` five times after a build: 61/61 each run, plus two more single runs; no failure to capture. smoke
  --offline 19 pass.

## Ruling 41
releasing.md, AGENTS.md's Layout row and D93 checked against Program.cs: `smoke --spend`, `smoke --offline`,
`dry-run smoke|measure live` and now `measure live --spend` exist. AGENTS.md and D93 needed no edit; releasing.md
gained the measure live and ledger sentence. Usage text documents `measure live --spend`.

## Deviation: measure live was not built
No slice had built `measure live` (Plan.MeasureLive was an estimate). Built here (Live/LiveMeasureCommand.cs,
Live/UsageTap.cs, Agents/LiveAgents.cs, Rig takes a live client): L1 first-request input tokens per variant against
the request by hand (6 runs), L5 seeded 16 entries with SmokeCompactingAgent and SmokeAgent (3 requests), L2/L3 10
pairs after 1 warm-up pair, L4 5 pairs, each beside the same pairs on the loopback. Output cap 384 per request.
Plan.MeasureLive is now 81 requests, 41,000 input (2.7's estimate) and 81 x 384 output; Plan.Estimated removed as
dead. Not covered by a self-check (it needs a live target); its first live run found its own flaw (L1 without a
conversation id is not offered ask_user), fixed in 3c68bd9b and rerun.

## Smoke (smoke --spend, 2026-12-17, 0.1.0-alpha.8.95, before the triage fix e8b3a421)
exit 1; 9 pass, 4 fail, 6 inconclusive; 54 requests, 17,967 input, 2,798 output, 2 at worst case; guard and budget
counts matched.

| Check | Verdict | Evidence / triage |
|---|---|---|
| probe | inconclusive | 16 output tokens, all reasoning, no text |
| run | inconclusive | 64 output tokens, all reasoning |
| stream | fail | 1 text update; tool misread (now Expect -> inconclusive) |
| structured-output | pass | populated Result |
| raw-path | inconclusive | 16 reasoning tokens, no text |
| tool-call | pass | call, result, two model calls, one execute_tool span |
| approval | pass | decision, store, events, tool ran once |
| question | inconclusive | ask_user 0 times after the blunt retry; 8 requests per attempt (over the plan) |
| resume | inconclusive | answer 2 did not repeat the number; two runs counted |
| compaction | pass | IsSummary, two chat spans, 266 input tokens under 400, Compacted log |
| sub-agent | pass | after the blunt retry; 5 requests (over plan 3) |
| handoff | pass | |
| connector | pass | |
| resolved-default-provider | pass | |
| fallback-unknown-model | fail | provider answers an unknown model 401 -> ModelFailure.Auth, no fallback: library correct; tool now Blocked |
| timeout-fallback | pass | |
| timeout | fail | TimeoutException, ErrorContent, worst-case charge all held; RetryAsync's answer was reasoning only: tool now inconclusive |
| cancellation | inconclusive | stream ended before any text to cancel on |
| burst | fail | four runs ran; answers were reasoning only: tool now inconclusive |

No `fail` is Typeshift's: no bug-fix slice proposed. Not repeated after the fix. The model reasons
(`qwen/qwen4-35b-a3b`), which the endpoint ruling asked to avoid; one-word checks at 16 or 64 output tokens cannot
answer. Proposal for the release-time smoke: a non-reasoning model, or check caps of about 256.

## measure live --spend (2026-12-17, 0.1.0-alpha.8.100, tool 3c68bd9b), exit 0, both runs
Run 2 (recorded): 80 requests, 15,279 input (0 cached), 7,006 output, 0 at worst case. Run 1: 80, 14,700, 7,304.

L1 (run 2): by hand 46; same agent 46 (+0); toolset of three 759 (+713); UseQuestions on a conversation 591 (+545);
sub-agent 512 (+466); structured output 46 (+0: the provider does not count the schema). Run 1 read UseQuestions as
+0 without a conversation id.
L5: compaction 614 + 504 input (summary output 384, at the cap), without 858.

| Row | A ms | B ms | B - A [95% CI] ms | Self A / B us | First A / B ms |
|---|---|---|---|---|---|
| L2 live | 982.7 | 899.5 | -232.1 [-428.4, 300.3] | 143.7 / 733.3 | |
| L2 loopback | 0.34 | 0.57 | 0.22 [0.06, 0.28] | 32.9 / 192.4 | |
| L3 live | 1,096.8 | 1,339.2 | 246.0 [-417.9, 1,476.7] | 99.2 / 677.4 | 776.9 / 1,016.9 |
| L3 loopback | 67.8 | 67.9 | -0.25 [-1.5, 1.9] | 100.5 / 420.5 | 0.77 / 1.03 |
| L4 live | 1,879.1 | 1,260.0 | -225.5 [-2,099.7, 1,052.3] | 252.6 / 1,077.4 | |
| L4 loopback | 0.75 | 0.94 | 0.19 [0.01, 0.25] | 73.3 / 285.1 | |

Run 1's B - A live: +19, -204, +68 ms. B - A live is the provider's noise (every interval holds 0); the self time is
the overhead: about 0.6 ms (run) and 0.8 ms (tool round trip) live, 0.16 and 0.21 ms on the loopback of the same
run, one warm-up pair only.

## Ledger and spend
3 entries: 214 requests, 47,946 input, 17,108 output tokens, 2 charged at worst case, EUR null (prices unknown).
Against 5 EUR: not computable; the token caps bound it (ruling 53). At the low public prices of such small models
the spend is a few cents. Every --spend run was followed by its own ledger commit.

## Checks
check.sh full at fbc31b5a: FULL GREEN; suite 2,652 passed three times and under da-DK (49-53 s each); docs check,
slopwatch, AOT and trimmed publishes, demos, tool check, smoke --offline, measure --quick all PASS. summary.txt
"fbc31b5a full, 0 uncommitted". Host check of the range 455364c4..HEAD: 0; no Bearer or sk- string; no tool output
held the host. No public API, diagnostic, setting, log event or exception change; no CHANGELOG line (tool and docs
only). No snapshots accepted.

## Owner calls
- Prices per million tokens still unknown; the cost column stays empty. Default: tokens only.
- The live model reasons; for the release smoke pick a non-reasoning model or raise the one-word checks' caps.

## Not checked, risks
- The fixed smoke classification (e8b3a421) was not rerun live; its "now" verdicts in status.md are derived.
- measure live has no offline self-check; dry-run plan only.
- question's 8 requests per attempt were not traced (no extra spend for it).
- status.md says "the provider counts the schema as no input tokens": seen once per run, two runs.
- No README proposal.
