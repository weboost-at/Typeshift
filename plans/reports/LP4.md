# LP4: the smoke, offline first

Branch claude/exciting-edison-ez1nds. Commits: 0ae37a6f (part 1), 16c56d71 (clients plumbing), 7a500833 (the smoke),
148111ce (extension blocks), a1ceb0df (no empty catch), 7286c154 (pragma restores).

## Part 1 (rulings 34, 36, 37, 39)
- Redact and Describe take a required target; offline callers pass null.
- New self-check Given_An_Idn_Host_On_Another_Port_Every_Spelling_Is_Hidden (IDN host, port 8443): fails with the IdnHost
  spellings removed (proved, restored).
- Redirect check redirects to 127.0.0.1 on another path, comment fixed: fails with AllowAutoRedirect = true (proved, restored).
- status.md Known gaps: "A stored run grows with its history", linking the M5 row.

## Part 2
- tools/Typeshift.Tools.Performance/Smoke/: SmokeCheck, SmokeRunner, SmokeCommand (offline, spend, Finish), SmokeEnvironment,
  Evidence (spans, events, log lines in memory), SmokeCatalog (plan from the declarations), five check files.
- 19 checks of 2.5; smoke --offline: 19 pass. Agents without a model (the client's own), RefundToolset.
- Program: smoke --offline, smoke --spend (implemented, never run), usage text. check.sh runs smoke --offline after check (ruling 10).
- Ruling 40: Finish reports a failed ledger write on stderr and returns 1; later checks are skipped. Ruling 9: the target is
  passed to Redaction.Describe in the runner and Finish; evidence strings hold counts and names only.
- ClassifyModelFailure as the guide shows it, ClientResultException only (ruling 1). The resolver check runs (not skipped).
- Self-checks added: 7 (scripted loopback passes every check and prints no URL; retry; no retry; budget skip; no key or host in a
  failing row; ledger failure exits 1; plan overrun fails offline). Mutations proved: retry, redaction, ledger report.
- dry-run smoke: 35 requests, 12,000 input, 1,808 output tokens, within 2.7's 36/21,100/3,700; plus up to 14 more requests for
  retries. Output holds no URL (0 matches for ://, http). status.md method note unchanged.

## Checks
check.sh full: FULL GREEN; suite 2,652 passed three times and under da-DK; summary.txt "7286c154 full, 0 uncommitted".
Tool check: 54 passed. First full run failed the extension-block convention, second slopwatch SW003, third SW002; fixed.

## Notes and risks
- One unexplained failure of `check` (1 of 54) right after a build, name not captured; 14 later runs and 6 smoke runs were clean.
- Plan numbers are offline measurements plus margin; a live model that takes more rounds is reported as "over the plan"
  (information live, a failure offline). SummaryModel of the target is unused: agents cannot name a runtime model.
- cancellation declares 2 requests (the stream and the next run), sub-agent 3, handoff 2 against 4 and 3 in 2.5.
- The provider text of a live row (statuses, counts) was never run against a real endpoint.
- README proposals: none. CHANGELOG: none. Docs: releasing.md names smoke --offline in check.sh.
