# Plan: Typeshift against plain Microsoft.Extensions.AI (phase 7)

Rulings on this plan's owner calls are in `plans/perf-compare/decisions.md`; they win over the text below. The tool
this plan extends was designed in `plans/live-provider/plan.md` (cited "LP §x") and ruled in
`plans/live-provider/decisions.md` (cited "LP ruling n"). Line numbers are at the commit this plan was written on;
find a member by its text when they moved.

> "Performance tests should be plain M.E.AI vs Typeshift and can use much more tokens then you'd expect. Note that the
> performance tests should be documented in the repository and be made available in the docs as well."
> (`plans/request.md`, the owner, 2026-12-17, with prices per million tokens in EUR: `qwen/qwen4-35b-a3b` input
> 0.066, cached input 0.012, output 0.396; `z-ai/glm-5.3-flash` input 0.12, cached input 0.03, output 0.48.)

Outcome in one paragraph: every scenario of `tools/Typeshift.Tools.Performance` that has an honest plain counterpart
compares **A, the same work written by hand with Microsoft.Extensions.AI** (a `FunctionInvokingChatClient` over the
same `IChatClient`, `AIFunctionFactory` tools over the same static methods, the same instructions and messages)
with **B, a run through Typeshift**, offline against the loopback and live against both models, and reports per pair
the time, CPU, allocations, request bytes, tokens (input, cached, output), EUR at each model's own prices with cached
input priced as such, and whether A and B did the same thing. The library, its public API and the generator stay
untouched. A new guide page, `docs/guide/performance.md`, is the canonical home of the measured comparison and of how
to reproduce it; `how-a-run-works.md` keeps its facts and links there. The live slice spends within 5 EUR per
invocation and 20 EUR for the phase, enforced by the tool's EUR caps now that prices are known.

## 1. What the tool does today (evidence)

**Answer: no.** `measure` and `measure live` compare Typeshift with a *Typeshift-shaped* raw pipeline, not with plain
Microsoft.Extensions.AI, and only for some scenarios. The cost column ignores the second model, and live token rows
compare against a request with no tools.

| Fact | Evidence |
|---|---|
| A is built from Typeshift's own resolved options: instructions, tool declarations and schemas come from `host.ResolveOptionsAsync()`, cloned | `Scenarios/Rig.cs:61-77` |
| A's tools are Typeshift's `AIFunction` declarations wrapped in a `DelegatingAIFunction`, not `AIFunctionFactory.Create` (LP §2.1 said `AIFunctionFactory.Create`; the code does not) | `Scenarios/Rig.cs:86-106` |
| A names every answer's author as Typeshift does (`AuthorNamed`), so the bodies match byte for byte | `Scenarios/Rig.cs:109-123`; `Checks/MeasureChecks.cs:323` (`Given_A_And_B_The_Request_Bodies_Are_The_Same`) |
| A/B pairs exist for M1, M3, M4, M5, M9 (offline) and L2, L3, L4 (live) | `RunScenarios.cs:16-18`, `StreamingScenario.cs:18-23`, `ToolScenario.cs:36-42`, `HistoryScenario.cs:31-50`, `ConcurrencyScenario.cs:38-42`; `Live/LiveMeasureCommand.cs:219-254` |
| No plain side: M2 (B against B without a conversation), M6 (two Typeshift variants), M7, M8, M10, M11 (single variant), L1 (Typeshift against a request by hand *without tools*), L5 (Typeshift only); no structured-output timing row at all | `RunScenarios.cs:20-30`, `CompactionScenario.cs:24-47`, `AgentScenarios.cs:11-37`, `PolicyScenarios.cs:14-99`; `LiveMeasureCommand.cs:161-202` |
| L1's "Added" column counts the tools' own schemas as Typeshift's addition (713 tokens for three tools), which a plain app pays too | `LiveMeasureCommand.cs:163-187`; `docs/contributing/status.md` "Against a real provider" |
| `measure live` measures one model, `TYPESHIFT_LIVE_MODEL`; `_MODEL_2` serves only the smoke's fallback check | `LiveMeasureCommand.cs:58`; `Smoke/ProviderChecks.cs:51` |
| Cached input: the budget reads `UsageDetails.CachedInputTokenCount` and prices it with `TYPESHIFT_LIVE_PRICE_CACHED` | `Budget/BudgetAccount.cs:95-108`; `Configuration/Caps.cs:69-92` |
| But one price set only, for every model; worst cases priced with 0 cached; no per-row token or EUR column (`Report` prints none); `UsageTap` does not see streams | `Caps.cs:69-84`; `Budget/Plan.cs:32-42`; `Measuring/Report.cs`; `Live/UsageTap.cs:8-21` |
| The loopback never reports cached tokens, so nothing offline proves the cached path | `Loopback/*.cs` (no `prompt_tokens_details`) |
| Every ledger entry so far has `cachedInputTokens: 0` and `eur: null` (4 invocations, 248 requests, 53,589 in, 21,381 out) | `tools/Typeshift.Tools.Performance/ledger.json` |
| The EUR caps are compiled defaults of 1 EUR per run and 4 EUR in the ledger, and a variable can only lower them; the token caps (150k/40k per run, 800k/200k lifetime) would stop a 5 EUR run long before its EUR | `Caps.cs:6-16`, `:33-34`, `:48-55` |
| Wall time per live invocation is 15 minutes; live pairs are 1 warm-up and 10 (5 for tools) | `LiveMeasureCommand.cs:31-34` |

## 2. What the numbers must mean

- **A** is the work as an app writes it with Microsoft.Extensions.AI alone (§4): `new ChatClientBuilder(client)
  .UseFunctionInvocation().UseOpenTelemetry(sourceName: SpanClock.RawSource).Build()`, `ChatOptions` with
  `Instructions` (where Typeshift also puts them, `src/Typeshift/Hosting/AgentHost.cs:1356`), the same `ModelId`, and
  `AIFunctionFactory.Create` over the same static methods with the same names and descriptions. No Typeshift type is
  on A's path; A never calls `ResolveOptionsAsync`.
- **B** is the same work through an `AgentHost<TAgent>`.
- **Same client, same messages.** A and B share the one `IChatClient` the rig builds (loopback offline; offline the
  same `ClientFactory` client, live the `BudgetChatClient` over the OpenAI client), the same user messages and, for
  history rows, the same seeded messages (`Seeds.Messages(n)` for A, `Seeds.StoreAsync` for B).
- **What may differ is only Typeshift's work**: the bytes and tokens it adds to a request (tool schema details, author
  names, anything else), its time, CPU and allocations, and nothing about the outcome. The tool reports the
  difference, it never hides it: request bytes A/B per run offline, input tokens A/B live.
- **Outcome parity** per pair: the same number of model calls, the same tool calls by name and count, a non-empty
  answer, and for structured output a parsed result. Offline (deterministic loopback) a pair that differs fails the
  row and the command exits 1. Live, the row reports "n of m pairs agree" and a model that answered differently is
  model variance, not a failure; a row under 80% agreement is marked `diverged` and its time and token figures are
  read only with that flag.
- **Self time** stays as LP §2.1 defines it, for both variants from their spans.
- The old Typeshift-shaped raw pipeline is removed (ruling 3): the claim "the same bytes" becomes the reported list
  of differences (§10, check C1).

## 3. Scenarios

Ids stay those of `measure` so that offline and live rows line up; new ones continue the numbering. "Plain" is A of
§4; "-" means no honest plain counterpart, and the row stays single-variant and is labelled "Typeshift only".

| Id | Scenario | A (plain M.E.AI) | B (Typeshift) | Offline | Live (each model) |
|---|---|---|---|---|---|
| M0 | HTTP floor | raw `HttpClient` POST | - | yes | no |
| M1 | Single turn, no tools | `GetResponseAsync([user], options)` | `RunAsync(prompt)` | yes | 3 warm-up + 60 pairs |
| M2 | Single turn kept in a conversation | the app appends to a `List<ChatMessage>` it keeps | `WithConversationId(new).RunAsync` | yes | no (M5 at length 0 covers it) |
| M3 | Streaming | `GetStreamingResponseAsync`, first text update and whole stream | `RunStreamingAsync` | yes | 3 + 60 pairs |
| M4 | Tool loop, 1, 4 and 8 rounds | FICC over `AIFunctionFactory` tools | toolset tools | yes (loopback `ToolRounds`) | 1 round: 2 + 40 pairs; 8 rounds: 2 + 20 pairs over `ChainToolset` (§4) |
| M5 | Long conversation of 0, 100, 400, 1,600 entries | the app sends the seeded history plus the question | the same history stored, then `WithConversationId(id).RunAsync` | yes | 100, 400, 1,600 entries (about 4.5k, 18k, 72k input tokens): 2 + 20 pairs each |
| M6 | Compaction | `ReducingChatClient` with M.E.AI's `SummarizingChatReducer` over the same history | the compacting agent (`WithMaxInputTokens`, summary) | yes | 400 entries: 2 + 15 pairs |
| M7 | Sub-agent | an `AIFunctionFactory.Create` lambda that runs a second plain pipeline with the sub-agent's instructions | `UseAgent<OrderAgent>()` | yes | 2 + 30 pairs |
| M8 | Handoff | - (ruling 4) | `UseHandoff<BillingAgent>()` | yes | no |
| M9 | Concurrent runs | plain at c = 1 to 256 | same | yes | no |
| M10 | Model policy paths | - (M.E.AI has no fallback or typed timeout) | as today | yes | no |
| M11 | Cancellation of a stream | cancel the plain stream after its first update | as today | yes | no |
| M12 | Structured output | `GetResponseAsync<OrderSummary>(messages, options)` | `RunAsync<OrderSummary>` | yes | 3 + 40 pairs |
| T1 | First-request tokens per shape | the plain request with the same tools (none, three tools, a sub-agent tool, structured output) | the agent's first request; plus `UseQuestions()`, which has no plain counterpart | no | 1 request per shape and variant, about 12 |

Live leaves out what only measures the provider or the proxy (M2, M8 to M11, as LP §2.4 argued), and runs the
loopback twin of each live row for free, as `measure live` does today. The old L1 to L5 are replaced by these rows;
L5's "with and without compaction" is M6 live.

## 4. How each plain side is written

All in the tool, under `Plain/` (new folder, namespace `Typeshift.Tools.Performance.Plain`), one file per concern,
each as an app would write it. No Typeshift type is referenced from `Plain/` except the shared static methods of the
toolsets and the instruction constants (a convention self-check asserts it, check C7).

- **`PlainPipeline`** (replaces `RawPipeline` and `Rig.RawAsync`): the builder chain of §2; `AskAsync`,
  `StreamAsync`, `AskAsync<T>`, and `ConverseAsync(List<ChatMessage>)` that appends the answer as an app does
  (`messages.AddMessages(response)`).
- **`PlainTools`**: `AIFunctionFactory.Create(([Description("The id of the order.")] string orderId) =>
  OrderToolset.GetOrderStatus(orderId), name: OrderToolset.ToolNames.GetOrderStatus, description: "Gets the status of
  an order.")` and the same for each tool; the description strings are the methods' XML summaries. Check C1 asserts
  names and descriptions equal Typeshift's declarations and prints any schema difference. Adding `[Description]` to
  the toolset's own methods is not allowed (it may change Typeshift's schema).
- **`ChainToolset`** (new toolset, for M4 at 8 rounds live): one tool `get_order(orderId)` whose result names the next
  order to look up until the eighth (`"Order A-1003 has shipped. Look up A-1004 next."`), so a real model makes eight
  sequential rounds both ways. Its plain twin goes through `PlainTools`.
- **Sub-agent (M7)**: `AIFunctionFactory.Create(async (string request, CancellationToken ct) =>
  (await sub.GetResponseAsync([new(ChatRole.User, request)], subOptions, ct)).Text, name: <the tool name Typeshift
  gives `OrderAgent`>, description: <its description>)`, where `sub` is a second plain pipeline over the same client.
- **Compaction (M6)**: `.UseChatReducer(new SummarizingChatReducer(client, targetCount, threshold))` (or the
  `ReducingChatClient` constructor, whichever 10.11.1 offers) configured so that it summarizes the same seeded history
  once; the row says "different algorithms, same job" and compares total tokens, the summary call and the answer.
  Should the type be `[Experimental]`, a pragma with its reason. If 10.11.1 cannot be made to summarize a history of
  this shape in one call, the row stays Typeshift-only with that reason (ruling 5).
- **History (M2, M5)**: A holds `List<ChatMessage>` built from `Seeds.Messages(n)`; B stores `Seeds.StoreAsync` of the
  same n. Each pair prepares both fresh (untimed `Prepare`), so neither grows across samples.
- **Structured output (M12)**: `ChatClientStructuredOutputExtensions.GetResponseAsync<OrderSummary>` with the same
  options; parity requires `Result` parsed on both.
- **Cancellation (M11)**: A cancels `GetStreamingResponseAsync` after the first update; same metric as B (time from
  `Cancel()` to the exception).

## 5. Repetitions and statistics

- **Offline:** unchanged from LP §2.6 (`Effort.Full`, ABBA, CI of the median difference by order statistics, the
  stability rule and exit 1 on `unstable`). New per-sample fields: request bytes (the loopback's byte counter read
  before and after each sample, valid because samples run one at a time; not for M9), model calls, tool calls, and the
  parity outcome.
- **Live:** ABBA pairs after the warm-up pairs of §3, sequential (one run in flight), each pair's user message ending
  with the same nonce so both variants' prefixes stay cacheable. Per row and variant: median and p95 of wall time,
  self time, time to first update (M3); the median paired difference with its 95% CI by order statistics (n = 60:
  k = 22; n = 40: k = 13; n = 20: k = 5; n = 15: k = 3); input, cached and output tokens per run (median and the
  interquartile range); EUR per 1,000 runs (§6); parity "n of m". Output tokens of a reasoning model vary from call
  to call far more than anything Typeshift changes, so the report splits **Typeshift's own cost**, the input-token
  difference B - A priced (deterministic up to caching), from the **model's**, the output tokens, with its CI.
- **Two invocations per model**, one after the other, are the default (ruling 6); the page shows the first and says
  whether the second agreed within its CI. A third runs only if they disagree and the budget allows.
- No stability rule live: the provider varies by more than any threshold would allow; the CI is reported as it
  comes out (LP §2.6).
- The `Statistics` code that computes k, medians and percentiles is shared with offline and gets checks for the new
  n values (check C4).

## 6. Cost with cached input

- **Per model prices.** `TYPESHIFT_LIVE_PRICE_INPUT`, `_OUTPUT`, `_CACHED` price `TYPESHIFT_LIVE_MODEL`;
  `TYPESHIFT_LIVE_PRICE_INPUT_2`, `_OUTPUT_2`, `_CACHED_2` price `TYPESHIFT_LIVE_MODEL_2`. `Prices` becomes a map by
  model id. The budget prices each request by the model it names (`options.ModelId`, else the client's default
  model); a request naming a model without a price is refused before sending (fail closed, ruling 2). A worst case is
  priced at the selected model's input price with 0 cached.
- **Formula** (unchanged, LP §2.7): `((in - cached) * P_in + cached * P_cached + out * P_out) / 1,000,000`, reasoning
  tokens inside `out`.
- **Reading cached tokens.** The loopback learns to send `usage.prompt_tokens_details.cached_tokens` (a reply option,
  and a model `loopback-cached` that reports half the prompt as cached), and a check proves the OpenAI adapter maps it
  to `UsageDetails.CachedInputTokenCount` and the budget, the per-sample columns and the ledger price it at
  `P_cached` (checks C2, C3). If live runs still report 0 cached on the 18k and 72k rows, the page says the provider
  reported no cached tokens and the EUR are at the full input price.
- **Per-sample usage.** `UsageTap` records usage for streams too (the last `UsageContent`) and attributes it to the
  current `perf.run` activity's trace id, so each sample carries its own input, cached and output tokens, as
  `SpanClock` already groups spans by trace.
- **The ledger** entry of an invocation names the one model it measured (`models: [<id>]`) and carries `eur` priced
  per request. Entries written before prices (`eur: null`, both ids listed) are priced at the dearer model's prices
  when totals are read, so the balance errs high.
- **Report columns live:** `Input A / B`, `Cached A / B`, `Output A / B` (medians per run), `EUR per 1,000 runs A / B`,
  `Typeshift's input cost per 1,000 runs` (B - A input priced), `Parity`.

## 7. Budget and caps

The owner's budget (ruling 1): **20 EUR for phase 7, 5 EUR per invocation**, both enforced by the EUR caps.

| Cap | Today | Phase 7 default | Variable (lowers only) |
|---|---|---|---|
| EUR per invocation | 1.00 | **5.00** | `TYPESHIFT_LIVE_RUN_CAP_EUR` |
| EUR in the ledger, all invocations | 4.00 | **21.00**: 20 for phase 7, about 0.02 already spent, the rest kept for the release-time smoke | `TYPESHIFT_LIVE_BUDGET_EUR` |
| Input / output tokens per invocation | 150,000 / 40,000 | 40,000,000 / 4,000,000 (a runaway guard; the EUR cap binds first) | as today |
| Input / output tokens in the ledger | 800,000 / 200,000 | 200,000,000 / 20,000,000 | as today |
| Requests per invocation | 300 | 5,000 | as today |
| Output tokens per request | 512 (384 in `measure live`) | 512 for every live row | as today |
| Requests in flight | 4 | 4 (live pairs run one at a time anyway) | as today |
| Wall time per invocation | 15 min | 120 min | none |
| Prices for `--spend` | optional | **required** for the selected model, else exit 2 | §6 |

**What the money buys** (uncached, per million at the owner's prices): 5 EUR is 75.8 million input or 12.6 million
output tokens on `qwen/qwen4-35b-a3b`, 41.7 million input or 10.4 million output on `z-ai/glm-5.3-flash`; 20 EUR four
times that. With 60% of the long-history input cached, qwen's input costs about 0.034 EUR per million on average.

**What a planned invocation uses** (§3 sizes, the builder replaces these with `dry-run`'s numbers):

| Per invocation | Requests | Input tokens | Output tokens | EUR qwen | EUR glm |
|---|---|---|---|---|---|
| Expected, nothing cached | about 1,300 | about 5.8 million (4.2 of them M5, 0.8 M6) | about 0.35 million | 0.52 | 0.86 |
| Worst case the budget reserves (3 characters per token, every output at its cap) | about 1,300 | about 8 million | about 0.67 million | 0.79 | 1.28 |

Two invocations per model reserve at most 4.2 EUR and are expected near 2.8 EUR, plus about 0.02 EUR for one smoke;
the rest of the 20 EUR covers reruns, a third invocation per model, or larger rows if the owner asks (ruling 6). A
`dry-run` whose worst case passes 5 EUR, or the ledger's remaining balance, stops the slice before any spend.

## 8. Safety and caps (unchanged unless named)

- LP §2.11 holds: one host, the guard, explicit endpoint and key, SDK retries off, redaction, fail closed, no URL,
  host or key in any output file, and the endpoint read only from `TYPESHIFT_LIVE_ENDPOINT`.
- New: `--spend` without prices for the selected model exits 2; a request to an unpriced model is refused before the
  guard; `measure live --spend --model 2` is the only way to pick the second model (no free-form model argument).
- The live slice runs `check` five times (LP ruling 48), `dry-run measure live` and `dry-run measure live --model 2`,
  then each `--spend` in the background (`run_in_background`, followed with Monitor), since a foreground command stops
  at 10 minutes and an invocation runs up to 120.
- The ledger is committed alone after every `--spend` invocation, before anything else (LP ruling 11).
- Before every commit: the host grep of `plans/RESUME.md` step 5, over `plans tools docs src samples` and the tool's
  printed output saved to `artifacts/` (which is ignored, but is read for the record).
- The model's context window: the builder reads the free model list once (`GET <endpoint>/models` through the
  proxy, printing only the two entries' context lengths, never the URL) and lowers the largest M5 length to fit,
  keeping 8k tokens of room.

## 9. Docs

- **New page `docs/guide/performance.md`**, from `docs/contributing/templates/concept.md`, title "Performance",
  in the sidebar's Concepts group after "How a run works" (ruling 9), canonical for the measured comparison and how to
  reproduce it. Sections, one idea each:
  1. Lead (answers first): what a run through Typeshift adds to the same call written with Microsoft.Extensions.AI,
     in time and in tokens, in two sentences with the headline numbers, and that the numbers are dated and drift.
  2. `## What is compared`: A and B in words (§2), outcome parity, what "self time" is, a link to the tool's folder
     on GitHub. No C# on the page (writing.md bans hand-written C#; the tool's code is linked, not shown).
  3. `## On a loopback provider`: the comparison table (row, B - A median [95% CI], self time A / B, bytes A / B,
     request bytes A / B, parity), the machine, version, commit, .NET, date, and that a shared VM flags rows
     `unstable`; the concurrency table; one bullet per row that needs reading help.
  4. `## Against a real provider`: per model, the date, version, API shape, model id and prices used; tokens and EUR
     per 1,000 runs A / B, Typeshift's input cost per 1,000 runs, self time A / B, B - A wall time with CI, time to
     first update, parity; T1's token table; whether the second invocation agreed.
  5. `## Features without a counterpart`: handoff, the model policy, cancellation's claim release, approvals and
     `ask_user`, with their Typeshift-only rows and why no plain row exists.
  6. `## Measure it yourself`: the commands (`check`, `measure`, `measure <id>`, `dry-run measure live [--model 2]`,
     `measure live --spend [--model 2]`), the variables by name, the caps and the ledger, exit codes; never a URL.
  7. `## Why the numbers drift`: machine, load, provider, model, prices and the library change; read B - A within one
     run; the page states machine, version, model and date for that reason.
  8. `## Related`: How a run works, Observability, Models and providers, and Status.
- **`how-a-run-works.md#what-a-run-costs`** keeps its facts in words and drops its numbers ("about 700 input
  tokens", "550", "470"), linking the performance page for them; it says that tool schemas cost a plain app the same,
  and what Typeshift itself adds (its tool schema details, `ask_user`, a sub-agent's tool).
- **`contributing/status.md#measurements`** keeps the smoke's verdicts, the ledger's balance and the "Known gaps" link
  for M5; the comparison tables and "How to read the numbers" move to the performance page (ruling 7), with one line
  linking there. The generator's table stays in "Known gaps".
- **`contributing/decisions.md` D93** is edited in the same commit (ruling 10): A is plain Microsoft.Extensions.AI as
  an app writes it; the numbers live on the guide page; live caps are EUR per model; its "Where" adds
  `docs/guide/performance.md`.
- **`contributing/releasing.md` step 5** compares `measure` with the performance page, and a live rerun before a
  release is optional within the ledger.
- **`AGENTS.md`** (the owner allowed edits): a fact-map row "The measured comparison of a run through Typeshift with
  the same work written with plain Microsoft.Extensions.AI: time, allocations, request bytes, tokens and EUR per model,
  the machine, version, model and date, and how to reproduce it | `guide/performance.md` |
  `how-a-run-works.md#what-a-run-costs` (the facts, a link for the numbers), `contributing/status.md#measurements`
  (a link)"; the how-a-run-works row's "(the table of numbers)" points at `guide/performance.md`; the change-table row
  "Change in the run pipeline" compares `measure` with `guide/performance.md`; the Layout row of the tool names the
  plain comparison and `--model 2`.
- No `CHANGELOG.md` line: tooling and docs only. No sample region: the page shows no C#.
- Every page change runs `npm run docs:check`; the lead and every pitch line are reread before hand-back.

## 10. Tests (the tool's `check`, offline)

The tool has no xUnit project (D93); its self-checks in `Checks/` are the tests and run in `check.sh full`. New and
changed checks, each named `Given_<state>_<outcome>` like the existing ones:

| # | Check | Proves |
|---|---|---|
| C1 | `Given_Plain_And_Typeshift_The_Requests_Differ_Only_By_What_Typeshift_Adds` (replaces `Given_A_And_B_The_Request_Bodies_Are_The_Same`) | For M1, M4 (first and last request of 4 rounds), M5 at 100, M7, M12: the bodies parsed as JSON differ only on a listed set of paths, the list is printed, and tool names and descriptions are equal |
| C2 | `Given_A_Reply_With_Cached_Tokens_The_Usage_Reads_Them` | the loopback's `cached_tokens` arrive as `CachedInputTokenCount`, streaming and not |
| C3 | `Given_Two_Models_Each_Request_Is_Priced_At_Its_Own_Model` and `Given_An_Unpriced_Model_The_Request_Never_Leaves` | per-model pricing with cached input; fail closed |
| C4 | `Given_Known_Samples_The_Ci_Ranks_Match_For_15_20_40_60_Pairs` | k and the interval for the live n values |
| C5 | `Given_A_Pair_That_Differs_In_Tool_Calls_The_Offline_Row_Fails` and `..._The_Live_Row_Counts_It` | parity: exit 1 offline, "n of m" live |
| C6 | `Given_Two_Runs_At_Once_Each_Sample_Holds_Its_Own_Usage` | usage attributed by trace, streams included |
| C7 | `Given_The_Plain_Folder_It_Names_No_Typeshift_Type` | A is plain: the syntax of `Plain/` names no `Typeshift` namespace type but the toolsets' static methods and instruction constants |
| C8 | `Given_The_Caps_Of_Phase_7_A_Plan_Over_5_Eur_Is_Refused_By_Dry_Run` | the new defaults, the lowering-only rule, required prices |
| C9 | `Given_A_Loopback_For_The_Provider_Measure_Live_Fills_Every_Row` (extended), for `--model 2` too | every live row, with token, cached and EUR columns and parity |
| C10 | `Given_Each_Scenario_Its_Runs_Make_The_Model_Calls_It_Names` (extended) | the new plain variants make the calls of §3 (M4 at 8 rounds: 9; M7: 3; M6: 2) |

`check.sh full` keeps running `check` and `smoke --offline`; FULL GREEN covers the tool. Nothing in `tests/` changes.

## 11. Slices

About 100 builder calls each, one builder at a time, in this order. Each ends with `check` five times green,
`.claude/scripts/check.sh full` FULL GREEN, and the host grep empty. "Strongest" is `opus`.

### PC1: the plain side and parity, offline (strongest)

- Files: `Plain/PlainPipeline.cs`, `Plain/PlainTools.cs`, `Scenarios/Rig.cs` (drop `RawAsync`, `AuthorNamed`,
  `RawPipeline`), `Scenarios/RunScenarios.cs`, `StreamingScenario.cs`, `ToolScenario.cs` (8 rounds added),
  `HistoryScenario.cs`, `ConcurrencyScenario.cs`, `Measuring/Variant.cs` (an outcome per run), `Measuring/Rows.cs`,
  `Sampler.cs`, `Report.cs` (request bytes, parity columns), `Loopback/LoopbackProvider.cs` (bytes per request read
  by the sampler), `Checks/MeasureChecks.cs` (C1, C5, C7, C10 for these rows).
- Done shows: `measure --quick` prints M1, M3, M4 (1, 4, 8), M5, M9 with plain A and the new columns; C1 prints the
  difference list; `measure M1` exits 0; one full `measure` run's table in the report (numbers not yet recorded).

### PC2: the other plain counterparts, offline (sonnet)

- Files: `Plain/PlainSubAgent.cs`, `Plain/PlainReducer.cs`, `Toolsets/ChainToolset.cs`, `Agents/` (a structured
  output agent if none fits), `Scenarios/RunScenarios.cs` (M2 plain), `CompactionScenario.cs` (M6),
  `AgentScenarios.cs` (M7 plain, M8 labelled Typeshift only), `PolicyScenarios.cs` (M11 plain, M10 labelled),
  `Scenarios/StructuredScenario.cs` (M12), `ScenarioList.cs`, `Program.cs` usage, checks C1 and C10 for these rows.
- Risk: the reducer's API in 10.11.1 and whether it summarizes once (ruling 5's fallback); the sub-agent tool's name
  must equal Typeshift's for parity.
- Done shows: `measure --quick` runs M0 to M12; every row with an A says so in its variants column; C1 and C10 green.

### PC3: prices per model, cached input, caps, per-sample usage (strongest)

- Files: `Configuration/Caps.cs` (defaults of §7, `Prices` by model, required for `--spend`),
  `Configuration/LiveTarget.cs` (price variables, `--model 2`), `Budget/BudgetAccount.cs`, `BudgetChatClient.cs`,
  `Plan.cs`, `Ledger.cs` (one model per entry, old entries priced at the dearer model), `Live/UsageTap.cs` (streams,
  by trace), `Loopback/LoopbackReplies.cs` (`cached_tokens`, `loopback-cached`), `Measuring/Rows.cs` (token fields),
  `Program.cs` (`--model 2` on `dry-run` and `--spend`), checks C2, C3, C4, C6, C8 and the existing budget checks
  updated for the new defaults.
- Risk: the lowering-only rule must hold for the new defaults; an EUR reservation per model; a ledger read that
  still refuses a corrupt or missing file.
- Done shows: `dry-run measure live` and `dry-run measure live --model 2` with the old plan print per-model EUR with
  the owner's prices set in the environment; without prices `--spend` exits 2 before sending (C8).

### PC4: the live scenario set (sonnet)

- Files: `Live/LiveMeasureCommand.cs` (split into `Live/LiveRows.cs` and `Live/TokenTable.cs` if it passes about 300
  lines), the live sizes of §3 as constants in one place, `Budget/Plan.cs` (`MeasureLive` from those sizes, per model),
  `Report.cs` live columns of §6, C9 extended.
- Done shows: `measure live`'s offline self-check fills M1, M3, M4 (1, 8), M5 (3 lengths), M6, M7, M12 and T1 against
  the stand-in, live and loopback rows side by side; `dry-run measure live` prints about 1,300 requests and a worst
  case under 1 EUR for qwen and under 1.5 EUR for glm with the owner's prices; nothing spent.

### PC5: record offline, the performance page, the docs around it (sonnet)

- Runs `measure` once on a quiet machine (LP ruling 22: a run with `unstable` rows is recorded with its flags).
- Files: `docs/guide/performance.md` (new, §9; its live section keeps the earlier live numbers of `status.md`, marked
  with their date, version and "raw pipeline shaped like Typeshift's", until PC6 replaces them),
  `docs/.vitepress/config.mts`, `docs/guide/how-a-run-works.md`, `docs/contributing/status.md`,
  `docs/contributing/decisions.md` (D93), `docs/contributing/releasing.md`, the
  neighbours' `## Related` (How a run works, Observability), `AGENTS.md` (§9).
- Done shows: `npm run docs:check` green; the fact map names the page; no number appears on two pages (grep the
  headline B - A values across `docs/`); the lead reread.

### PC6: live spend and record (strongest)

- Order: `check` five times; `smoke --spend` once on model 1 (about 35 requests, 0.01 EUR; the budget path changed
  in PC3), ledger committed alone; `dry-run measure live` and `--model 2`, each worst case under 5 EUR and under the
  ledger's balance, or stop; `measure live --spend`, ledger committed alone; `measure live --spend --model 2`, ledger
  committed alone; the second invocation of each model the same way; a third only per §5.
- Files: `tools/Typeshift.Tools.Performance/ledger.json` (four or five commits of its own),
  `docs/guide/performance.md` (the live section, per model, from the observed output), `status.md` (the smoke's
  verdicts and the ledger balance), the report with each invocation's EUR and the ledger's total.
- Done shows: the ledger's EUR total for phase 7 under 20 and every invocation under 5; the host grep empty over the
  repository and the saved outputs; the page's live numbers match the saved output; parity per row reported.

Reviewer "look hardest at": A references nothing of Typeshift beyond §4's allowance (C7 can be fooled by a `using`
alias); the difference list of C1 is not a blanket allow-list; parity really fails offline; tokens attributed to the
right sample under streaming; cached pricing and per-model pricing in the reservation and the settle; the
lowering-only rule for the new defaults; the CI ranks; EUR totals in the page against the ledger; no number on two
pages; no URL or host anywhere.

## 12. Owner calls (defaults taken; rulings in `decisions.md`)

1. Budget: 20 EUR for phase 7, 5 EUR per invocation, as compiled EUR caps (21 EUR over the ledger); token and request
   caps raised to runaway guards. Alternative: other amounts.
2. Prices are required for `--spend` and priced per model. Alternative: optional, as before.
3. A is plain Microsoft.Extensions.AI as an app writes it; the Typeshift-shaped raw pipeline goes. Alternative: keep
   both, the same-bytes one as a fourth column.
4. Handoff, model policy, approvals and `ask_user` stay Typeshift-only. Alternative: a hand-written handoff loop.
5. Compaction compares with `SummarizingChatReducer`, labelled as different algorithms. Alternative: Typeshift-only.
6. Live: both models, two invocations each, at §3's sizes, the largest history 1,600 entries. Alternative: larger rows
   up to the 5 EUR cap.
7. The comparison tables move from `status.md#measurements` to the guide page. Alternative: tables in Status, the
   page summarizes and links.
8. The page publishes EUR per 1,000 runs at the dated prices, naming the model id, never the vendor or URL.
   Alternative: tokens only.
9. The page is "Performance" in the Concepts group. Alternative: a section of `how-a-run-works.md`, or the Production
   group.
10. D93 is edited in place. Alternative: a new decision D96 that replaces it.
11. Phase 7 lands after E5's release preparation; it touches no library code, so the API diff, stamp and changelog
    hold, and the orchestrator refreshes the release checklist's measurement line. The tag waits for phase 7.
    Alternative: tag beta.1 first, phase 7 after.

## 13. Risks

| Risk | Default handling |
|---|---|
| The provider never reports cached tokens (all 248 earlier requests read 0, though short prompts rarely cache) | C2 proves the read path; the page says so and the EUR are at full input price |
| A reasoning model's output tokens swing per call and dominate EUR | §5 splits Typeshift's input cost from the model's output, with a CI |
| `SummarizingChatReducer` cannot be configured to match | M6 stays Typeshift-only with the reason (ruling 5) |
| The model's context is under 72k tokens | §8: the largest M5 length shrinks to fit, the page states it |
| A plain side borrows a Typeshift string or schema unnoticed | C1 and C7; reviewer item |
| The 10-minute foreground limit kills a live invocation | Background run with Monitor; the ledger is written after each settle |
| The provider's prepaid balance is below the 20 EUR | Its own hard stop answers 402 or 429; the request is charged at worst case, the row stops, the slice reports |
| The shared VM flags offline rows `unstable` | LP ruling 22: record with flags; B - A within the run |
| The comparison shows a large Typeshift cost (M5's 9.4 µs per entry already known) | Reported on the page and in "Known gaps"; no library fix in phase 7 |
| Moving status.md's tables breaks links from releasing.md, D93 or the release checklist | PC5 greps `status.md#measurements` and `#offline` and `#against-a-real-provider` across the repository |
| The prices change before the run | The page dates the prices; the variables carry them, not the code |
