---
title: Status
description: "Where the library stands: the slices of the rewrite, the test classes of each area, and the known gaps."
---

# Status

What is built, which test classes cover each area, and what is still open. Open items live here, never as TODOs
in code.

## Slices

The rewrite built the API the owner approved in ten slices, one at a time, and all ten are done:

1. Toolsets and tools: generated functions, overrides, tool lists, the analyzer.
2. Agents, registration, `AgentHost` runs.
3. Settings store, ids in code.
4. Conversations: checkpoints, resume, live updates, steering.
5. Approval, rules, plan and auto modes.
6. Middleware, context providers.
7. Telemetry, compaction.
8. Sub-agents, handoff.
9. MCP, built-in toolsets.
10. Native AOT: the console sample, the package consumer.

## Behavior coverage

Each test class covers one subject, and each test's name states the rule it checks, so the classes of an area are
where you find the test of a behavior. A new test class goes into the row of its area: the docs rules fail on a class
that no row names, and on a name that is no test class.

| Area | Test classes |
|---|---|
| The runtime, its hosts and its catalog | `TypeshiftRuntimeTests`, `RuntimeCatalogTests` |
| Registration: the chain, its stores, the interceptor | `AddTypeshiftTests`, `StoreRegistrationTests` |
| Providers and chat clients, the default rule, the call site's provider and model, provider documents, the default provider resolver | `ChatClientResolutionTests`, `HostSelectionTests`, `ProviderClientsTests`, `ChatProviderTests`, `ProviderRegistrationTests`, `DefaultProviderResolverTests`, `RunDefaultProviderTests` |
| The model policy: its value, the kinds of failure, the runs under it | `ModelPolicyTests`, `ModelFailureTests`, `ModelPolicyRunTests` |
| Tools: schemas, arguments, overrides, unions | `ToolSchemaTests`, `ToolInvocationTests`, `ToolOverridesTests`, `UnionToolTests` |
| Tool results and failed calls | `ToolResultWireTests`, `ToolFailureTests` |
| Runs: options, instructions, own tools, usage, the raw path, the caller's context | `AgentRunTests`, `ChatOptionsBuilderTests`, `ResolvedChatOptionsTests`, `OwnToolsTests`, `ChatResponsesTests`, `SynchronizationContextTests` |
| Structured output | `StreamingResultTests`, `UnionResultTests` |
| Settings, their layers and ids | `StoredSettingsTests`, `AgentSettingsTests`, `IdScopeTests` |
| Stored JSON | `SettingsJsonTests`, `ConversationEntryJsonTests`, `DecisionDocumentJsonTests` |
| Stores and their contract | `StoreExtensionsTests`, `FileAgentSettingsStoreTests`, `DecisionStoreTests` |
| Conversations: storage, resume, steering, live updates | `ConversationRunTests`, `ConversationStoreTests`, `ConversationHistoryTests`, `PersistAllConversationsTests`, `ChatMessagesTests` |
| Approval, rules and modes | `ToolApprovalTests`, `ModeTests`, `LegacyApprovalTests` |
| Decisions: answers, expiry, recovery, standing approvals | `DecisionAnswerTests`, `DecisionLedgerTests`, `ExpiredDecisionTests`, `CancelledDecisionTests`, `DecisionRecoveryTests`, `DecisionConcurrencyTests`, `StandingApprovalTests`, `ToolLoopGuardTests` |
| Questions to the user | `QuestionTests` |
| Middleware and context providers | `RunMiddlewareTests`, `ToolMiddlewareTests`, `ContextProviderTests` |
| Compaction | `CompactionTests`, `SummaryTranscriptTests` |
| Sub-agents | `SubAgentTests`, `SubAgentResultTests`, `SubAgentUsageTests`, `OpenDecisionBackgroundTests` |
| Handoffs | `HandoffTests` |
| MCP servers | `McpTests` |
| Spans, metrics and logs | `TelemetryTests`, `DecisionTelemetryTests`, `LogEventTests` |
| What a run allocates | `AllocationBudgetTests` |
| The generator: toolsets, tool names, XML docs | `ToolsetGenerationTests`, `ToolNamesTests`, `XmlDocsTests` |
| The generator: agents, their hosts, modules | `AgentGenerationTests` |
| Diagnostics | `DiagnosticTests`, `DiagnosticCatalogTests`, `HalfTypedCodeTests` |
| Incremental generation and its cost | `IncrementalTests`, `IncrementalCostTests`, `DiscoveryTests`, `InterceptParserTests`, `EquatableArrayTests` |
| The repository's rules | `TestConventionTests`, `SourceConventionTests`, `PublicApiSurfaceTests`, `PublicApiDocumentationTests`, `DecisionCitationTests`, `RunTimeErrorTests`, `LogEventCatalogTests`, `ModelShapeTests`, `ReservedToolNameTests`, `SnapshotFileTests`, `BuildFileTests` |
| The code of the guide | `samples/Typeshift.Samples.Docs`, whose scenarios CI runs on a canned client |
| Native AOT, trimming and the package | `samples/Typeshift.Samples.Console`, published both ways and run by CI; `samples/Typeshift.Samples.PackageConsumer`, run by CI after the pack |

## Known gaps

- **Every edit parses every toolset and agent.** The outputs stay cached after an edit of an unrelated file, but the
  generator binds the constructors of each toolset and agent and parses them again (D3). Measured with
  `dotnet run --project tools/Typeshift.Tools.Generators -c Release -- measure`, the least CPU time of 15 runs on a
  shared machine of 4 cores and the median bytes; a pair is a toolset of three tools and an agent that uses two
  toolsets:

  | Pairs | CPU per run | Allocated per run | Per pair |
  |---|---|---|---|
  | 0 | 1.0 ms | 81 KB | |
  | 5 | 24 ms | 1.5 MB | 302 KB |
  | 10 | 31 ms | 2.8 MB | 278 KB |
  | 50 | 127 ms | 12.9 MB | 259 KB |
  | 100 | 197 ms | 25.7 MB | 257 KB |

  A toolset of ten tools that share one settings type costs about 735 KB per pair. Measured for 0.1.0-alpha.8, where
  reading only the constructors that run (TSH044) and the provider of `WithProvider` added about 1.5% per pair. Binding the constructors is 70%
  of a pair's cost; binding only what each chain names would cut into it, and waits for projects that need it.
- **A run's limit across sub-agents.** `WithMaxToolIterations` bounds the model calls of one agent's run. Each run
  of a sub-agent counts its own, and one response may call a sub-agent many times, so an agent limited to three
  rounds made four model calls and its sub-agents 615 in a measurement. Nothing bounds the model calls, the tokens or
  the sub-agents working at once of a whole run. A budget the run's tree shares, which `AgentRun` carries and each
  sub-agent's run takes on from its caller, is a design of its own next to D32 and D33.
- **No run timeout.** A run ends when its model stops calling tools, it fails or its token is cancelled. No run option
  ends it after a time, and a run that waits for a background sub-agent waits with the run's token only, so a tool
  that never returns holds the run and its claim on the conversation. Your app cancels the token, for example with a
  `CancellationTokenSource` built on a `TimeProvider`.
- **Sub-agents cannot ask.** A call of a sub-agent that would wait for your app is rejected, and a sub-agent is not
  offered `ask_user` (D33, D82). Passing its decision up to the caller's conversation would pause the calling run
  inside a tool call.
- **No feed of decisions for watchers.** A watcher receives a run's decisions with the run's last update, as the
  caller does. An answer recorded from another request or process reaches no watcher, so a page that shows a
  chat's prompts in two places loads them with `GetDecisionsAsync`.
- **A run going on keeps its mode and its standing approvals.** `SetModeAsync` and `RevokeStandingApprovalAsync`
  change the conversation's decisions, which a run reads when it begins. A run going on, in this container or
  another, ends in the mode and with the approvals it began with; cancelling the run's token stops it at once.
- **The last answer during a run.** `AnswerAsync` records and then resumes. While a run of the conversation goes
  on in the container, the answers are recorded and the resume throws as any second run does, so the app answers
  again or calls `ResumeAsync` once that run ended.
- **A stopped run and the calls it had not begun.** A batch counts as started from the moment a run begins to
  carry it out (D80), so after a run stopped, the approved calls it had not reached are not run either: the model
  reads that their effect is unknown and asks again if it still wants them.
- **Compaction's estimate.** About four characters make a token, corrected by the provider's report of the run's
  last call against the estimate sent with it, or of the conversation's last call that stored both. A conversation's
  first call trusts the estimate alone, and so does the first call after runs without a maximum, or after entries
  stored before a model response kept its estimate. The summary model reads results cut to 2,000 characters. A
  result a run cleared among the turns its summary kept is stored cleared with that summary, so a later run's
  summary reads the placeholder in its place.
- **No output guardrail of its own.** Run middleware cannot change an answer a model gave: `run.Response` is
  read-only once `next` was called (D30). What a model says is checked or changed by a `DelegatingChatClient`
  around the provider's client, which the guide shows. A guardrail the chain names, applied below the checkpoints
  so that it also sees a streamed answer update by update, is not built.
- **Messages run middleware replaces, under compaction.** Compaction sees the message middleware put in place of
  another, never the stored one. Among the summarized turns it is summarized as it reads, so the stored summary
  follows the replacement. Among the turns a summary keeps it is left out of the stored summary, as every message the
  conversation never stores is, so later runs see neither the message your app sent nor its replacement.
- **Uses inside a referenced project.** TSH007 follows the handoffs and sub-agents of your project's agents into a
  referenced project's agent, but not that agent's own uses, which no stamp lists. An own tool of yours and one of an
  agent the referenced agent hands off to are not compared, in either project.
- **Steering in a stream.** `StreamingRun.Response`, typed or not, is built from the whole stream. When the provider
  sets no `MessageId` on its updates, two answers in one run (steering input, a background sub-agent's answer) merge
  into one message, and `Result` reads the first of them, where `RunAsync<T>` reads the last.
- **Unions in settings.** A configurable member cannot be a union (TSH012), since the generator writes no stored
  form for one.
- **The file store's save on the caller's thread.** Until its first wait, a save creates the folder and opens the
  lock file on the thread that called it, so a desktop app's UI thread waits for the disk. D85 leaves the caller's
  context without a hop to the thread pool; a hop for the file store alone would move this work off that thread.
- **What TSH032 does not compare.** The analyzer compares its reading of a declaration with the generated code by
  the stamps, which hold the tools and an agent's name, kind and whether it is described (D2). A schema version, a
  provider type, a chat option or the text of a description that names another generator's output is in no stamp,
  so the generator's fallback goes unreported. An agent that another generator writes as a whole class has no
  generated part and no stamp, so nothing reports it at build time and its host is missing at run time.
- **The empty union as a default.** A union parameter that defaults to `default` states `"default": null` in its
  schema, which none of its cases accepts, although the tool binds JSON null to that default.
- **Trackers of value-type ids under Native AOT.** The container closes the tracker's open generic over reference
  types only there, so an app registers the tracker of each value type it injects with `WithConversationTracker<TId>()`.
  A generator that read the injected trackers could register them itself.
- **A provider key nothing serves.** No diagnostic sees a `WithProvider(key)` or a `WithDefaultProvider(key)` whose
  key no client is registered under, since the registration may lie in another project. A run that may reach such a
  key, its own or that of an agent it may call or hand off to, fails when it starts, before it stores anything,
  naming the keys clients are registered under (D63, D87), so the mistake shows at the first run, not at build time.
- **An id type no store keeps.** As for provider keys, no diagnostic sees a `WithSettingsId`, a
  `WithConversationId` or a `ConversationTracker<TId>` whose id type none of the registered stores keeps, since the
  registration may lie in another project. Without stores every id type works in memory, so the first call with
  such an id fails only once a store is registered, naming the store interface it needs. A check at startup of the
  id types the call sites name would need the generator to collect them across projects.
- **No model catalog.** Typeshift keeps no list of a provider's models, so a model a settings page stores is checked
  for being a name at all (D28) and no further, and a model policy's fallback to a model is checked only when a call
  fails. A model a provider does not know fails the call as `Rejected`, which a rule may handle (D89).
- **No effective settings for a settings page.** `LoadSettingsAsync` returns what is stored, so a form shows empty
  fields where the agent's code or a record's default applies, and `ResolveOptionsAsync` returns the chat options
  without the tools' settings. A generated `ResolveSettingsAsync()` that fills every member of `Settings` from the
  layers below a run would close it; it needs the provider in its typed form and each tool's overrides made from
  its resolved settings, which no generated member writes yet.
- **Obsolete and experimental types in the collected docs.** The class the package adds to a project makes
  Weboost.SchemaAnnotations name every documented type of the project in a generated file (D55). A documented type
  marked `[Obsolete]` is CS0618 there, an error where warnings are errors, and one marked `[Experimental]` an error
  in any build. `TypeshiftSchemaAnnotations=false` or removing the type's docs is the way out today. The fix is a
  version of Weboost.SchemaAnnotations whose generated file suppresses both. Typeshift's own generated files suppress
  both already, so the package consumer sample holds an obsolete toolset, without docs until this repository
  references that version. The same collection compiles the docs of every documented type into the
  assembly, where only the types that tools and typed runs reach are needed.
- **A project below C# 14 that only documents types.** The generator writes nothing below C# 14 (TSH031), also not
  the module of a project without toolsets and agents, which gets no diagnostic. The XML docs of its types then
  describe nothing in the schemas of the tools that take them, and a JSON context it holds is not registered.
- **One conversation through unrelated hosts.** An app that runs one conversation id through the hosts of two agents
  that never hand off to each other shares their standing approvals and the conversation's mode, and no diagnostic
  sees it.
- **One container per conversation.** A run claims its conversation in its container only (D50): an app's service
  provider, or a runtime from `TypeshiftRuntime.Create`, so two runtimes in one process are two containers too.
  Across containers, the store refuses an entry under a number its conversation holds, and so stops the run that
  appends second, after that run may have called the model or a tool. A resume calls the model before it appends,
  so with several instances an entry without an ending one still looks the same for an interrupted run and for one
  another instance is on. Steering (`TrySteer`) and live updates (`WatchAsync`, `Runs`) reach the runs of their own container
  only. A claim in the store, such as a lease with a heartbeat, and a publisher behind the tracker would carry both
  across containers, and wait for a user who needs them.
- **Hosted MCP servers a client cannot send.** A `HostedMcpServerTool` (D35) reaches the provider only through a
  client of an API with hosted MCP. Other clients, such as OpenAI's Chat Completions client and Anthropic's default
  adapter, drop it without an error, and Typeshift neither logs nor throws. The guide warns about it; a check
  against the client that serves the run would need a decision next to D35.
- **A stored run grows with its history.** A run on a conversation of 1,600 entries costs about 11.9 ms more than the
  same history sent by hand from memory, about 9.4 µs per entry against 1.7 µs raw, while an empty one costs 85 µs
  ([row M5](#offline)). The load path of the store and the mapping of the entries are where a later slice starts to
  profile.

## Measurements

What a run costs beside the model, measured against a loopback provider on a shared cloud VM: a run without tools
takes about 117 µs more through Typeshift than the same call on the raw `IChatClient`, a tool round trip about 131 µs
more, and a stored conversation adds time in step with its length. [D93](./decisions.md#d93) explains why the tool
measures against a loopback and not against a provider. The generator's own table is under [Known gaps](#known-gaps).

### How to read the numbers

- **The loopback** is a local server in `tools/Typeshift.Tools.Performance` that answers like an OpenAI-compatible
  Chat Completions provider, after a fixed delay where a row says so. No number here includes a network or a model.
- **A and B** are two ways to make the same request, which the tool's `check` proves byte for byte. A is the raw
  `IChatClient` with Microsoft.Extensions.AI's tool loop, B is a run through Typeshift. They run in interleaved pairs,
  so a slowdown of the machine hits both alike.
- **Read B - A within one run first.** The medians of A and B drift together from run to run on this VM, and the
  difference between them drifts much less. A median of another machine, or of another run, is not comparable to
  these.
- **Self time** is the wall time of a run minus its model calls and its tools, read from the run's spans. It is the
  part Typeshift and the SDK spend themselves. CPU time and bytes are those of the whole process, the loopback
  included.
- **`unstable`** marks a row whose samples, cut in thirds in time order, disagree by more than 10%. The tool exits 1
  when a row is flagged.

### Offline

- **Version:** 0.1.0-alpha.8.76, with the tool at commit `0d359f70`.
- **Date:** 2026-12-17.
- **Machine:** 4 cores, Ubuntu 24.04.5 LTS, .NET 11.0.0, a shared 4-core cloud VM with nothing else running.
- **Command:** `dotnet run --project tools/Typeshift.Tools.Performance -c Release -- measure`, which took about three
  minutes and exited 1.

The VM does not meet the 10% rule. Three earlier full runs flagged 7, 4 and 2 rows, with medians drifting down from
one run to the next, and this one, the fourth, flagged 7 of the 17 rows below and 0 of the 10 concurrency rows. A run
on a quiet machine is the one a release records. Times are microseconds of wall time unless a column says otherwise.

| Row | Pairs | A median | B median | B - A median [95% CI] | Bytes A / B | Self A / B | Flag and note |
|---|---|---|---|---|---|---|---|
| M0 HTTP floor | 1,000 | 214.8 | - | - | 6,656 | 253.0 |  |
| M1 A run, no tools | 1,000 | 149.4 | 268.1 | 116.8 [114.8, 119.4] | 22,720 / 39,448 | 35.5 / 110.9 | unstable |
| M2 A run with a conversation | 1,000 | 139.6 | 167.1 | 23.6 [22.5, 25.0] | 39,264 / 48,648 | 64.4 / 75.1 |  |
| M3 Streaming | 100 | 67,955 | 67,872 | 62.6 [-364.4, 308.0] | 101,960 / 131,424 | 64.7 / 254.7 | first update A / B: 500.4 / 631.6 |
| M4 Tool round trip, 1 round | 1,000 | 433.2 | 573.4 | 130.6 [124.3, 137.4] | 68,560 / 89,872 | 55.1 / 140.4 | unstable |
| M4 Tool round trip, 4 rounds | 1,000 | 1,270 | 1,550 | 262.1 [247.1, 281.8] | 188,808 / 222,872 | 96.8 / 255.9 | unstable; each further round adds 43.8 µs to B - A |
| M5 Stored history of 0 entries | 100 | 116.4 | 207.1 | 85.2 [81.9, 95.4] | 22,752 / 48,648 | 37.9 / 88.1 |  |
| M5 Stored history of 100 entries | 100 | 319.4 | 856.8 | 530.4 [522.6, 540.0] | 203,592 / 536,656 | 40.4 / 496.7 | unstable |
| M5 Stored history of 400 entries | 100 | 750.0 | 2,448 | 1,688 [1,666, 1,718] | 758,904 / 1,984,336 | 51.6 / 1,657 |  |
| M5 Stored history of 1,600 entries | 100 | 2,765 | 14,922 | 11,854 [11,336, 12,438] | 2,984,832 / 7,825,576 | 176.0 / 11,474 | unstable; slope of the stored run over the four lengths: 9.38 µs per entry |
| M6 Compaction | 100 | 556.4 | 1,593 | 1,047 [1,029, 1,073] | 389,360 / 1,228,360 | 276.8 / 1,062 | the histories differ; B - A is the summary call |
| M7 Sub-agent | 1,000 | 612.9 | - | - | 117,712 | 170.9 |  |
| M8 Handoff | 1,000 | 574.4 | - | - | 120,160 | 221.0 | unstable |
| M10 Timeout then fallback | 200 | 1,991 | - | - | 150,336 | 345.3 | time beyond the configured wait of 50 ms; its self time still holds that wait |
| M10 Retry then fallback on a 429 | 1,000 | 849.8 | - | - | 90,112 | 164.2 | unstable; time of the path |
| M10 Fallback on a 404 | 1,000 | 465.3 | - | - | 65,336 | 105.4 | time of the path |
| M11 Cancellation | 1,000 | 1,312 | - | - | 452,736 | 718.0 | first is Cancel() to the exception: 536.0 |

- **M1 and M2:** a run through Typeshift adds about 117 µs to the raw call, and keeping its conversation about 24 µs
  more. The run's self time is about 111 µs against 36 µs.
- **M3:** the whole stream takes as long as the loopback's pacing, and its interval for B - A holds 0. The first update
  arrives about 131 µs later through Typeshift.
- **M4:** the first tool round adds about 131 µs, each further one about 44 µs.
- **M5:** B - A grows with the stored history, from 85 µs for an empty conversation to about 11.9 ms for 1,600
  entries. A sends the same history by hand from memory, so the difference includes loading and mapping the stored
  entries.
- **M6:** B - A is the summary call's client-side cost, and the histories differ, so it is not a fixed price.
- **M7, M8, M10 and M11** have no raw counterpart and report one variant.

Under concurrency the loopback holds each answer for 200 ms and each of c workers makes its runs one after the other,
so c runs are in flight. Each level is warmed per variant and taken three times with raw and Typeshift in turn first;
a row is the repetition of median throughput. The Threads column is the peak of the thread pool during a level, which
keeps the threads that earlier levels added, so it never falls from one level to the next.

| Variant | c | Runs/s | Ideal | p50 ms | p95 ms | CPU use | Threads | Bytes/run | Self p50 µs | Flag |
|---|---|---|---|---|---|---|---|---|---|---|
| raw | 1 | 5.0 | 5.0 | 200.5 | 204.7 | 1% | 5 | 23,042 | 34.0 |  |
| Typeshift | 1 | 5.0 | 5.0 | 200.0 | 201.9 | 1% | 5 | 39,578 | 220.6 |  |
| raw | 4 | 20.0 | 20.0 | 199.9 | 202.2 | 1% | 6 | 22,992 | 21.4 |  |
| Typeshift | 4 | 20.0 | 20.0 | 199.8 | 202.7 | 1% | 6 | 39,525 | 201.5 |  |
| raw | 16 | 79.8 | 80.0 | 200.5 | 202.5 | 1% | 6 | 23,029 | 6.4 |  |
| Typeshift | 16 | 79.7 | 80.0 | 200.7 | 202.9 | 1% | 6 | 39,575 | 52.2 |  |
| raw | 64 | 318.2 | 320.0 | 200.7 | 203.9 | 2% | 10 | 23,033 | 4.4 |  |
| Typeshift | 64 | 315.8 | 320.0 | 201.7 | 204.8 | 2% | 10 | 39,590 | 31.0 |  |
| raw | 256 | 1256.2 | 1280.0 | 202.8 | 207.2 | 3% | 13 | 24,067 | 3.3 |  |
| Typeshift | 256 | 1252.1 | 1280.0 | 203.4 | 207.4 | 5% | 13 | 40,370 | 24.3 |  |

Typeshift's throughput stays within 1% of raw's, and within 2.5% of the ideal c / 200 ms up to 256 runs at once. The
process uses at most 5% of the four cores, so the CPU is not what limits a level. Typeshift allocates about 16 KB more
per run, the same at every level.

`--quick` is a smoke of the tool, not a measurement: it takes few runs and warms little, so its rows are not
comparable with these.

### Against a real provider

Against a real provider the tool runs the smoke, which checks each call path once, and `measure live`, which reads
the tokens Typeshift adds to a request and times runs in pairs beside the same pairs on the loopback. A model call
here takes about a second and varies by as much from one call to the next, so the difference of B and A is the
provider's noise, and the self time is what Typeshift adds.

- **Version:** 0.1.0-alpha.8.95 for the smoke and 0.1.0-alpha.8.100 for `measure live`, whose tool is at commit
  `3c68bd9b`.
- **Date:** 2026-12-17.
- **Target:** the OpenAI-compatible Chat Completions shape, model `qwen/qwen4-35b-a3b`, with `z-ai/glm-5.3-flash` as
  the second model. The model reasons before it answers and reports those tokens as output.
- **Commands:** `smoke --spend` and `measure live --spend`, each after its `dry-run`. Prices were not given, so the
  ledger holds tokens without a cost: three invocations, 214 requests, 47,946 input and 17,108 output tokens.

The smoke passed 9 of its 19 checks. Every other row comes from the model or the provider, none from Typeshift:

| Check | Verdict | Why |
|---|---|---|
| `structured-output`, `tool-call`, `approval`, `compaction`, `sub-agent`, `handoff`, `connector`, `resolved-default-provider`, `timeout-fallback` | pass | |
| `probe`, `run`, `raw-path` | inconclusive | The model spent the check's 16 or 64 output tokens on reasoning and wrote no text. |
| `question` | inconclusive | The model never called `ask_user`, also with the blunter prompt. |
| `resume` | inconclusive | The second answer did not repeat the number; the entries counted two runs. |
| `cancellation` | inconclusive | The stream ended before its first text, so nothing was left to cancel. |
| `stream` | fail, now inconclusive | One text update after the reasoning: too short to show streaming. The tool read it as a failure. |
| `timeout`, `burst` | fail, now inconclusive | The timeout and the four runs at once behaved; the retried and the burst runs answered with reasoning and no text. |
| `fallback-unknown-model` | fail, now blocked | The provider answers an unknown model with 401, which the policy reads as `Auth` and rightly does not fall back on. |

The rows marked "now" are those the tool classified wrongly in that run; it was fixed after it, and the run was not
repeated. A model that does not reason, or larger output caps for the one-word checks, would turn most inconclusive
rows into a verdict.

The tokens of a run's first request, against the same instructions and question sent by hand:

| First request of a run | Input tokens | Added |
|---|---|---|
| The request written by hand | 46 | 0 |
| An agent with the same instructions | 46 | 0 |
| The same with a toolset of three tools | 759 | 713 |
| The same with `UseQuestions()`, on a conversation | 591 | 545 |
| The same with a sub-agent | 512 | 466 |
| The same with structured output | 46 | 0 |

The provider counts the JSON schema of structured output as no input tokens. A seeded conversation of 16 entries
took 858 input tokens without compaction; over the compacting agent's maximum of 400 it took a summary call of 614
input and 384 output tokens, and the answer then took 504 input tokens.

Ten pairs after one warm-up pair, or five for the tool round trip, in milliseconds except the self time:

| Row | A median | B median | B - A median [95% CI] | Self A / B µs | First A / B |
|---|---|---|---|---|---|
| L2 A run, live | 982.7 | 899.5 | -232.1 [-428.4, 300.3] | 143.7 / 733.3 | |
| L2 A run, loopback | 0.34 | 0.57 | 0.22 [0.06, 0.28] | 32.9 / 192.4 | |
| L3 Streaming, live | 1,096.8 | 1,339.2 | 246.0 [-417.9, 1,476.7] | 99.2 / 677.4 | 776.9 / 1,016.9 |
| L3 Streaming, loopback | 67.8 | 67.9 | -0.25 [-1.5, 1.9] | 100.5 / 420.5 | 0.77 / 1.03 |
| L4 Tool round trip, live | 1,879.1 | 1,260.0 | -225.5 [-2,099.7, 1,052.3] | 252.6 / 1,077.4 | |
| L4 Tool round trip, loopback | 0.75 | 0.94 | 0.19 [0.01, 0.25] | 73.3 / 285.1 | |

- **B - A live** swings by hundreds of milliseconds either way, and each interval holds zero: the provider's
  variation hides whatever Typeshift adds. An earlier run of the same command gave +19, -204 and +68 ms.
- **The self time** is the overhead to read: about 0.6 ms more for a run through Typeshift and 0.8 ms more for a tool
  round trip, with the provider's responses to parse. The loopback's rows of the same run give 0.16 and 0.21 ms, and
  the [offline table](#offline), warmed far longer, about a tenth of a millisecond; one warm-up pair leaves first
  calls in these samples.
- **The first update** of a stream arrives with the provider's first token, which here comes after the model's
  reasoning.

## Related

- [Decisions](./decisions.md): why the built behavior is shaped the way it is.
- [Architecture](./architecture.md): where each behavior lives in the code.
