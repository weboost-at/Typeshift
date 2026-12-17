# CX: the smoke's `cancellation` empty answer

## Verdict: the model's, not the library's

- Same library (src unchanged since 0.1.0-alpha.8.192, last src commit bc9ac062), the check run alone on qwen at
  0.1.0-alpha.8.196 passed: the run after the cancelled stream answered, finish `stop`, 149 output tokens for "Reply
  with one word." (likely hidden reasoning; the reasoning count was not printed in that run, it is now).
- Offline, the request after a cancelled stream is well formed: `user` (question), `assistant` (the updates that
  arrived, partial text), `user` (new input). No orphaned tool call, no empty assistant message, the `ErrorContent`
  ending entry is left out. Seen with ScriptedChatClient (scratch probe, then pinned as a test) and with the loopback
  over HTTP through the real OpenAI client (`smoke --offline`: stored `user [TextContent] 33 chars, assistant
  [TextContent] 3 chars, assistant [ErrorContent]`; next run answered).
- Plain M.E.AI (`PlainPipeline.ConverseStreamingAsync`) keeps the cancelled user turn and drops the partial answer, so
  it sends `user, user`. Typeshift sends the partial answer too, as `docs/guide/conversations.md` documents ("stores the
  updates that had arrived"). That is the one difference; a model reading a one-character partial answer may answer
  empty, which is the model's choice. No Known gaps entry: no Typeshift defect a user meets.

## Commits

- 0f7c78fe Updated performance smoke, cancellation reads empty answers apart (RequireAnswer; fact names finish reason,
  output tokens and the stored shape; `smoke --spend --check <name>`, `dry-run smoke --check <name>`; self-check
  `Given_A_Check_Name_The_Smoke_Plans_That_Check_Alone`; performance.md command table)
- 15ca0f3c Updated performance tool ledger, smoke cancellation alone on qwen
- 078a4ad3 Added ConversationRunTests case, a cancelled stream's next request
  (`Given_A_Cancelled_Stream_The_Next_Run_Sends_The_Updates_That_Arrived_Without_Its_Error`)
- 4bab5972 Updated status.md, the smoke's cancellation verdict is the model's (also reasoning tokens in the fact)
- dac6e511 Fixed SmokeCommand.cs, the spend header within 120 columns (the first full check failed on
  SourceConventionTests' 120 columns; the header now names the check)

## Spend

One live run, `smoke --spend --check cancellation` on qwen: 2 requests, 184 input / 405 output tokens, 1 charged at
worst case, 0.0002 EUR (0.000172524). Ledger: 14 invocations, 7,869 requests, 1.4770 EUR as the tool reads it; the
live runs of 2026-12-17 1.4603 EUR. Prices passed as command variables only; no host, URL or key printed or saved.

## Checks

- Tool `check` 102/102, `smoke --offline` 19 pass, `npm run docs:check` green, ConversationRunTests 87/87, conventions
  green. `check.sh full` FULL GREEN at dac6e511, 0 uncommitted: build -warnaserror, suite 2,692/0 three times
  (87-96 s) and under da-DK, pack against the baseline, consumer, docs scenarios, AOT and trimmed publishes and runs,
  slopwatch, docs check, demos built and run, tool build, check, smoke --offline, measure --quick. Snapshots: none.
  No public API or generated code change.

## Deviations, owner calls

- Added `--check <name>` to the tool so the live rerun could be cancellation alone, as the brief asked; the ledger
  entry's command reads `smoke cancellation`.
- No CHANGELOG line: no library change (tool and tests only).
- Owner call, default taken: Typeshift sends a cancelled stream's partial answer to the model on the next run, where
  a hand-written app usually drops it. Kept (documented, D46/D80 storing); an option to leave partial answers out
  would be a feature, not a fix.

## Not checked, risks

- The two failing runs' finish reasons and token counts are not recorded, so their cause stays inferred from one pass
  on the same library and the offline request shape. A later rerun now prints them.
- The live run header printed "smoke --spend:" without the check name; fixed after the run (now "smoke cancellation --spend:").
