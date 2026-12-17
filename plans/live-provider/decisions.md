# Decisions: performance tests and a smoke against a real provider

Answers and rulings, newest section last. Never write the endpoint's URL, its host or the key into this file or any
other file of the repository.

## Owner answers and calls of the plan (ruled 2026-12-16, planning session)

1. **The API shape is OpenAI-compatible** (the owner's answer): Chat Completions at a base URL with
   `Authorization: Bearer`. The tool builds the `openai` shape only; `TYPESHIFT_LIVE_API` keeps its switch with that
   one value, so another shape is an addition later. The `request_credential` call takes no `header_name`.
2. **The first message of the first session** asks only for what is still open:

   > For the live performance checks I need three things before the key: 1. the API's base URL (for example
   > `https://api.example.com/v1`); 2. the model id to use, ideally a cheap one with tool calls and JSON-schema output,
   > not a reasoning model, and a second cheap model if there is one (for the policy's fallback check); 3. the price
   > per million input and output tokens, if you know it. Please don't paste the key here: once I know the host I'll
   > open a secure form for it. I'm building the offline parts meanwhile.

   Then the orchestrator keeps working. On the answer: `get_environment`, then `request_credential` for the host
   (`display_name` "Typeshift live tests"), then offer once to save `TYPESHIFT_LIVE_ENDPOINT`, `TYPESHIFT_LIVE_MODEL`
   (and the second model and prices) as environment variables with `update_environment`, so a successor session has
   them. The URL goes nowhere else: `plans/` is public with the repository. If the owner declines the variables, the
   orchestrator passes the URL to the live builder in its brief only and asks the owner again in a successor
   session, which cannot read the old one. The model ids and prices may go here (section "Endpoint" below), since the
   published numbers name the model.
3. **`TYPESHIFT001` stays on the model policy for 1.0.0-beta.1** (the plan's default): lift it in a later beta, after
   the smoke passed against two kinds of provider. F3.6 is not built; owner call listed.
4. **The spend ledger is committed**, `tools/Typeshift.Tools.Performance/ledger.json`, with dates, version, shape,
   model ids and token counts, no host, URL or key.
5. **Where users read the numbers:** `docs/contributing/status.md#measurements` holds the tables; a section
   `## What a run costs` in `docs/guide/how-a-run-works.md` states the facts a user acts on and links the table. It is a
   new section of an existing page, so it needs no owner call; its fact-map row of AGENTS.md is updated with it.
6. **Published numbers name the API shape and the model id**, never the URL or the vendor.
7. **Caps:** 4 EUR over the ledger, 1 EUR per invocation; the fifth euro stays for the release-time smoke.
8. **The smoke in the release checklist** runs "when a key is at hand"; it is required only before lifting an
   `[Experimental]` mark.

## Endpoint

Filled in by the session that receives the owner's answer: API shape, model ids, prices per million tokens, the date
the credential was saved, the probe's status code. No URL, no host.

- API shape: OpenAI-compatible Chat Completions (`TYPESHIFT_LIVE_API=openai`), Bearer key injected by the proxy.
- Models (orchestrator's default from the endpoint's model list; the owner named none): `qwen/qwen4-35b-a3b`
  (`TYPESHIFT_LIVE_MODEL`), fallback `z-ai/glm-5.3-flash` (`TYPESHIFT_LIVE_MODEL_2`). Overturn in `owner-calls.md` 1.
- Prices per million tokens, EUR (owner, 2026-12-17): `qwen/qwen4-35b-a3b` input 0.066, cached input 0.012,
  output 0.396; `z-ai/glm-5.3-flash` input 0.12, cached input 0.03, output 0.48. Owner call 16 is settled: the EUR
  caps apply from phase 7 on.
- Credential saved 2026-12-16 as a network secret of the session's environment; `TYPESHIFT_LIVE_ENDPOINT`,
  `_API`, `_MODEL`, `_MODEL_2` saved as environment variables (a session started after that reads them).
- Probe `GET <endpoint>/models`: 200 (2026-12-16).
- The owner pasted the key into the first session's chat; they were advised to rotate it and enter the new one in
  the form.

## Review of the ledger (ruled 2026-12-16, planning session)

9. **The host never enters a file.** Plan 2.12 step 2 "Record host, shape, model and prices in the progress notes"
   and "keep passing them on the command line from the progress notes" are void: `plans/progress/` and
   `plans/reports/` are committed and public. Model ids and prices go to "Endpoint" above; the URL lives only in the
   environment variable, or in the orchestrator's brief to the live builder.
10. **`check.sh full` covers the tool.** LP1 adds to `.claude/scripts/check.sh`, after the demos and only when
    `tools/Typeshift.Tools.Performance` exists: a build of it with `-warnaserror` and `dotnet run --project
    tools/Typeshift.Tools.Performance -c Release --no-build -- check`. LP4 adds `-- smoke --offline`. Both are free and
    offline, so FULL GREEN speaks for the tool too. These two slices may edit that file.
11. **The spend ledger is committed after every `--spend` run**, in a commit of its own, before anything else, so a
    builder cut off later loses no spend.
12. **The decision LP3 drafts (`D9x`) is D93**, with the status "In force" like its index row. The extras take D94 and
    D95 (`plans/extras-and-release/decisions.md` 7).

## Review of LP1 (ruled 2026-12-16, phase 3 session)

Reviewer (opus) on `60c88a68~1..3ec31a1e`: 2 high, 4 medium, 3 low. Verified: no `AllowAutoRedirect` anywhere in
the tool; `HostGuard.cs:23` interpolates `uri.Host`. Budget locking, streaming settle, retries off, fail-closed
variables, the one clock and the docs part checked clean. None of these affects an offline run; all must land before
LP5 spends.

13. **Accepted (high): redirects bypass the host guard** (`SocketsHttpHandler` follows 30x under the outer guard).
    `AllowAutoRedirect = false` on every inner handler; a check where the loopback answers 302 to another host and
    the run fails without a second request.
14. **Accepted (high, ruling 9): socket and DNS errors print the endpoint's host** through `Redaction.Describe`.
    Redaction takes the configured endpoint and replaces its host and authority; the redaction check plants the host
    in an inner exception and asserts it is absent.
15. **Accepted (medium, ruling 9): the guard's refusal names `uri.Host`**, the configured host on a wrong scheme or
    port. The message names no host; the check asserts the configured host is absent.
16. **Accepted (medium, fail closed): a missing ledger file reads as nothing spent.** Refuse it with a
    `ConfigurationException`; a check proves it.
17. **Accepted (medium): entries without prices add nothing to the EUR total.** When `Eur` is null, price the entry
    from its tokens at the current prices; with no prices, the token caps alone apply (as today).
18. **Accepted (medium): a throwing ledger write leaks the request slot** (`BudgetAccount.cs:92-95`). Release in a
    `finally`; the write's exception does not hide the request's outcome; a check with a ledger that throws.
19. **Accepted (low): no check for a cancelled wait for a slot.** Add the one the reviewer names.
20. **Accepted (low): the ledger write is not durable and its temporary name is fixed.** `FileStream` with
    `Flush(true)`, a unique temporary name.
21. **Accepted (low): the live guard allows the loopback.** `allowLoopback: false` for the live client.

13-15 (the guard and the host) go to a fresh strongest builder alone, after LP2 hands back and before LP3. 16-21 ride
in front of LP3.

## LP2's hand-back (ruled 2026-12-17, phase 3 session)

22. **Accepted as a deviation: the stability criterion of §6.2 is not met on this VM.** Three full `measure` runs
    exited 1 with 7, 4 and 2 `unstable` rows, medians drifting down run over run, while one scenario twice back to
    back agreed within 3%. The builder lengthened warm-up (at least 5 s) and rows (3 s or 1,000 pairs) beyond §2.6.
    Default: the tool and its criterion stay as planned; LP3 records the numbers of its own run with the `unstable`
    flags shown, leads with B minus A within a run, and says they come from a shared 4-core cloud VM. Owner call 15.
    LP3 runs `measure` once more with nothing else running and records that run.

## Review of LP2 (ruled 2026-12-17, phase 3 session)

Reviewer (sonnet) on `6fbd0017~1..6f551430`: 0 high, 6 medium, 6 low. Verified: `ConcurrencyScenario.cs:60` reads
`mostInFlight` and line 109 passes the lifetime `loopback.MostInFlight` instead. Rulings 17-18 of models-page,
statistics, ABBA order, span grouping, the clock and the network checked clean. All ride in front of LP3, before it
records any number.

23. **Accepted (medium): M9's in-flight peak is a lifetime maximum.** Reset it per level (or record per-level
    peaks) and pass that to `Verdict`; a self-check holds the loopback at 1 in flight and expects the verdict at c=16
    (also covers finding 12).
24. **Accepted (medium): M9 is not interleaved, repeated or warmed per level.** Warm each level, interleave raw and
    Typeshift per level, at least 3 repetitions with the median; concurrency rows count in `AnyUnstable`.
25. **Accepted (medium): `PeakThreads` sampled when the pool is idle.** Sample on a timer of the injected
    `TimeProvider` during the run.
26. **Accepted (medium): `Limited` drops the 5 s warm-up for M3, M5, M6.** Keep `WarmupTime` in `Limited`; where a
    rig is rebuilt per length, warm each.
27. **Accepted (medium): the same-bytes check covers only the last body of one shape.** Capture every body and
    compare for the M2, M4 (4 rounds), M5 shapes and the first request of a tool run; fix what it finds.
28. **Accepted (low): span listener allocations inflate B's bytes.** Read `bytesAfter` before `run.Stop()`.
29. **Accepted (low): traces without `perf.run` never leave `SpanClock`.** Drop them when they stop.
30. **Accepted (low): `measure M2` runs nothing and exits 0.** Map M2 to M1; an unknown id exits 2.
31. **Accepted (low): M10 counts the 50 ms wait in self time.** Say so in its note, or null its self time.
32. **Accepted, no code (low): quick rows are not CI-grade.** LP3's docs say `--quick` is a smoke of the tool, not a
    measurement.
33. **Rejected (low): the join proof relies on the hash order in `ProviderClients.Take`.** The order holds today
    (the reviewer read it), a change that hashes earlier makes the test weaker, not wrong, and guarding it needs a
    seam in `src`. Recorded here so a later change to `ProviderClients` rereads the test.

## Review of LP1-fix (ruled 2026-12-17, phase 3 session)

Reviewer (sonnet) on `bd7a8d62~1..21e75aa2`: 0 high/medium, 5 low. Handlers, the refusal, the key's redaction and
every output path checked clean. 34, 36 and 37 ride in front of LP4.

34. **Accepted (low): `Redact` and `Describe` default `target` to null,** so a live caller that forgets it prints the
    host. The parameter becomes required (offline callers pass `null` explicitly).
35. **Rejected (low): `Chain` walks `InnerException` only.** Every exception printed is redacted, so nothing leaks;
    only depth is lost.
36. **Accepted (low): no check pins an IDN host or a non-default port.** One check with an IDN target on port 8443.
37. **Accepted (low): the redirect check's comment misstates what fails.** Redirect to `127.0.0.1` on another path,
    so the request counts are what fails with redirects on, and say so.
38. **Accepted as a limit (low): only the configured host's spellings are hidden,** not a resolved IP or another
    host in a provider's error body. Ruling 9 covers the configured endpoint; LP5's reviewer greps its output and
    the spend ledger for any host.

## LP3's hand-back (ruled 2026-12-17, phase 3 session)

39. **M5: a stored run grows with its history** (B minus A 85 us empty, 11.9 ms at 1,600 entries, about 9.4 us per
    entry against 1.7 raw). Not a defect of this milestone; LP4 adds a "Known gaps" entry to `status.md` that links
    the M5 row, so a later slice can profile the load path. No owner call.
40. **A ledger write that throws refuses later requests** (`BudgetAccount.RecordFailure`). LP4's `smoke` and LP5's
    commands report it at their end and exit non-zero.

## Review of LP3 (ruled 2026-12-17, phase 3 session)

Reviewer (sonnet) on `7ae23f1c~1..679346c4`: 0 high, 1 medium, 5 low. Budget, ledger, M9, the guard, status.md's
honesty (the recorded run is not the best of four, flags visible), D93 and the bans checked clean. 42-46 ride in
front of the next builder (LP5, or E1 if phase 5 runs first).

41. **Accepted (medium): releasing.md, AGENTS.md's Layout row and D93 name `smoke`, `smoke --spend` and `measure
    live` before they exist.** LP4 adds `smoke`; `measure live` comes with LP5. LP5 checks every sentence against
    `Program.cs`. If LP5 is "not run: no key" for beta.1, E5 marks `measure live` as not built yet on those pages.
42. **Accepted (low): releasing.md repeats status.md's reading rules and gives another duration.** Link
    `status.md#measurements` for the reading rules; one duration, status.md's.
43. **Accepted (low): `how-a-run-works.md` "What a run costs": a 127-column line, link text that is a page title,
    "the steps above" that points at no steps.** Rewrap; name what the last bullet means.
44. **Accepted (low): the ledger's temp file stays when the move fails.** Delete it in a `catch` and rethrow.
45. **Accepted (low): the Threads column counts threads kept from earlier levels.** Say so in the column's header in
    status.md.
46. **Accepted (low): the thread-peak check is not proven to need the timer.** Drive it with a fake clock or an
    explicit `Sample()`, and prove it fails without the timer.

## LP4's hand-back (ruled 2026-12-17, phase 3 session)

47. **Accepted as a deviation: the smoke's plan numbers per check come from offline measurement plus margin**
    (sub-agent 3, handoff 2, cancellation 2 requests against §2.5's 4, 3, 1; retries add up to 14). `dry-run smoke`:
    35 requests, 12,000 input and 1,808 output tokens, inside §2.7. Live, a check over its plan is reported, not
    failed; the caps still stop the run.
48. **Open: one unexplained `check` failure (1 of 54) right after a build, name not captured; 14 later runs clean.**
    LP5's builder runs `check` five times before any spend, captures a failing name to its report, and fixes it
    first when it is real.

## Review of LP4 (ruled 2026-12-17, phase 4 session)

Reviewer (sonnet) read `0ae37a6f~1..7286c154`: 0 high, 3 medium, 4 low. Verified by the reviewer: rulings 9, 34, 36,
37, 39, 40, 47, budget settle in `finally`, no host in spend output. 49-51 sent to LP5's builder before its first
`--spend`; 52-54 ride with them or in the next builder.

49. **Accepted (medium): the `timeout` check races on a 1 ms timeout** (`ProviderChecks.TimeoutAsync`,
    `SmokeCommand.Reconcile`). A cancel before the slot or before the guard fails the check or the reconciliation on a
    healthy library. Fix: a request cancelled before the guard is tolerated by `Reconcile`, or a floor (about 20 ms
    live); a self-check that cancels before the guard and stays green.
50. **Accepted (medium): `cancellation` asserts no worst-case charge and no "next run starts without waiting".**
    Record `ChargedAtWorstCase` before, require growth; bound the next run's start.
51. **Accepted (medium): an empty answer after a spent output cap reads as fail** (probe, run, stream, raw-path).
    Empty text with the output cap reached or reasoning tokens reported returns `inconclusive` (plan §8 risk row).
52. **Accepted (low): model variance read as fail** (`SingleOrDefault` on decisions, `chat.Count == 2`,
    `agents.Count == 2`; `ResumeAsync` skips its usage comparison silently). Map to inconclusive or a note.
53. **Accepted as owner call's default (low): EUR caps apply only with prices.** Without prices the token caps (150k in,
    40k out per run) bound the spend, far under 1 EUR at the chosen models' public prices. `owner-calls.md` lists it.
54. **Accepted (low): spend mode exits 0 with no pass** (all skipped, blocked or inconclusive). Exit 1 when no check
    passed or the wall time skipped any.
55. **Rejected (low): `Tapped` records no status on streams.** Only the non-streaming fallback check reads it; no
    failure today.

## LP5's hand-back (ruled 2026-12-17, phase 4 session)

56. **Accepted, rerun required: the smoke's published verdicts must be observed.** LP5 changed the tool's verdicts
    after the live run (`stream`, `timeout`, `burst` to inconclusive, `fallback-unknown-model` to blocked) without a
    rerun; 10 of 19 checks did not pass live, most because `qwen/qwen4-35b-a3b` reasons through 16 and 64 output
    tokens. LP5b (strongest) gives the one-word checks 256 output tokens (the safe default; owner call 17), runs
    `dry-run smoke` against the caps, then `smoke --spend` once, commits the ledger alone, and replaces status.md's
    table with the observed verdicts. A `fail` that is Typeshift's is reported, not fixed.
57. **Accepted: `measure live` has no offline self-check.** LP5b adds one against the loopback, as `check` does for
    `measure`.
58. **Accepted as a fact: an unknown model answers 401 on this provider**, so `fallback-unknown-model` is `blocked`
    there; the policy reads 401 as `Auth` and rightly does not fall back. Recorded in `facts.md`.

## Review of LP5 (ruled 2026-12-17, phase 4 session)

Reviewer (sonnet) read `fa020f77~1..fbc31b5a`: 0 high, 4 medium, 4 low. Verified by it: no `://`, `Bearer`, `sk-` or
em dash in the diff; ledger committed alone after each spend; ledger totals and token rows match the docs; ruling 41
true. 59-65 sent to LP5b's builder before its `--spend`.

59. **Accepted (medium): `measure live` lets a provider failure escape `Finish`** (`LiveMeasureCommand.MeasureAsync`),
    printing a raw `HttpRequestException` message that can hold the host. Catch `Exception`, stop with
    `Redaction.Describe(exception, target)`, let `Finish` run; a self-check with a failing loopback that prints no
    host and still writes `Spent:`.
60. **Accepted (medium): `RequireAnswer` reads any empty answer with output tokens as inconclusive,** wider than
    ruling 51. Inconclusive only with reasoning tokens reported or the output cap reached; a self-check "output 5,
    reasoning 0, no text" expects fail. `stream`'s one-update case the same way.
61. **Accepted as owner call's default (medium): exit 0 does not mean every check passed.** `releasing.md` says a
    release that lifts an `[Experimental]` mark needs each check of that feature to pass in the smoke's table, not the
    exit code alone. Owner call 18.
62. **Accepted (medium): status.md's verdicts were not observed.** Ruling 56; LP5b.
63. **Accepted (low): `Reconciles` tolerates bypasses up to `Cancelled`.** Count only requests cancelled before the
    guard.
64. **Accepted (low): L4 does not check the tool was called.** Require the tool call, or mark the row.
65. **Accepted (low): how-a-run-works.md repeats the `ask_user` conversation-id rule.** Link
    `tool-approval.md#asking-the-user` instead.
66. **Accepted (low): ruling 45's note is prose, not the column header; ruling 46's check does not prove a failure
    without the timer.** Rides in the next builder (E1).

## Review of LP5b (sonnet, 2026-12-17, phase 5 session): 0 high, 0 medium, 5 low

67. **Accepted (low): ruling 63's AsyncLocal flag assumes the guard sends on the budget call's flow.** A send from a
    fresh execution context over-counts `Cancelled` and fails reconciliation (a false alarm, never a hidden bypass);
    no live path does it today. Fix: one comment at `HostGuard`'s flag naming the flow assumption. Rides in E2.
68. **Rejected (low): `Reconciles` is stricter than before.** That is what ruling 63 asked for; a pre-send failure
    that is not a cancel should fail the run.
69. **Accepted (low): `CancellingClient` holds the literal `http://127.0.0.1/v1/models`.** Loopback, no leak, but
    the review's "no `://`" check trips on it. Fix: build the URI from `HostGuard.Loopback`. Rides in E2.
70. **No code (low): `measure live`'s table in status.md predates ruling 59.** Ruling 59 changed only the stop
    message, not the numbers; the table stays until a rerun. Listed under owner call 15's numbers in the release
    checklist as "measure live not rerun after rulings 59 and 64".
71. **Accepted (low): the L4 self-check proves the tool call by an absent text.** Fix: assert a positive tool-call
    count in `Given_A_Loopback_For_The_Provider_Measure_Live_Fills_Every_Row`. Rides in E2.
