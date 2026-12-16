# Plan: performance tests and a smoke against a real provider

Rulings on this plan's owner calls are in `plans/live-provider/decisions.md`; they win over the text below. In short:
the owner's key is for an **OpenAI-compatible** endpoint, so only the `openai` shape is built (the Anthropic and Azure
branches of 2.10 to 2.12 are not); the endpoint's URL never enters the repository; `TYPESHIFT001` stays on the policy
for 1.0.0-beta.1, so F3.6 is not built. "F1" below is `plans/default-provider/plan.md`, "F2" `plans/models-page/plan.md`.

> "Actual performance tests with a real provider, I'll provide an API key and URL later on (the agent should prompt
> me immediately at the start of the next run so it can test later on, it gets 5 EUR of credits on that key)"

Outcome in one paragraph: a console app, `tools/Typeshift.Tools.Performance`, outside the solution and CI like the
generator's tool. Its main instrument is a **loopback provider**: a local Kestrel server that answers in OpenAI's
Chat Completions shape with a fixed delay, so Typeshift's overhead against the raw `IChatClient` is measured for
free and without network noise. The real provider then **checks that the numbers hold** (the run's own time from its
spans, the time to the first streamed update, the tokens Typeshift adds to a request) and runs a **smoke** of every
external call path the release uses, each with pass/fail evidence. Every live request passes a budget that reserves
its worst case before it leaves the process, a ledger committed to the repository carries the spend across sessions,
and the tool only ever calls the configured host. Nothing changes in the library's public API. The orchestrator asks
the user for the URL, API shape and models in its very first message, and the slices that need the key run last.

## 1. Code map

### 1.1 How the repository measures today

- `tools/Typeshift.Tools.Generators/Typeshift.Tools.Generators.csproj:1-27`: the model for the new tool. `Exe`,
  `net11.0`, outside `Typeshift.slnx` (`Typeshift.slnx:1-15` lists src, samples, tests only), never built by CI
  (`.github/workflows/*` name no `tools/`), `ConcurrentGarbageCollection=false` (line 9) so a collection on another
  thread does not count toward the measured CPU time.
- `tools/Typeshift.Tools.Generators/Program.cs:1-36`: the command switch over `args` (`measure`, `fuzz`) and a
  `Usage()` that prints to stderr and returns 2. Copy this shape.
- `tools/Typeshift.Tools.Generators/GeneratorCost.cs:103-129`: how it reads cost without the banned clock: CPU time
  from `Environment.CpuUsage.TotalTime`, bytes from `GC.GetAllocatedBytesForCurrentThread()`, least CPU of 15 runs
  and the median bytes, warm-up runs first (lines 21-24). Output is plain lines to stdout formatted with
  `CultureInfo.InvariantCulture` (lines 18, 53-59).
- `tests/Typeshift.Tests/Testing/Allocations.cs:5-24`: bytes on the running thread, valid only when the work
  completed synchronously; `AllocationsCollection` disables parallelization (line 26-27).
- `tests/Typeshift.Tests/Hosting/AllocationBudgetTests.cs:11-31` (budgets: a run 28,000 B, each further model call
  18,000 B, each stored entry 1,950 B), `:33-40` (an `ActivityListener` on the `Typeshift` source with
  `AllDataAndRecorded`, so spans are recorded as in an app that exports them), `:72-92` (seeding a long conversation
  through `ITypeshiftStore<Guid>.AppendConversationAsync`), `:213-219` (five warm-up passes). Offline, scripted
  client, bytes only: no time, no HTTP, no SDK serialization, no streaming latency, no concurrency.
- `docs/contributing/status.md:64-82`: the one measurement table the repository keeps (the generator's cost per pair,
  "the least CPU time of 15 runs on a shared machine of 4 cores"), inside "Known gaps" because it explains a gap.
- `docs/contributing/releasing.md:62-80`: release step 5 runs the generator tool's `measure` and `fuzz` by hand and
  compares with the status table. `:118-120`: "The mark comes off once the API held against real providers."

### 1.2 The rules a tool builds under

- `Directory.Build.props:33-49`: `IsApp` is true only under `samples/` and `demos/`; `BannedSymbols.txt` applies to
  every project, `BannedSymbols.Library.txt` (bans `TimeProvider.System`) to every project that is not an app, so to
  `tools/`. `EnforceCodeStyleInBuild` is on everywhere; `TreatWarningsAsErrors` is on.
- `BannedSymbols.txt:3-25`: `Stopwatch`, `DateTime(Offset).(Utc)Now`, `Environment.TickCount(64)`,
  `Thread.Sleep`, `Task.Delay` without a `TimeProvider`, `CancellationTokenSource(span)`, `CancelAfter`,
  `PeriodicTimer(span)`. Allowed: `TimeProvider.GetTimestamp()/GetElapsedTime()`,
  `Task.Delay(span, time, ct)`, `new CancellationTokenSource(span, time)`, `new PeriodicTimer(span, time)`,
  `Environment.CpuUsage`, `GC.*`, `ThreadPool.*`, `Monitor.LockContentionCount`, `Activity.Duration`.
- `Directory.Build.props:33-35`, the comment over the style rules: "The tools measure CPU time and the compiler's own
  count, which the clock rule leaves alone." The new tool reads the real clock once, so F3.1 rewrites that sentence.
- `AGENTS.md:305-308`: "the few intended uses carry `#pragma warning disable RS0030` and their reason. Only an app
  names `TimeProvider.System`, which here means a sample or a demo."
- `tests/Typeshift.Generators.Tests/Repository/SourceConventionTests.cs:16` reads `tools` too (no `== null`, no
  `this` parameter, no TODO, 120 columns), through `Repository/Support/RepositoryFiles.cs:17-24` (skips `bin/`,
  `obj/`). `DecisionCitationTests` checks every `// Dnn` a comment of `tools/` cites.
- `build/UseGenerator.props:1-14`: a project that declares agents imports it (the generator as an analyzer plus
  `src/Typeshift/buildTransitive/Typeshift.props`, which turns `GenerateDocumentationFile` on unless set: D68).
  Keep every type `internal` (the docs sample does: `samples/Typeshift.Samples.Docs/Agents/HelpCenterAgent.cs:6`),
  so CS1591 never fires, and use XML docs on tool methods for their descriptions.
- `Directory.Packages.props:9-35`: `Anthropic` 13.14.0, `Microsoft.Extensions.AI.OpenAI` 10.11.1 are already
  central. Kestrel comes from `<FrameworkReference Include="Microsoft.AspNetCore.App" />`, as the docs sample does
  (`samples/Typeshift.Samples.Docs/Typeshift.Samples.Docs.csproj:12-14`). No new package version is needed.

### 1.3 The library paths the live checks exercise

- Model policy, `[Experimental("TYPESHIFT001")]`: `src/Typeshift/Hosting/ModelPolicy.cs:21-25` (type, `LongestWait`),
  `:39` (`None`), `:53` (`Handle`), `:88-97` (`Timeout(untilFirstUpdate)` and its message), `:182-191` (`Retry`),
  `:201-240` (`FallbackToModel`, `FallbackToProvider`, `FallbackTo`).
- `src/Typeshift/Hosting/ModelPolicyChatClient.cs:15` (innermost client of a run), `:51-73` (a policy without rules
  or timeout passes the call straight through), `:93-117` (attempt loop: `Attempt.Start(UntilFirstUpdate, _time, ct)`,
  a failure when the caller did not cancel goes to `HandleAsync`), `:119-140` (a stream commits once its first update
  reached the caller).
- `src/Typeshift/Hosting/ModelFailure.cs:17-73` (the kinds), `:79-88` (classification: the app's
  `ClassifyModelFailure` first, then `OperationCanceledException`/`TimeoutException` as `Timeout`, an
  `HttpRequestException` by status, else `Unknown`), `:92-98` (`ExperimentalIds`). The OpenAI SDK throws
  `ClientResultException`, which is `Unknown` until the app classifies it
  (`samples/Typeshift.Samples.Docs/Scenarios/Models.cs:97-106`, `docs/guide/models.md:775-806`).
- The other `TYPESHIFT001` sites: `Hosting/AgentHost.cs:257`, `Hosting/IAgentHost.cs:48`,
  `Hosting/TypeshiftExtensions.cs:125` (`FromStatus`), `DependencyInjection/TypeshiftOptions.cs:83-84`
  (`ClassifyModelFailure`), `Agents/RunOptions.cs:108`, `:191`, `Agents/Agent.cs:37`. `docs/guide/models.md:732-736`
  is the warning box; `docs/contributing/decisions.md:879-882` (D89) and `:2582-2583` (D91) state the rule.
- Providers: `Hosting/ChatProvider.cs:17-56` (the document, `ApiKey` left out of `ToString`),
  `Hosting/IChatProviderConnector.cs:16-28`, `DependencyInjection/TypeshiftBuilder.cs:228` (`WithProviderConnector`),
  `:284` (`WithDefaultProvider(key)`, the static default today; F1 adds the runtime resolver),
  `Hosting/ChatClients.cs:44-75` (default and keyed resolution, the messages),
  `DependencyInjection/TypeshiftOptions.cs:60` (`ProviderClientIdleTime`).
- Evidence a check can read without trusting model text: `Conversations/ConversationEntry.cs:53-93` (`Model`,
  `Provider`, `Usage`, `IsSummary`, `EndsRun`), the spans of `Telemetry/Telemetry.cs:11` (source `Typeshift`),
  `:20-46` (`invoke_agent` with `typeshift.provider` and usage), `Telemetry/InstrumentedClients.cs:25-40` (`chat`
  spans per attempt), the span events `typeshift.model.retry` / `typeshift.model.fallback`
  (`docs/guide/observability.md:83-97`).
- Compaction knobs: `Agents/RunOptions.cs:56-79` (`WithMaxInputTokens`, `WithTargetInputTokens`,
  `WithSummaryModel`).

### 1.4 Provider setup elsewhere

- `samples/Typeshift.Samples.Docs/Program.cs:10-13`: "Only a real provider's call stays compile-only: its clients
  are built, and nothing calls them." The guide's real-client snippets: `Scenarios/Models.cs:44-65` (OpenAI, local
  OpenAI-compatible with `ApiKeyCredential("none")` and an `Endpoint`), `:136-145` (client retries),
  `Scenarios/Models.Anthropic.cs:10-17`, `Hosting/Connectors.cs:8-33` (a connector switching on `Kind`).
- `demos/Typeshift.Demos.Shared/Providers/ProviderCatalog.cs:8-16` (`openai` / `anthropic` / `canned` definitions,
  `${VAR}` keys read from the environment, `:64-74`), `Providers/CatalogClients.cs:35-55` (OpenAI client with an
  endpoint, Anthropic client), `Hosting/Demo.cs:62` (`TimeProvider.System` in an app).
- `docs/guide/models.md:237-321` ("A real client"), `:416-441` (client retries multiply with the policy's),
  `:660-687` (what a failing provider looks like), `:689-736` (the policy).

## 2. Design

### 2.1 What the numbers must mean

A model call takes 300 ms to several seconds and varies by about as much between two identical calls; Typeshift's
own work in a run is expected to be well under a millisecond. Comparing end-to-end latency against a real provider
therefore measures the provider and the proxy, not Typeshift: with a spread of 200 ms, telling 0.5 ms apart would need
hundreds of thousands of paired calls. So the tool separates three questions and answers each with the instrument
that can:

| Question | Instrument | Metric |
|---|---|---|
| What does Typeshift add to a run, in time, CPU, memory, and under load? | Loopback provider, free, repeatable | Paired difference Typeshift minus raw (median, 95% CI), p95, CPU per run, bytes per run, self time, throughput, lock contention |
| Do those numbers hold against a real provider? | Real provider, few calls | Self time from spans on real runs (same metric as offline), time to first streamed update A/B, a gross-regression bound on end-to-end A/B |
| What does Typeshift add to what the provider bills? | Real provider, one call per shape | Input tokens Typeshift sends against the same request written by hand, from the usage the provider returns |
| Does every external path work against a real provider? | Real provider, the smoke | Pass/fail per path with evidence from entries, spans and exceptions |

**Self time** is the run's wall time minus the time covered by its `chat` spans and by those of its `execute_tool`
spans that hold no `invoke_agent` (a sub-agent's call stays Typeshift's own work, less the sub-agent's model calls),
each as a union of intervals so that concurrent calls are not subtracted twice: what a run spends in Typeshift, the
store and the SDK glue outside the model and the tools. Because it subtracts each run's own
network time, it is stable against a real provider too, and comparing it with the loopback's value is the check that
"the numbers hold". Wall time is measured by the tool around the call (`TimeProvider.GetTimestamp`), so work before
the `invoke_agent` span opens (loading the conversation) counts.

**Same request for A and B.** The raw variant sends what Typeshift sends: the system message and tool declarations
come from the host's `ResolveOptionsAsync()` (`docs/guide/generated-members.md:50`, `:137`), the tools are invoked by
Microsoft.Extensions.AI's `FunctionInvokingChatClient` over `AIFunctionFactory.Create` of the same static methods,
and both sides carry `UseOpenTelemetry` so both record spans, as an app that exports them does. The difference is
then Typeshift's processing, not a different prompt. The token comparison (L1) instead compares against a request
written by hand from the same methods and instructions, which is the honest answer to "what do I pay for Typeshift".

### 2.2 The loopback provider (the main instrument)

An in-process Kestrel server (`WebApplication.CreateSlimBuilder`, bound to `127.0.0.1:0`) that answers:

- `POST /v1/chat/completions`, non-streaming: OpenAI's `chat.completion` JSON with `usage`
  (`prompt_tokens` = request bytes / 4, `completion_tokens` = the reply's word count, deterministic).
- The same with `"stream": true`: `chat.completion.chunk` SSE events, `Chunks` of them (default 20) with
  `ChunkDelay` between (default 2 ms), the last with `finish_reason`, then a usage-only chunk, then `data: [DONE]`.
- `GET /v1/models`: one model, for the probe path.
- Reply choice, in order: a reply a scenario enqueued (`Enqueue(Reply)`, a FIFO, used by `smoke --offline`); else the
  rule: when the request offers tools and fewer than `ToolRounds` tool messages follow the last user message, a tool
  call of the first offered tool with `DefaultToolArguments`; else a text reply. Tool call ids are unique per reply.
- Delays through `Task.Delay(Delay, time, ct)` with the tool's one `TimeProvider`. `Delay` before the response (or
  before the first chunk) is 0 ms by default for overhead and 200 ms for the concurrency scenario.
- Failure models chosen by the request's `model`, so a scenario provokes them through `WithModel(...)`:
  `loopback-404` (`404 model_not_found` JSON), `loopback-400`, `loopback-401`, `loopback-429` (with
  `Retry-After: 0`), `loopback-500`, `loopback-slow` (waits `SlowDelay`, default 30 s, honoring cancellation),
  `loopback-nousage` (no `usage` field), `loopback-cut` (closes the stream after 3 chunks).
- Reading the request: one `JsonDocument` over a pooled buffer for `model`, `stream`, the last message's role, the
  tool messages after the last user message, and the first tool's name. Responses for the common replies are
  pre-serialized `byte[]`, so the server's cost is nearly the same for both variants.
- The server counts requests and bytes, so a check can assert that a refused request never arrived.

Alternatives weighed: the server in a child process (absolute CPU and bytes of the client alone, but scripting it
needs a control endpoint; the **HTTP floor** row, a raw `HttpClient` POST of a typical body, bounds the server's share
instead); a scripted `IChatClient` in process (what `AllocationBudgetTests` already does; it skips the OpenAI SDK's
serialization of Typeshift's larger requests and the SSE parsing, which every real app pays); Anthropic's shape on
the loopback too (no gain for overhead; the live check covers it).

### 2.3 Offline scenarios (`measure`)

Each scenario builds its own `ServiceCollection` with `AddTypeshift()` (the in-memory store, no registration), the
loopback client as the default client (`AddChatClient`), and the raw pipeline beside it. All run sequentially unless
named concurrent. Raw = A, Typeshift = B.

| # | Scenario | A | B | Reported |
|---|---|---|---|---|
| M0 | HTTP floor | raw `HttpClient` POST of a 1 KB body | | median, p95, bytes per request |
| M1 | A run, no tools | `GetResponseAsync([system, user])` | `RunAsync(prompt)` without a conversation | A/B table (2.6) |
| M2 | A run with a conversation | | `WithConversationId(new).RunAsync` (stores entries) | B row, difference to M1's B |
| M3 | Streaming | first text update of `GetStreamingResponseAsync` | first text update of `RunStreamingAsync` | time to first update A/B, whole stream A/B |
| M4 | Tool round trip | FICC over the same tool, 1 and 4 rounds | toolset tool, 1 and 4 rounds | per run and per further round (4 minus 1, divided by 3) |
| M5 | Stored history of growing length | the app sends the same history itself | 0, 100, 400, 1,600 seeded entries | per run at each length, the per-entry slope (least squares) |
| M6 | Compaction | | over `WithMaxInputTokens`, with and without a summary call | B rows, the summary call's client-side cost |
| M7 | Sub-agent | | caller, one sub-agent call, answer (3 model calls) | self time per run |
| M8 | Handoff | | triage hands off, billing answers | self time per run |
| M9 | Concurrent runs | raw at concurrency 1, 4, 16, 64, 256, `Delay` 200 ms | same | throughput against the ideal c / 200 ms, p50/p95 latency, peak `ThreadPool.ThreadCount`, `Monitor.LockContentionCount` per run, work items per run, bytes per run, gen0/1/2 per 1,000 runs |
| M10 | Policy paths | | `Timeout(50 ms)` on `loopback-slow` then `FallbackToModel`; `Retry(1)` on `loopback-429`; `FallbackToModel` on `loopback-404` | time each path adds beyond its configured wait (the timeout fires on time under load) |
| M11 | Cancellation | | cancel after the first streamed update | time from `Cancel()` to the exception, and that the next run on the conversation starts at once (claim released) |

Each scenario's agents and tools live in the tool (`Agents/`, `Toolsets/`): one instruction line, an
`OrderToolset` of three tools with one string parameter each, a caller and a sub-agent, a triage and a billing agent.

### 2.4 Live measurement (`measure live --spend`): only what is worth the money

| # | Scenario | Requests | Why it earns its cost |
|---|---|---|---|
| L1 | Token overhead: no tools, a toolset of three, `UseQuestions()`, a sub-agent tool, structured output; Typeshift against the request written by hand | 10 | Exact, deterministic, user-relevant ("what each tool adds to every request"), one call per variant |
| L2 | A run, A/B, 1 warm-up pair + 10 pairs | 22 | Self time on real runs (the "numbers hold" check) and a bound on gross regressions |
| L3 | Streaming, A/B, 1 + 10 pairs | 22 | Time to first update: a buffering bug would add hundreds of ms, which this detects |
| L4 | Tool round trip, A/B, 1 + 5 pairs | 24 | Same number of model calls both ways; self time with tools on a real provider |
| L5 | Compaction on a seeded ~3k-token conversation, plus the same without compaction | 3 | Input tokens saved, the summary's tokens and latency |

Left to the loopback, because the provider would only measure itself: history growth (prefill dominates), concurrency
(the provider's rate limits and the proxy's connection limits dominate, and a 5 EUR key is likely on a low tier),
sub-agent and handoff timing, the policy's timing, cancellation latency. The live command also runs the loopback
equivalents of L2 to L4 (free) and prints the two self times side by side.

Prompt caching: providers cache prefixes, so A and B send identical system and tool prefixes (2.1) and each pair puts
the same nonce into its user message; the report shows cached input tokens per variant so an asymmetry is visible.

### 2.5 The live smoke (`smoke --spend`, and `smoke --offline` against the scripted loopback)

Each check runs once, prints one row, and returns one of: **pass**, **fail** (Typeshift did not do what the guide
says), **inconclusive** (the model did not do what the prompt asked, such as calling no tool; retried once with a
blunter prompt first), **blocked** (the provider refuses a feature, such as `response_format: json_schema` with a 400;
the status is the evidence), **skipped** (the budget, or a dependency such as F1 not landed). Evidence is read from
library-observable state (entries, spans and their events, exceptions, counters, log lines a logger provider of the
tool keeps in memory), never from model text alone, and holds no secret. Every check runs on a fresh conversation id
(`WithConversationId(Guid.NewGuid())`), so its entries exist to be read.

| Check | Requests | Pass when |
|---|---|---|
| `probe` | 1 | A one-word run answers; the entry's `Model` is set; usage is reported (else noted: the budget then charges worst cases) |
| `run` | 1 | `RunAsync` answers; one `invoke_agent` and one `chat` span; span usage equals the response's |
| `stream` | 1 | `RunStreamingAsync` yields more than one update; `Response` equals the concatenated text; time to first update recorded |
| `structured-output` | 1 | `RunAsync<OrderSummary>` returns a populated `Result` (blocked on a 400 for `json_schema`) |
| `raw-path` | 1 | `CreateChatClientAsync()` then `GetResponseAsync` answers |
| `tool-call` | 2 | The entries hold a `FunctionCallContent` of `get_order_status` and its `FunctionResultContent`; the answer arrives in the second call |
| `approval` | 2 | The first run ends with a decision for the `RequiresApproval()` tool; `AnswerAsync` with approval runs the tool once and answers |
| `question` | 2 | `UseQuestions()`: the run ends with a `QuestionDecision`; answering it completes the run (inconclusive if the model never asks) |
| `resume` | 2 | A second run on the same conversation id sees the first (the number given in turn 1 appears in turn 2) and the entries count 2 runs |
| `compaction` | 2 | Over `WithMaxInputTokens`, an `IsSummary` entry exists, a `chat` span of the summary call, and the answering call's input tokens are below the threshold |
| `sub-agent` | 4 | Two `invoke_agent` spans, the sub-agent's under the caller's; the sub-agent's `chat` span names its own model; the caller's usage includes the sub-agent's |
| `handoff` | 3 | The last answer's entry names the billing agent; a second `invoke_agent` span inside the first |
| `connector` | 2 | Two runs with equal `ChatProvider` documents: the connector is called once; `typeshift.provider` is the document's `Name`; no span, log or exception text holds the placeholder key |
| `resolved-default-provider` | 2 | F1's resolver on the chain: an agent without `WithProvider` runs on the provider it resolves; changing what it resolves moves the next run (entry `Provider`/`Model`). Skipped until F1 lands |
| `fallback-unknown-model` | 2 | `WithModel("typeshift-no-such-model")` with `Handle(ModelFailure.Rejected).FallbackToModel(<model>)` at the call site and the documented `ClassifyModelFailure`: one `typeshift.model.fallback` event with failure `Rejected`; the entry's `Model` is the fallback; the status the provider used (400 or 404) is recorded |
| `timeout-fallback` | 1 live | Keyed `slow` = loopback `loopback-slow`, keyed `live`: `WithProvider("slow")` with `Handle(Timeout).FallbackTo("live", <model>).Timeout(10 s)`: a fallback event with failure `Timeout`, the entry's `Provider` is `live` |
| `timeout` | 2 | `ModelPolicy.None.Timeout(1 ms)`: the run throws `TimeoutException`, the conversation ends with an `ErrorContent` entry, then `RetryAsync` answers |
| `cancellation` | 1 | A stream cancelled after its first update throws `OperationCanceledException` (no retry event), and the next run on that conversation starts without waiting |
| `burst` | 4 | Four runs at once on four conversations all answer, each conversation ends with one `EndsRun` entry |

Not in the smoke: MCP (no server to call), AG-UI and the Agent Framework `AIAgent` (adapters over the same run, no new
external call), live updates (no external call), a provoked 429 (would mean hammering the key; the loopback covers it),
a 401 against the real host (the proxy replaces the key header on every request to that host, so a wrong key cannot be
sent; the loopback's `loopback-401` covers `Auth`).

**Does a passing smoke lift `[Experimental("TYPESHIFT001")]`?** Not on its own. The smoke shows the paths work
against one provider's errors and one SDK's exception type; the mark is about the API's shape, which one provider
does not test: `ClassifyModelFailure` is checked for `ClientResultException` only, and F1's runtime-resolved default
provider lands in the same milestone and may want a policy member (a fallback to the resolved default), which the mark
leaves room to shape. Lifting is additive at any time (removing `[Experimental]` breaks no caller; their pragma becomes
redundant), while keeping it costs users a pragma. **Default:** keep the mark for 1.0.0-beta.1; lift it in a later
beta once the smoke passed against two provider kinds (the user's and one of the other SDK's) with no API change after
F1. **Alternative:** lift in beta.1 when the whole smoke passes. Owner call 7.2; what lifting touches is slice F3.6.

### 2.6 Statistics

- **Warm-up:** loopback 100 runs per variant (tiering and caches; the generator tool and the budget tests warm up
  too); live 1 pair, which also opens the TLS connections through the proxy for both variants.
- **Interleaving:** pairs in ABBA blocks (A B, then B A), so drift (thermal, other tenants) hits both sides alike.
- **Repetitions, loopback:** blocks of 50 pairs until the 95% CI half-width of the median paired difference is at most
  3% of A's median or 20 µs, with at least 200 and at most 1,000 pairs. **Live:** fixed by the plan (10 pairs), and the
  CI is reported as it comes out.
- **Median, p95:** nearest rank on the sorted samples (p95 = `sorted[ceil(0.95 n) - 1]`).
- **CI of the median difference:** distribution-free, from order statistics of the paired differences `d` sorted:
  `k = floor((n - 1.96 * sqrt(n)) / 2)`, CI = `[d[k], d[n - 1 - k]]` (0-based). For n = 10, k = 1.
- **Stability (loopback only):** the medians of the three consecutive thirds of the samples must agree within 10%;
  otherwise the row is marked `unstable` (the machine was busy) and the run exits 1, so the builder reruns.
- **Per-run CPU and bytes:** deltas of `Environment.CpuUsage.TotalTime` and `GC.GetTotalAllocatedBytes(true)` around
  each run (all threads, the in-process server included, bounded by M0), medians. Gen counts from
  `GC.CollectionCount`.
- **Spans:** an `ActivityListener` on the sources `Typeshift`, `Typeshift.Performance.Raw` (the raw variant's
  `UseOpenTelemetry(sourceName: ...)`) and the tool's own `Typeshift.Performance` (whose `perf.run` activity wraps
  each run, so spans group by `TraceId`, also under concurrency), `AllDataAndRecorded`. Self time is computed for both
  variants the same way.
- **Process settings:** `ConcurrentGarbageCollection=false`, workstation GC, default tiering, as the generator tool.

### 2.7 Cost model and budget

Prices are unknown until the URL is. Per request `r`, with `in` the input tokens including `cached`, `out` the output
tokens including reasoning, and prices `P` in EUR per million tokens (`P_cached` defaults to `P_in`):

```text
cost_r  = ((in_r - cached_r) * P_in + cached_r * P_cached + out_r * P_out) / 1,000,000
worst_r = input estimate ceil(chars_r / 3) + 100, output cap of the request
plan    = sum over scenarios of requests * (worst input + output cap)
```

`chars_r` is the length of the messages' text plus each tool's JSON schema; three characters per token is
deliberately pessimistic (English runs near four).

Planned worst case (the builder replaces these estimates with the `dry-run` output once the tool exists):

| Command | Requests | Worst input tokens | Worst output tokens |
|---|---|---|---|
| `smoke` (2.5) | 36 | 21,100 | 3,700 |
| `measure live` (2.4) | 81 | 41,000 | 7,300 |
| Both | 117 | 62,100 | 11,000 |

What both cost at three price points: at 0.40/1.60 EUR per million (a "mini" model) about 0.04 EUR; at 2.50/10.00
about 0.27 EUR; at 5.00/25.00 about 0.58 EUR. 5 EUR holds at least eight full passes even at the highest, so the caps
exist to keep a reserve for the release-time smoke and to stop a runaway (a loop, a reasoning model), not because one
pass is expensive.

Caps, each read from an environment variable, the stricter one wins:

| Cap | Default | Variable |
|---|---|---|
| Output tokens per request (forced into `ChatOptions.MaxOutputTokens`) | per scenario, at most 512 | `TYPESHIFT_LIVE_MAX_OUTPUT_PER_REQUEST` |
| Requests in flight | 4 | `TYPESHIFT_LIVE_CONCURRENCY` |
| Requests per invocation | 300 | `TYPESHIFT_LIVE_MAX_REQUESTS` |
| Tokens per invocation | 150,000 input, 40,000 output | `TYPESHIFT_LIVE_MAX_INPUT_TOKENS`, `TYPESHIFT_LIVE_MAX_OUTPUT_TOKENS` |
| Tokens in the ledger, all invocations | 800,000 input, 200,000 output | `TYPESHIFT_LIVE_LIFETIME_INPUT_TOKENS`, `TYPESHIFT_LIVE_LIFETIME_OUTPUT_TOKENS` |
| EUR per invocation, when prices are set | 1.00 | `TYPESHIFT_LIVE_RUN_CAP_EUR` |
| EUR in the ledger, when prices are set | 4.00 (1 EUR of the 5 stays in reserve) | `TYPESHIFT_LIVE_BUDGET_EUR` |
| Wall time per live invocation | 15 minutes, `new CancellationTokenSource(span, time)` | none |

Prices: `TYPESHIFT_LIVE_PRICE_INPUT`, `TYPESHIFT_LIVE_PRICE_OUTPUT`, `TYPESHIFT_LIVE_PRICE_CACHED` (EUR per million,
invariant culture). Without them the caps are tokens alone, and every report says "prices unknown". The lifetime
token caps equal 4 EUR at 2.50/10.00 per million; for a pricier model the orchestrator sets the prices, so the EUR cap
applies. The prepaid 5 EUR is the provider's own hard stop behind all of this.

**Enforcement, `BudgetChatClient : DelegatingChatClient`**, the client registered for every live provider key, so it
sees every attempt Typeshift makes (retries, fallbacks, summaries, sub-agents) and every raw-variant call:

1. Clone the options and set `MaxOutputTokens = min(own ?? cap, cap)`.
2. Under one lock: if `spent + reserved + worst_r` would pass any cap, throw `BudgetExhaustedException` (the tool's
   own type) and send nothing. Otherwise add `worst_r` to `reserved`. Then wait on the in-flight semaphore.
3. After the response: settle with its `Usage` (`InputTokenCount`, `CachedInputTokenCount`, `OutputTokenCount`,
   `ReasoningTokenCount` counted inside output); streaming settles in `finally` from the last `UsageContent`.
   No usage, an exception, a timeout, a cancellation or a stream abandoned early: settle with the full reservation.
   The provider may bill a request it received before the client gave up, so the tool assumes it did.
4. Append to the ledger after each settle.

**Ledger**, `tools/Typeshift.Tools.Performance/ledger.json`, committed with the results (owner call 7.3), path
overridable with `TYPESHIFT_LIVE_LEDGER`. It holds no host, URL or key:

```json
{
  "entries": [
    {
      "at": "2026-12-16T10:00:00+00:00",
      "command": "smoke",
      "typeshift": "1.0.0-beta.1+0123abc",
      "api": "openai",
      "models": ["<model id>"],
      "requests": 36,
      "inputTokens": 18412,
      "cachedInputTokens": 0,
      "outputTokens": 2210,
      "chargedAtWorstCase": 2,
      "eur": 0.031
    }
  ]
}
```

The entry of the running invocation is rewritten after each settle (write a temporary file, then `File.Move` with
overwrite), so a crash keeps the count. A ledger that does not parse refuses every live command.

### 2.8 Where it lives

| Option | Verdict |
|---|---|
| A console app under `tools/`, outside the solution, like `Typeshift.Tools.Generators` | **Chosen.** Never in CI or a pull request (CI builds the solution and named samples only), still held to the code rules (`SourceConventionTests` read `tools/`, the build enforces style and RS0030), run by hand and by the release checklist |
| A test project whose live tests skip without a key | No: a test never skips (`AGENTS.md`, "Tests"; slopwatch SW001), and `dotnet test --solution` in CI would have to hold a key |
| A scenario of `samples/Typeshift.Samples.Docs` | No: CI runs every scenario on a canned client, and the sample's real-provider calls stay compile-only by design (`Program.cs:10-13`) |

### 2.9 Project layout

```text
tools/Typeshift.Tools.Performance/
  Typeshift.Tools.Performance.csproj   Exe, net11.0, imports ../../build/UseGenerator.props,
                                       FrameworkReference Microsoft.AspNetCore.App, PackageReference
                                       Microsoft.Extensions.AI.OpenAI and Anthropic, ConcurrentGarbageCollection false
  Program.cs                           the command switch and Usage(); the one TimeProvider.System, under
                                       #pragma warning disable RS0030 with its reason
  ledger.json                          the committed ledger (2.7)
  Configuration/LiveTarget.cs          reads and validates TYPESHIFT_LIVE_*; Describe() without the key
  Configuration/Caps.cs                caps and prices, invariant parsing
  Guards/HostGuard.cs                  DelegatingHandler: only the configured host (https) and 127.0.0.1
  Guards/Redaction.cs                  removes keys and auth headers from any text the tool prints or writes
  Budget/BudgetChatClient.cs           2.7 enforcement
  Budget/BudgetExhaustedException.cs
  Budget/Ledger.cs                     read, append, atomic write, totals
  Budget/Plan.cs                       a scenario's or check's planned requests, worst input and output cap
  Clients/ClientFactory.cs             loopback, openai and anthropic IChatClients with the guard, retries off
  Clients/LiveConnector.cs             IChatProviderConnector over ClientFactory (the connector and resolver checks)
  Loopback/LoopbackProvider.cs         2.2
  Loopback/LoopbackReplies.cs          pre-serialized replies and SSE chunks
  Measuring/Sampler.cs                 one run: wall, CPU, bytes, spans; ABBA pairs; repetitions
  Measuring/SpanClock.cs               the ActivityListener, spans grouped by TraceId
  Measuring/Statistics.cs              2.6
  Measuring/Report.cs                  the Markdown table to stdout, the JSON file
  Measuring/ResultJsonContext.cs       JsonSerializerContext for the result and ledger records
  Scenarios/*.cs                       M0 to M11 and L1 to L5, one file per scenario or pair of scenarios
  Smoke/SmokeCheck.cs, SmokeRunner.cs  the check record, verdicts, the evidence collector
  Smoke/*Checks.cs                     2.5, grouped: runs, tools, conversations, agents, providers
  Agents/*.cs, Toolsets/OrderToolset.cs  internal agents and the toolset the scenarios and checks use
  Checks/SelfCheck.cs                  the `check` command (section 4)
```

### 2.10 Commands, configuration, output

```text
dotnet run --project tools/Typeshift.Tools.Performance -c Release -- <command>

  measure [scenario]           Offline: every scenario (or one, M0..M11 by name) against the loopback provider
  measure --quick              Every scenario three times, no statistics: a smoke of the scenarios for `check`
  measure live --spend         The live subset (2.4) against TYPESHIFT_LIVE_ENDPOINT, within the caps
  smoke [check] --offline      Every check of 2.5 (or one, by name) against the scripted loopback; spends nothing
  smoke [check] --spend        Every check of 2.5 (or one) against the real provider
  dry-run smoke|measure live   The plan: requests, worst-case tokens and EUR, the ledger's balance; spends nothing
  check                        The tool's own guards and statistics, offline (section 4)
```

Exit codes: 0 done; 1 a check failed, a row is unstable or a scenario threw; 2 configuration missing or invalid, a
live command without `--spend` (it prints its plan first), a ledger that does not parse; 3 the budget stopped the run
(the partial report and the ledger are written).

Configuration (non-secret, passed on the command line or saved as environment variables of the cloud environment):

| Variable | Meaning |
|---|---|
| `TYPESHIFT_LIVE_ENDPOINT` | Base URL, `https://...`, such as `https://api.example.com/v1`. Required for live commands |
| `TYPESHIFT_LIVE_API` | `openai` (Chat Completions, default) or `anthropic` (Messages). Another shape the user names, such as the OpenAI Responses API or Azure OpenAI, is a branch of `ClientFactory` |
| `TYPESHIFT_LIVE_MODEL` | The cheap model every check uses. Required; the tool has no default model, so it never guesses one |
| `TYPESHIFT_LIVE_SUMMARY_MODEL` | Optional; the compaction check passes it through the agent's settings when set |
| `TYPESHIFT_LIVE_KEY_SOURCE` | `proxy` (default: the client sends the placeholder `proxy-injected`, the cloud proxy puts the saved key in) or `env` (reads `TYPESHIFT_LIVE_API_KEY`) |
| `TYPESHIFT_LIVE_API_KEY` | Only with `env`; passed to the SDK credential and nowhere else |
| Caps and prices | 2.7 |

Output: a Markdown section to stdout, headed with the Typeshift version (`AssemblyInformationalVersionAttribute` of
the `Typeshift` assembly, which carries the commit), .NET version, OS, core count, GC mode and the target (loopback
with its delay, or the API shape and model, never the URL). For A/B scenarios:

```text
| Scenario | Raw median | Typeshift median | Typeshift p95 | Added (95% CI) | Self time | CPU per run | Allocated per run |
|---|---|---|---|---|---|---|---|
```

Live and smoke add `Input tokens`, `Cached`, `Output tokens` columns, and the smoke prints
`| Check | Verdict | Evidence | Requests | Tokens |`. A JSON file with every sample's summary goes to
`artifacts/performance/<command>-<yyyyMMdd-HHmmss>.json` (time from the `TimeProvider`; `artifacts/` is ignored by
git), serialized through `ResultJsonContext`.

### 2.11 Safety, in code, failing closed

- **One host.** Every `HttpClient` the tool builds wraps `HostGuard`, which throws before sending unless the request's
  scheme is `https` and its host equals `TYPESHIFT_LIVE_ENDPOINT`'s, or its host is `127.0.0.1` (the loopback, whose
  handler sets `UseProxy = false`). The OpenAI client gets it through
  `OpenAIClientOptions.Transport = new HttpClientPipelineTransport(httpClient)`; the Anthropic client through its
  `HttpClient` property. The connector and the resolver checks build their clients through the same factory.
- **Explicit endpoint and key on every SDK client.** This container sets `ANTHROPIC_BASE_URL` for Claude Code itself,
  and the Anthropic client resolves its base URL and key from the environment when they are not set: `BaseUrl` and
  `ApiKey` are always set explicitly, and the guard refuses any other host regardless.
- **SDK retries off**: `RetryPolicy = new ClientRetryPolicy(maxRetries: 0)` for OpenAI, `MaxRetries = 0` for
  Anthropic, so no attempt bypasses the budget (the OpenAI client retries three times by default:
  `docs/guide/models.md:416-441`). At the end the guard's HTTP request count must equal the budget's request count,
  else the invocation reports a failure.
- **The key.** In `proxy` mode the tool never reads a key; the placeholder goes into the credential and the proxy
  replaces the header. In `env` mode the value goes only to the SDK credential. Nothing logs request headers; every
  exception the tool prints or writes is `type`, HTTP status and at most 300 characters of message through
  `Redaction`, which replaces the `env` key's value if known and any match of
  `(?i)(bearer|x-api-key|api-key)\s*[:=]?\s*\S+` and `sk-[A-Za-z0-9_-]{8,}`. `LiveTarget.Describe()` prints
  "key: injected by the proxy" or "key: TYPESHIFT_LIVE_API_KEY (set, hidden)".
- **Caps** (2.7), checked before each request; the ledger is the lifetime guard across sessions.
- **Fail closed:** missing or invalid configuration (not `https`, blank model, unknown API), a ledger that does not
  parse, a missing `--spend`, a cap reached, a guard refusal, a mismatch of request counts: each stops with exit 2 or
  3 before or instead of sending. A response without usage is charged at its worst case.
- **No secrets in output files:** the JSON results and the ledger hold no URL, host or key; the Markdown names the API
  shape and the model.

### 2.12 The credential flow, for the orchestrator

The builders have no `request_credential` and cannot show the user a form, so the orchestrator does this itself.

1. **First message of the first session, before any slice.** Send, then keep working without waiting:

   > For the live performance checks (item 3) I need, before the key: 1. the API's base URL (for example
   > `https://api.example.com/v1`); 2. its shape: OpenAI-compatible Chat Completions, Anthropic Messages, or
   > something else; 3. the model id to use, ideally the cheapest one with tool calls and JSON-schema output, and
   > not a reasoning model; 4. the price per million input and output tokens, if you know it. Please don't paste the
   > key here: once I know the host I'll open a secure form for it. I'm building the offline parts meanwhile.

2. **When the user answers.** Record host, shape, model and prices in the progress notes (none is secret). Then:
   - Host `api.anthropic.com` (Anthropic's own): a saved network secret is never added to requests to it, and it is
     in this container's `NO_PROXY`. Tell the user in a few lines that the only way is an environment variable of
     the cloud environment, `TYPESHIFT_LIVE_API_KEY`, which every session and command in that environment can read,
     that a new session picks it up, and let them decide. The tool then runs with `TYPESHIFT_LIVE_KEY_SOURCE=env`.
   - Any other host: call `get_environment`. The user asked to be prompted for this key, so no move is needed; when
     `is_default` is true, say in one line that the key will be saved on the Default environment. Then call
     `request_credential` with `host` = the URL's host, `display_name` "Typeshift live tests", and the header by
     shape: OpenAI-compatible, no `header_name` (Authorization: Bearer); an Anthropic-shaped host that is not
     Anthropic's, `header_name` `x-api-key`; Azure OpenAI, `header_name` `api-key`. Reason: "The live performance and
     smoke checks call this API; the proxy adds the key, the code sends a placeholder."
   - Offer once to save `TYPESHIFT_LIVE_ENDPOINT`, `_API`, `_MODEL` and the prices as environment variables of the
     environment (`update_environment`, one approval card), so a later session has them. If declined, keep passing
     them on the command line from the progress notes.
3. **After `saved`, a free probe** (listing models is not billed), run by the orchestrator or the next builder:
   `curl -s -o /dev/null -w '%{http_code}' -H 'Authorization: Bearer proxy-injected' <endpoint>/models`
   (Anthropic-shaped: `-H 'x-api-key: proxy-injected' -H 'anthropic-version: 2023-06-01'`). Never put a real key on a
   command line.
   - `200`: done; the live slices are unblocked.
   - `401`/`403`, or `request blocked: no rule allows host`: the proxy may not have picked the secret up yet; do other
     work for about a minute and probe once more.
   - Still `401`/`403` from the provider: tell the user the status and the header that was used, ask whether the API
     expects `Authorization: Bearer`, `x-api-key` or `api-key`, and on their answer call `request_credential` again
     with that header. Never echo a response body that could hold a key.
   - Still blocked by the proxy: the host was not allowed; say which host, and do not retry (`/root/.ccr/README.md`,
     "403 / 407 from the proxy").
   - TLS errors or a refused connection: the proxy supports HTTPS on port 443 only and no HTTP/2-only APIs; tell the
     user the URL cannot be reached from the cloud session and why.
   - `404` on `/models` alone: some APIs have no model list; probe with `smoke probe --spend` instead once F3.1 is
     built (one request, about 100 tokens).
4. **Until the probe passes**, F3.5 and F3.6 stay at the end of the milestone's sequence, after every offline slice.
   If the user never sends the details, the plan's final report lists them as "not run: no key".
5. **429 from the provider** during a live slice: a low-tier key; rerun with `TYPESHIFT_LIVE_CONCURRENCY=1`. The tool
   counts the failed request at its worst case and does not retry it itself.

### 2.13 Where the numbers are recorded

- `docs/contributing/status.md`, a new `## Measurements` section after "Known gaps" and before "Related": the offline
  table (M0 to M11), the machine, version and date, the command; a subsection "Against a real provider" with the date,
  version, API shape and model, the smoke's verdict per check in one line (n of m passed, the others with their
  reason), the live medians (time to first update, self time next to the loopback's, the token overhead per shape),
  the tokens spent and the ledger's balance. The generator table stays where it is, in "Known gaps".
- The guide (owner call 7.4; default): a section `## What a run costs` in `docs/guide/how-a-run-works.md` that states
  the facts a user acts on, in words: each tool's schema goes with every request (about N tokens for a tool of one
  parameter), `UseQuestions()` adds `ask_user` (about N tokens), a run's own time is below the provider's variation
  and Typeshift spends it in steps the page already names; it links `status.md#measurements` for the table, so the
  numbers live on one page.
- `docs/contributing/releasing.md` step 5: the run measurement next to the generator's, and the smoke when a key is
  at hand (section 5).

### 2.14 Public API

None. The tool is outside the package, and no library type or member changes in F3.1 to F3.5. Additive against
alpha.8 trivially: `PublicApi.verified.txt` and `GeneratedContract.verified.txt` do not change, the stamp stays 25,
`PackageValidationBaselineVersion` sees nothing. Lifting `TYPESHIFT001` (F3.6, owner call) removes attributes only:
`PublicApi.verified.txt` lists no attributes (`tests/Typeshift.Generators.Tests/Snapshots/PublicApi.verified.txt:545`
shows `ModelPolicy` without one), and code that disabled the warning keeps compiling. The F3.6 builder confirms with
`dotnet pack` that package validation accepts the removed attribute.

A live finding that is a library bug is fixed in a slice of its own, under the "Bug fix" row of `AGENTS.md`.

## 3. Behavior rules (of the tool)

Each is checked by `check` (section 4) or by `smoke --offline`.

1. A live command without `TYPESHIFT_LIVE_ENDPOINT` or `TYPESHIFT_LIVE_MODEL` exits 2 before any request, naming each
   missing variable: `Missing configuration: set TYPESHIFT_LIVE_ENDPOINT and TYPESHIFT_LIVE_MODEL. dry-run lists
   every variable.`
2. An endpoint that is not an absolute `https` URL exits 2: `TYPESHIFT_LIVE_ENDPOINT must be an https URL, such as
   https://api.example.com/v1.`
3. A live command without `--spend` prints its plan and exits 2: `This plan calls the provider {n} times and may use
   up to {in} input and {out} output tokens{ and {eur} EUR}. Pass --spend to run it.`
4. A request whose worst case would pass a cap is not sent: `The budget stops here: this request may use {worst}
   tokens, and {left} of the {scope} cap of {cap} are left.` (`{scope}` is `run` or `ledger`); exit 3.
5. A response without usage, an exception, a timeout, a cancellation and an abandoned stream are each charged at the
   request's reservation.
6. At most `TYPESHIFT_LIVE_CONCURRENCY` requests are in flight, and concurrent reservations never sum past a cap.
7. A request to any other host, or over `http` to a host other than `127.0.0.1`, fails before the network:
   `Refused a request to {host}: this run only calls {configured} and the loopback.`
8. The key never appears in stdout, stderr, the JSON results or the ledger.
9. The SDKs make one HTTP request per attempt; the guard's count equals the budget's at the end, else exit 1 with
   `{n} requests reached the network that the budget did not see.`
10. A ledger that does not parse refuses live commands: `The ledger at {path} cannot be read. Restore it from git
    before spending more.`
11. Every request carries `MaxOutputTokens` at most the scenario's cap.
12. A live invocation ends after 15 minutes of wall time (exit 1, the partial report and the ledger written).
13. Offline commands open no connection outside `127.0.0.1`.
14. A measured row whose thirds disagree by more than 10% is marked `unstable` and the command exits 1.

## 4. Tests

No test class in the suites: the tool sits outside the solution, and a live test would have to skip without a key,
which `AGENTS.md` forbids. The tool tests itself with `check`, offline, named like tests so a failure reads as a rule:

- `Given_A_Request_Over_The_Cap_It_Never_Reaches_The_Server` (caps of 1,000 input tokens, a request estimated at
  2,000; the loopback's request count stays 0)
- `Given_No_Usage_The_Request_Is_Charged_Its_Reservation` (`loopback-nousage`)
- `Given_A_Stream_Read_Halfway_It_Is_Charged_Its_Reservation`
- `Given_Concurrent_Requests_Their_Reservations_Stay_Within_The_Cap` (16 at once against a cap that fits 5; at most 5
  reach the loopback)
- `Given_Another_Host_The_Guard_Refuses_Before_Sending`
- `Given_Http_To_A_Remote_Host_The_Guard_Refuses_It`
- `Given_A_Key_In_An_Exception_Message_It_Is_Redacted` (a planted fake key, in the printed text and the JSON file)
- `Given_A_Server_Error_The_Sdk_Sends_One_Request` (the loopback answers 500 on every path for the test, retries
  off, both SDK factories)
- `Given_A_Ledger_It_Round_Trips` and `Given_A_Corrupt_Ledger_Live_Commands_Refuse`
- `Given_Missing_Configuration_Each_Variable_Is_Named`
- `Given_Known_Samples_Median_P95_And_Ci_Ranks_Match` (vectors for n = 10 and n = 300)
- `Given_The_Loopback_Each_Reply_Shape_Parses_In_The_OpenAI_Client` (text, tool call, stream with usage, 404)
- `Given_Each_Scenario_It_Runs_Three_Times_Without_Error` (`measure --quick`, after F3.2)
- `smoke --offline` passes every check (after F3.4)

The suites the slices must keep green: `Repository/SourceConventionTests` and `Repository/DecisionCitationTests`
(generator tests, they read `tools/`), and `npm run docs:check` for every Markdown change. A live finding that is a
library bug gets a regression test in `tests/Typeshift.Tests`, in the class of its subject (for example
`ModelPolicyRunTests`, `ChatResponsesTests`, `CompactionTests`), named for the rule it broke, with a scripted client
or a loopback-captured response that reproduces the provider's shape.

## 5. Docs, samples, changelog, decisions

- `docs/contributing/status.md`: `## Measurements` (2.13), written in F3.3 (offline) and extended in F3.5 (live).
- `docs/guide/how-a-run-works.md`: `## What a run costs` before `## Related` (owner call 7.4). F3.3 writes it without
  token counts, since the loopback's usage counts bytes, not tokens; F3.5 adds the token facts from L1. Its fact-map row (`AGENTS.md:168`, canonical page
  `guide/how-a-run-works.md`) gains "and what a run costs beside the model: the tokens Typeshift adds, its own time",
  with `contributing/status.md#measurements` under "Also mentioned in".
- `docs/contributing/releasing.md`, step 5: add
  `dotnet run --project tools/Typeshift.Tools.Performance -c Release -- measure`, "compare with
  [Status](./status.md#measurements) and update it when a number moved for a reason the changelog names", and "when
  the environment holds a key for a real provider, `smoke --spend` too; a release that lifts an `[Experimental]` mark
  needs a passing smoke". Kept inside step 5, so the step numbers `AGENTS.md` cites stay; its "Start here" row then
  reads "the generator's and the runs' measurements".
- `AGENTS.md`: a Layout row (`tools/Typeshift.Tools.Performance` | "A console app outside the solution, run by hand:
  what a run costs against a loopback provider (`measure`), and the same against a real provider within a token
  budget (`measure live`, `smoke`).") ; the clock sentence at `:307-308` becomes "Only an app names
  `TimeProvider.System`, which here means a sample, a demo or the performance tool, whose one use carries the
  pragma."; the "Change in the run pipeline" row (`:201`) adds "`measure` of `tools/Typeshift.Tools.Performance`,
  compared with `status.md#measurements`".
- `.claude/skills/add-runtime-feature/SKILL.md`: one line in its checklist for a change on a run's path: run the
  offline `measure` before and after.
- `CHANGELOG.md`: nothing for F3.1 to F3.5 ("A change of the docs, the tests or the repository's tooling alone gets
  none"). F3.6, if the owner lifts the mark, under `### Changed`: "The model policy is no longer experimental:
  `ModelPolicy`, `ModelFailure`, `WithModelPolicy`, `Agent.ModelPolicy`, `ModelFailure.FromStatus` and
  `TypeshiftOptions.ClassifyModelFailure` no longer report TYPESHIFT001, so the `#pragma warning disable
  TYPESHIFT001` or the `NoWarn` entry can go."
- Glossary: no new term (loopback and self time are contributor words, defined in status.md).
- Samples: none change. The smoke's connector and classification mirror the shapes the guide shows
  (`Hosting/Connectors.cs:8-33`, `Scenarios/Models.cs:97-106`), so a pass is evidence for those snippets; the tool
  does not link the sample's files, since it needs its guarded transport.
- Decision, numbered after the highest in force when F3.3 lands (D91 today; F1 and F2 may take the next ones):

  ```markdown
  ### D9x. A run's cost is measured against a loopback provider and checked against a real one {#d9x}

  - **Status:** proposed for 1.0.0-beta.1.
  - **Context:** a model call takes hundreds of milliseconds and varies by as much between two identical calls,
    while what Typeshift adds to a run is a fraction of a millisecond, so timing runs against a real provider
    measures the provider. The allocation budgets hold bytes on a scripted client and say nothing of time,
    streaming or load.
  - **Decision:** `tools/Typeshift.Tools.Performance`, a console app outside the solution and CI, measures runs
    against a loopback server that answers as an OpenAI-compatible provider with a fixed delay: Typeshift against
    the raw `IChatClient` on the same request, in interleaved pairs, as medians, p95 and a confidence interval of
    the difference, with CPU time, allocations and a run's self time, its time outside its model calls and tools.
    A real provider checks that the self time holds, measures the time to the first streamed update and the tokens
    Typeshift adds to a request, and runs a smoke of every call path a release uses. The tool reads its target from
    `TYPESHIFT_LIVE_*` variables, calls only that host, never reads a key a proxy injects, and stops before caps
    that a committed ledger carries across sessions. Its one use of the real clock is `TimeProvider.System` in
    `Program.cs`, under the pragma. The numbers go to Status.
  - **Alternatives:** a test project with live tests, which would skip without a key and need one in CI;
    BenchmarkDotNet, a package for micro-benchmarks with no place for an HTTP server, a budget or live pairs; the
    real provider as the instrument, whose variation hides the overhead and whose calls cost; a scripted
    `IChatClient` in process, which skips the SDK's serialization and the stream parsing an app pays for and which
    the allocation budgets already cover; the loopback in a child process, cleaner numbers but harder to script.
  - **Where:** `tools/Typeshift.Tools.Performance`, `docs/contributing/status.md#measurements`,
    `docs/contributing/releasing.md`.
  ```

  Its index row: `| D9x | [A run's cost is measured against a loopback provider and checked against a real one](#d9x) | Repository | In force |`.
  If F3.6 lifts the mark, D89's "Experimental" bullet (`decisions.md:879-882`) and D91's (`:2582-2583`) are edited in
  that slice to say the policy's mark came off, and when.

## 6. Slices

Order inside the milestone: F3.1 to F3.4 are offline and can run any time after the orchestrator's first message;
F3.4's `resolved-default-provider` check needs F1's resolver slice first (it is written as `skipped` until then, and
F3.5 rechecks). F3.5 and F3.6 wait for the key and go last.

### 6.1 F3.1: The tool: loopback provider, clients, guards, budget, ledger

- **Goal:** `tools/Typeshift.Tools.Performance` builds warning-free; `check` passes the guard and loopback checks;
  `dry-run smoke` prints a plan (with stub plans) from the environment; nothing measures yet.
- **Order:** csproj and `Program.cs` (command switch, `Usage()`, the one `TimeProvider.System` under its pragma) →
  `LiveTarget`, `Caps`, `Redaction` → `HostGuard`, `ClientFactory` (loopback, openai, anthropic; retries off,
  explicit endpoint and key) → `LoopbackProvider`, `LoopbackReplies` (JSON, SSE with usage, failure models, the
  enqueue FIFO, request counters) → `BudgetChatClient`, `BudgetExhaustedException`, `Ledger`, `Plan` →
  `ResultJsonContext` (ledger records) → `SelfCheck` with the checks of section 4 that need no scenario → `dry-run`.
- **Files (about 17):** the ones of 2.9 under `Configuration/`, `Guards/`, `Budget/`, `Clients/ClientFactory.cs`,
  `Loopback/`, `Checks/SelfCheck.cs`, `Measuring/ResultJsonContext.cs`, the csproj, `Program.cs`; and the comment at
  `Directory.Build.props:33-35`, which becomes "The generator's tool measures CPU time and the compiler's own count,
  which the clock rule leaves alone; the performance tool reads the real clock once, in `Program.cs`, under the
  pragma."
- **Tests:** `check` (section 4, all but the scenario and smoke ones); `dotnet test --project
  tests/Typeshift.Generators.Tests -c Release` for `SourceConventionTests` and `DecisionCitationTests`.
- **Done shows:** `dotnet build tools/Typeshift.Tools.Performance -c Release -warnaserror` clean; `check` exits 0;
  `dry-run smoke` without variables exits 2 naming them, with sample variables prints a plan; `grep -rn
  "Stopwatch\|UtcNow\|TimeProvider.System" tools/Typeshift.Tools.Performance` shows the one pragma'd use.
- **Tier:** strongest (concurrency in the reservations, secrets, fail-closed paths).
- **Look hardest at:** the reservation under a lock and its settle on every exit path, streaming included (a
  `finally` in an async iterator that the caller disposes early); `MaxOutputTokens` set on a clone, never on the
  caller's options; SDK retries off in both factories and the request-count comparison; `BaseUrl` and `ApiKey` set
  explicitly on the Anthropic client (the container's `ANTHROPIC_BASE_URL`); the guard on every `HttpClient`,
  `UseProxy = false` for the loopback; nothing prints a header or an unredacted message; the ledger written
  atomically; RS0030 and the style rules; 120 columns.

### 6.2 F3.2: Offline measurements

- **Goal:** `measure` runs M0 to M11 against the loopback, prints the Markdown table and writes the JSON file.
- **Order:** `Statistics` (with its `check` vectors) → `SpanClock` → `Sampler` (ABBA pairs, warm-up, repetitions,
  CPU, bytes, self time) → `Report` → `OrderToolset` and the agents → scenarios M0, M1, M3, M4 (the A/B core) → M2,
  M5, M6 → M7, M8 → M9 → M10, M11 → `measure --quick` in `check`.
- **Files (about 22):** `Measuring/Sampler.cs`, `SpanClock.cs`, `Statistics.cs`, `Report.cs`;
  `Toolsets/OrderToolset.cs`; `Agents/` (a plain agent, a tool agent, a caller and its sub-agent, triage and billing,
  a compacting agent); `Scenarios/` (one file per scenario or pair); `Checks/SelfCheck.cs`; `Program.cs`.
- **Tests:** `check` including `Given_Known_Samples_Median_P95_And_Ci_Ranks_Match` and
  `Given_Each_Scenario_It_Runs_Three_Times_Without_Error`; the generator tests' repository classes.
- **Done shows:** `measure` ends within 10 minutes on the 4-core machine with no `unstable` row, three runs in a row
  agree within 10% on every median (run them one after another, with no build or test running); the JSON file exists
  under `artifacts/performance/`.
- **Tier:** mid.
- **Look hardest at:** A and B send the same request (options from `ResolveOptionsAsync`, both with
  `UseOpenTelemetry`); spans grouped by `TraceId` under concurrency; bytes from `GetTotalAllocatedBytes(true)` and
  their per-run deltas; warm-up before every scenario; the concurrency scenario not limited by Kestrel's own limits
  or the 4 cores without saying so (report CPU utilisation); no real clock outside the one `TimeProvider`; numbers
  formatted invariantly.

### 6.3 F3.3: Record the offline numbers, document the tool

- **Goal:** the offline numbers in `status.md#measurements`, the release step, the `AGENTS.md` rows, the decision, and
  the guide section without token counts (owner call 7.4).
- **Order:** run `measure` three times and take the middle run → `status.md` → `releasing.md` → `AGENTS.md` →
  `decisions.md` (entry and index row) → `how-a-run-works.md` → the `add-runtime-feature` playbook line →
  `npm run docs:check`.
- **Files (about 7):** `docs/contributing/status.md`, `docs/contributing/releasing.md`, `AGENTS.md`,
  `docs/contributing/decisions.md`, `docs/guide/how-a-run-works.md`, `.claude/skills/add-runtime-feature/SKILL.md`.
- **Tests:** `npm run docs:check`; `DecisionCitationTests`.
- **Done shows:** the docs check green; the status table names version, date, machine and command; the guide section
  holds no number that status.md also holds.
- **Tier:** mid (with the `update-docs` playbook and `writing.md`).
- **Look hardest at:** one fact one page; the lead and every pitch line (the owner reads them first); no em dash, no
  trailing "say"; the decision's anchor and index row.

### 6.4 F3.4: The smoke, offline first

- **Goal:** every check of 2.5 implemented; `smoke --offline` passes all of them against the scripted loopback;
  `dry-run smoke` prints the real plan; `smoke --spend` is ready.
- **Order:** `SmokeCheck`, `SmokeRunner`, the evidence collector (span events, entries, counters, log lines kept in
  memory) → run checks
  (`probe`, `run`, `stream`, `structured-output`, `raw-path`) → tool checks (`tool-call`, `approval`, `question`) →
  conversation checks (`resume`, `compaction`) → agent checks (`sub-agent`, `handoff`) → provider checks
  (`connector`, `resolved-default-provider`, `fallback-unknown-model`, `timeout-fallback`, `timeout`,
  `cancellation`, `burst`) → `LiveConnector` → `Plan` numbers per check.
- **Files (about 14):** `Smoke/` (runner, record, five check files), `Clients/LiveConnector.cs`, agents the smoke adds
  (an approval agent, a structured-output agent, a questions agent), `Program.cs`, `Checks/SelfCheck.cs`.
- **Tests:** `smoke --offline` all pass; `check`.
- **Done shows:** `smoke --offline` prints every row as pass (the resolver check `skipped` if F1 has not landed);
  `dry-run smoke` stays within 2.7's plan or the builder updates 2.7's table in status.md's method note.
- **Tier:** mid; strongest when F1's resolver API is new to the builder.
- **Look hardest at:** each pass condition reads library state, not model text alone; `inconclusive` is used only for
  model behavior and retried once; the `timeout` and `cancellation` checks charge the worst case; the
  `timeout-fallback` check's two hosts both pass the guard and only the live one is billed; `ClassifyModelFailure`
  as the guide shows it (`ClientResultException` → `FromStatus`), plus the Anthropic SDK's exception type when the
  shape is `anthropic`; no placeholder or key in any evidence string.

### 6.5 F3.5: Live: probe, smoke, measure, record (waits for the key)

- **Goal:** the smoke and the live measurement run against the user's provider within budget; the results recorded;
  every failure triaged.
- **Pre:** 2.12 steps 1 to 3 done, the probe answered `200`. The orchestrator hands the builder the non-secret
  variables.
- **Order:** build → `check` → `dry-run smoke` and `dry-run measure live` (stop if the plan exceeds the caps or the
  ledger's balance) → `smoke --spend` → triage: a `fail` that is Typeshift's is reported to the orchestrator as a
  bug-fix slice (regression test offline first), `blocked` and `inconclusive` are noted with their evidence →
  `measure live --spend` → `status.md` "Against a real provider" → the guide section's token facts from L1 →
  commit `ledger.json` with them.
- **Files (about 3):** `docs/contributing/status.md`, `docs/guide/how-a-run-works.md`,
  `tools/Typeshift.Tools.Performance/ledger.json`.
- **Tests:** `npm run docs:check`; the tool's own exit codes.
- **Done shows:** the smoke's table with a verdict per check, the live table, the ledger's totals, and the spend so
  far against 5 EUR in the hand-back; no secret in the diff.
- **Tier:** strongest (it spends money and judges failures).
- **Look hardest at:** `git diff` holds no host, URL, key, `Bearer` value or `sk-` string; the ledger's totals match
  the tool's report; the live A/B difference is presented as within the provider's noise and the self time as the
  overhead; `inconclusive` and `blocked` are not passed off as passes.

### 6.6 F3.6: Lift TYPESHIFT001 (only if the owner says so, after F3.5)

- **Goal:** the model policy is stable API.
- **Order:** remove `[Experimental(...)]` at the nine sites of 1.3 and `ExperimentalIds` (`ModelFailure.cs:92-98`),
  the `.editorconfig:64-65` switch and its comment (`dotnet_diagnostic.TYPESHIFT001.severity = none`) → the
  `#pragma warning disable TYPESHIFT001` lines in tests, `DiagnosticSources.cs`, samples
  (`samples/Typeshift.Samples.Console/Program.cs`, the docs sample's four files; the demos have none) → the
  warning box `docs/guide/models.md:732-736` → D89 and D91 text → `CHANGELOG.md` → `dotnet pack` to confirm package
  validation → the demos built.
- **Files:** about 25 (the pragmas spread over tests); split in two by folder if it runs over.
- **Tests:** the whole suite three times; `PublicApiSurfaceTests` unchanged; docs check; demos build.
- **Tier:** strongest (public API).
- **Look hardest at:** no pragma left that disables nothing, no `TYPESHIFT001` left in docs, package validation green.

## 7. Owner calls

1. **The provider's details** (URL, shape, model ids, prices). Not a choice but an input, asked in the orchestrator's
   first message (2.12). Without it, F3.5 and F3.6 are reported as not run.
2. **Lifting `[Experimental("TYPESHIFT001")]`.** Default: keep it for 1.0.0-beta.1 and lift in a later beta after the
   smoke passed against two provider kinds and F1 needed no policy change (2.5). Alternative: lift in beta.1 once the
   smoke passes against the user's provider (F3.6 runs then).
3. **Commit the ledger.** Default: yes, `tools/Typeshift.Tools.Performance/ledger.json`, holding dates, version, API
   shape, model ids and token counts, no host or key, because a cloud container keeps nothing between sessions and the
   ledger is the only guard of the 5 EUR across them. Alternative: keep it under `artifacts/` and rely on the
   provider's dashboard.
4. **Where users read the numbers.** Default: status.md holds the tables; the guide's `## What a run costs` in
   `how-a-run-works.md` states the token facts and the overhead in words and links status. Alternative: a full
   performance page in the guide (a new page needs a fact-map row and the owner's review), or status.md alone. If F2
   creates a technical page for providers, the section may move there; F2's plan decides.
5. **Naming the provider in published numbers.** Default: the API shape and the model id, never the URL. Alternative:
   name the vendor too, or neither.
6. **Spend split.** Default: caps of 4 EUR over the ledger and 1 EUR per invocation, so at least 1 EUR stays for the
   release-time smoke. Alternative: spend freely for more live pairs (n = 30 instead of 10).
7. **The smoke in the release checklist.** Default: "when a key is at hand", required only before lifting an
   `[Experimental]` mark. Alternative: required for every release, which needs a key the owner keeps funded.
8. **A key for Anthropic's own API.** If the URL is `api.anthropic.com`, the key can only be an environment variable
   that every session of that environment can read; the user decides (2.12 step 2).

Decided here without asking: the tool's place and name; the loopback as the main instrument and in process; the
statistics; the caps' defaults; `openai` and `anthropic` as the shapes until the user names another; the smoke's
checks and verdicts; no tests in the suites for the tool; no changelog line for tooling.

## 8. Risks

| Risk | Guard |
|---|---|
| The provider lacks a feature (`json_schema`, parallel tool calls, usage in streams) | The check reports `blocked` with the status; a stream without usage is charged at worst case; the record says which |
| A reasoning model spends the output cap on reasoning and answers empty | The first message asks for a non-reasoning model; `probe` reports reasoning tokens; such checks read `inconclusive`, not `pass` |
| The proxy: HTTPS on 443 only, no HTTP/2-only APIs, 429 on many connections, its own latency | The free probe first; at most 4 requests in flight; live numbers say they were measured through the proxy, symmetric for A and B |
| The proxy's CA | `SSL_CERT_FILE` points at `/root/.ccr/ca-bundle.crt` and the system store is set up; the probe shows a TLS failure before any spend |
| The Anthropic client reads `ANTHROPIC_BASE_URL`, which this container sets for Claude Code | `BaseUrl` and `ApiKey` always explicit; the guard refuses any other host |
| SDK retries spend unseen tokens | Retries off in both factories; the guard's count must equal the budget's |
| A cancelled or timed-out request is billed anyway | Charged at its reservation |
| Token estimates or prices are off (tokenizer, minimum charges, VAT) | Pessimistic estimate (3 characters per token), a 1 EUR reserve, the provider's own balance as the final word, asked of the user after F3.5 |
| The shared 4-core machine adds noise | Interleaved pairs, medians, CPU and bytes beside time, the `unstable` flag, three runs; no build or test while measuring |
| The in-process server shares the process's CPU and heap | Differences B minus A cancel it; the HTTP floor row (M0) bounds it |
| The tool rots outside CI | The style and convention tests read it; the release step runs it; a change on a run's path runs `measure` (the playbook line) |
| Model behavior varies between calls | Pass conditions read entries, spans and exceptions; one retry with a blunter prompt; `inconclusive` kept apart from `fail` |
| F1 changes or slips | The resolver check is written against F1's plan and reads `skipped` until F1 lands; F3.5 reruns it |
| A secret in a committed file | The key is never read in proxy mode; outputs hold no URL; F3.5's reviewer greps the diff |
| A live bug found late in the milestone | It becomes its own bug-fix slice with an offline regression test, ahead of the release; the smoke reruns after it |
