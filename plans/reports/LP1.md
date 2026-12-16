# LP1 report: the performance tool's base, and MP1's docs fixes

Branch `claude/exciting-edison-ez1nds`, three commits.

## Commits

| SHA | Subject |
|---|---|
| 60c88a68 | Updated models.md and its scenario, the document's run is checked |
| 4d77e54d | Added Typeshift.Tools.Performance, the loopback, guards and budget |
| 3ec31a1e | Updated check.sh, the full check builds and checks the performance tool |

## Part 1: models-page rulings 11 to 15

- 11: `CannedConnector` (`samples/Typeshift.Samples.Docs/Hosting/Connectors.cs`) now serves each document a
  `ScriptedChatClient` that answers `CannedConnector.Answer`; `provider-document-run` checks the run's text against
  it. Only `RunningAgents` uses that connector (the main registration), so no other scenario moved. Proved: with
  `.WithProvider(document)` commented out, the docs scenarios threw "Expected a run handed a provider document to
  answer on its client"; restored, they pass. The snippet regions above the change did not move, so
  `docs:snippets:check` stays clean.
- 12: "When a provider fails" keeps the exception and the conversation columns; the "Message holds" column is gone,
  and the lead links `diagnostics.md#errors-at-run-time` for the words and the fix (the closing bullet that linked
  it again is removed). AGENTS.md's fact-map row "Errors at run time" no longer lists models.md.
- 13: the `AddChatClient` row reads "unless the resolver's document or the default provider's key takes the run".
- 14: the rules list of "How a run finds its client and model" now says a call-site document wins over the resolver,
  which the run then does not ask; "A default provider per run" and "Choosing at the call site" link it instead of
  restating it. The "serves the whole run" fact stays in the rules list; "Choosing at the call site" keeps a short
  pointer with the link. The policy section's "serves the whole run" is about the call-site policy, a fact of its
  own, and stayed.
- 15: no page holds "Providers your customers bring" (grep of docs, src, README.md); nothing to fix.

## Part 2: F3.1, the tool

`tools/Typeshift.Tools.Performance`, outside the solution, imports `build/UseGenerator.props` (later slices declare
agents), references ASP.NET Core and `Microsoft.Extensions.AI.OpenAI` only (ruling 1: no Anthropic package).

| File | What |
|---|---|
| `Program.cs` | `check`, `dry-run smoke`, `dry-run measure live`, `Usage()`; the one `TimeProvider.System` under `#pragma warning disable RS0030` with its reason |
| `Configuration/LiveTarget.cs`, `Caps.cs` (with `Prices`), `ConfigurationException.cs` | TYPESHIFT_LIVE_* read and validated (exit 2), caps only lowered by a variable, invariant parsing |
| `Guards/HostGuard.cs`, `Redaction.cs` | the guard and its count; the redaction of the known key, auth headers and `sk-` keys, 300 characters |
| `Clients/ClientFactory.cs` | one guarded HttpClient for the live endpoint (proxy on) and one for the loopback (`UseProxy = false`); OpenAI client with `ClientRetryPolicy(maxRetries: 0)`, explicit endpoint and key |
| `Loopback/LoopbackProvider.cs`, `LoopbackReplies.cs`, `LoopbackReply.cs` | Kestrel on 127.0.0.1:0, JSON and SSE with usage, `/v1/models`, the failure models, the FIFO, counts of requests, bytes, the most in flight and the last output cap, `Hold` and `Failing` for the checks |
| `Budget/BudgetAccount.cs`, `BudgetChatClient.cs`, `Reservation.cs`, `BudgetTotals.cs`, `BudgetExhaustedException.cs`, `Ledger.cs`, `Plan.cs` | reservation under a `Lock` then the slot; settle once on every exit; the ledger through a temporary file and `File.Move`; the plans |
| `Measuring/ResultJsonContext.cs` | ledger serialization, required constructor parameters and nullable annotations respected, so `{}` refuses |
| `Checks/SelfCheck.cs` | 20 checks, named like tests |
| `ledger.json` | `{"entries": []}` |

Also: `Directory.Build.props` comment as §6.1 words it; `check.sh full` builds the tool with `-warnaserror` and runs
`check` after the demos, only when the folder exists (ruling 10).

### Done shows

- `dotnet build tools/Typeshift.Tools.Performance -c Release -warnaserror`: 0 warnings, 0 errors.
- `check`: all 20 passed, exit 0.
- `dry-run smoke` with every TYPESHIFT_LIVE_* unset: exit 2, "Missing configuration: set TYPESHIFT_LIVE_ENDPOINT
  and TYPESHIFT_LIVE_MODEL. dry-run lists every variable." and the variable names. With sample variables (a `.test`
  endpoint, a sample model, sample prices): the plan, the caps and the ledger, exit 0; the endpoint is not printed.
- `grep -rn "Stopwatch\|UtcNow\|TimeProvider.System" tools/Typeshift.Tools.Performance`: only `Program.cs:10`,
  under the pragma.
- `SourceConventionTests` and `DecisionCitationTests`: 13 passed.
- `check.sh full`: FULL GREEN at 3ec31a1e, 0 uncommitted; the suite 3 times and under da-DK, 2652 tests each, none failed; the tool built and its check passed.

### Mutation proofs

- Ruling 11's check fails with the document ignored (above).
- `BudgetChatClient` with `options ?? new ChatOptions()` in place of the clone: the check
  `Given_Options_Of_The_Caller_The_Output_Cap_Lands_On_A_Copy` fails ("the caller's options now cap at 64").

## The checks (section 4)

Built: over the cap never reaches the server; no usage, a stream read halfway, a stream the server cuts and a
cancelled request each charged the reservation (and the reservation and the slot released); a usage report and a
stream read to its end charged their usage; 16 concurrent reservations against a cap that fits 5 (5 answered, 11
refused, 5 at the loopback, held by a gate so the order is fixed); at most the concurrency in flight; the output cap on
a copy of the caller's options (the loopback reads `max_completion_tokens`); the guard refusing another host and http
to the configured one, before sending; redaction of a planted key, a header and an `sk-` key, and `LiveTarget`'s
`ToString` and `Describe` without the key or the host; a 500 is one request and the guard's count equals the budget's;
the ledger round trip and four corrupt ledgers; missing variables named; a non-https endpoint; an API other than
openai; each reply shape (text, tool call, stream with usage, 404) through the OpenAI client.

## Deviations

- Ruling 1: no Anthropic client, package or check; `TYPESHIFT_LIVE_API` accepts `openai` only and refuses any other
  value with exit 2.
- Rule 7's message would print the configured host ("this run only calls {configured} and the loopback"); ruling 9
  forbids that, so it reads "this run only calls the configured endpoint and the loopback."
- `Given_Known_Samples_Median_P95_And_Ci_Ranks_Match` is not built: `Measuring/Statistics.cs` is not in §6.1's file
  list and goes with F3.2. `Clients/LiveConnector.cs` likewise waits for the connector checks.
- The key check covers the printed texts; the JSON results file does not exist yet (F3.2's `Report`), and the ledger's
  type holds no field a key could go into.
- A canceled wait for a slot releases the reservation uncharged: the request was never sent. Every request that got a
  slot settles at its reservation on any failure, as §2.7 says.
- Extra checks beyond §4: usage charged, stream to its end, a cut stream, a cancelled request, the concurrency limit,
  the cap on a copy, an endpoint without https, an API other than openai.
- `dry-run` prints the model id (the plan's §2.10 output names it; the decisions file holds the ids). I ran it only
  with sample variables, so no real TYPESHIFT_LIVE_* value was printed in this session.

## Owner calls

None new.

## Not checked, risks

- The guard letting the configured https host through: offline, no real host is called (LP1 made no request outside
  127.0.0.1). The SDK's request through the cloud proxy (`UseProxy` on for the live client) is first exercised by LP5.
- `Given_A_Cancelled_Request_...` and `..._Concurrency_Are_In_Flight` use the real clock through the tool's one
  `TimeProvider` (a 200 ms cancel, a 20 ms delay); the results do not depend on the timing.
- The loopback's request bodies go through a `MemoryStream` rather than a pooled buffer; F3.2 may tighten it before
  measuring.
- No CHANGELOG line (tooling only), no docs page for the tool (F3.3).
