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
| Decisions: answers, expiry, recovery, standing approvals, their content as JSON | `DecisionAnswerTests`, `DecisionContentJsonTests`, `DecisionLedgerTests`, `ExpiredDecisionTests`, `CancelledDecisionTests`, `DecisionRecoveryTests`, `DecisionConcurrencyTests`, `StandingApprovalTests`, `ToolLoopGuardTests` |
| Questions to the user | `QuestionTests` |
| Middleware and context providers | `RunMiddlewareTests`, `ToolMiddlewareTests`, `ContextProviderTests` |
| Compaction | `CompactionTests`, `SummaryTranscriptTests` |
| Sub-agents | `SubAgentTests`, `SubAgentResultTests`, `SubAgentUsageTests`, `OpenDecisionBackgroundTests` |
| Handoffs | `HandoffTests` |
| MCP servers | `McpTests` |
| Spans, metrics and logs, the console trace | `TelemetryTests`, `DecisionTelemetryTests`, `LogEventTests`, `ConsoleTraceTests` |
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
- **A stored run grows with its history.** A run on a long stored conversation costs time in step with its length
  beyond the same history sent by hand from memory ([row M5](#on-a-loopback-provider)). The
  load path of the store and the mapping of the entries are where a later slice starts to profile.

## Measurements

`tools/Typeshift.Tools.Performance` compares a run through Typeshift with the same work written with
Microsoft.Extensions.AI. [D93](./decisions.md#d93) explains why it measures against a loopback and not against a
provider. A release records a run on a quiet machine here; read B - A within one run first, since both medians drift
together between runs. Times are microseconds of wall time, and a row is `unstable` when the thirds of its samples
disagree by more than 10% in the median.

### On a loopback provider

- **Version:** 0.1.0-alpha.8.172+52df114d, as the run printed it.
- **Date:** 2026-12-17.
- **Machine:** 4 cores, Ubuntu 24.04.5 LTS, .NET 11.0.0, a shared cloud VM with nothing else running.
- **Command:** `dotnet run --project tools/Typeshift.Tools.Performance -c Release -- measure`, which took about three
  and a half minutes and exited 1, because 13 of the run's 20 rows are flagged `unstable`.

| Row | Pairs | Plain median | Typeshift median | B - A median [95% CI] | Self plain / Typeshift | Request bytes plain / Typeshift | Parity | Flag |
|---|---|---|---|---|---|---|---|---|
| M0 HTTP floor | 1,000 | 181.6 | - | - | 232.0 | - | - | unstable |
| M1 A run, no tools | 1,000 | 203.9 | 338.8 | 128.1 [124.8, 132.7] | 47.8 / 132.6 | 171 / 171 | 1,000 of 1,000 |  |
| M2 A run with a conversation | 1,000 | 178.5 | 286.6 | 107.5 [103.8, 111.5] | 49.8 / 115.4 | 171 / 171 | 1,000 of 1,000 | unstable |
| M3 Streaming | 100 | 67,777 | 68,321 | 288.6 [-33.3, 699.3] | 68.8 / 277.6 | 225 / 225 | 100 of 100 |  |
| M4 Tool round trip, 1 round | 1,000 | 449.4 | 601.6 | 145.5 [135.1, 156.0] | 49.4 / 139.6 | 2,577 / 2,597 | 1,000 of 1,000 | unstable |
| M4 Tool round trip, 4 rounds | 1,000 | 915.0 | 1,161 | 221.8 [210.4, 238.7] | 72.5 / 194.6 | 8,280 / 8,480 | 1,000 of 1,000 | unstable |
| M4 Tool round trip, 8 rounds | 650 | 1,570 | 1,988 | 358.5 [338.2, 381.7] | 106.1 / 296.8 | 19,314 / 20,034 | 650 of 650 | unstable |
| M5 Stored history of 0 entries | 100 | 168.5 | 278.3 | 96.7 [81.2, 119.4] | 44.2 / 107.5 | 171 / 171 | 100 of 100 | unstable |
| M5 Stored history of 100 entries | 100 | 346.5 | 977.0 | 567.8 [530.6, 645.2] | 47.7 / 579.0 | 22,051 / 22,051 | 100 of 100 | unstable |
| M5 Stored history of 400 entries | 100 | 846.0 | 2,696 | 1,809 [1,763, 1,917] | 48.9 / 1,794 | 88,351 / 88,351 | 100 of 100 |  |
| M5 Stored history of 1,600 entries | 100 | 2,626 | 9,999.6 | 7,499 [6,908, 8,128] | 138.4 / 7,323 | 354,751 / 354,751 | 100 of 100 | unstable |
| M6 Compaction by summary | 100 | 659.5 | 1,843 | 1,188 [1,163, 1,244] | 59.3 / 1,201 | 44,921 / 39,373 | 100 of 100 |  |
| M7 Sub-agent | 1,000 | 490.3 | 694.3 | 201.5 [192.6, 208.7] | 69.3 / 198.5 | 1,554 / 1,572 | 1,000 of 1,000 |  |
| M11 Cancellation | 1,000 | 535.3 | 1,459 | 872.8 [847.8, 897.8] | 64.6 / 797.6 | 450 / 508 | 1,000 of 1,000 | unstable |
| M12 Structured output | 1,000 | 277.3 | 251.0 | -29.8 [-32.6, -26.9] | 117.0 / 86.4 | 540 / 479 | 1,000 of 1,000 | unstable |

### Tokens against a real provider

- **Version:** 0.1.0-alpha.8.181+16ff6cde, as the runs printed it.
- **Date:** 2026-12-17.
- **Target:** the OpenAI-compatible Chat Completions shape, models `qwen/qwen4-35b-a3b` and `z-ai/glm-5.3-flash`. Both
  report a context of 1,048,576 tokens, so the longest stored history keeps its 1,600 entries. Both reason before
  they answer and report those tokens as output.
- **Prices on that date,** in EUR per million tokens of input, cached input and output: 0.066, 0.012 and 0.396 for
  `qwen/qwen4-35b-a3b`, and 0.12, 0.03 and 0.48 for `z-ai/glm-5.3-flash`.
- **Commands:** `measure live --spend` and `measure live --spend --model 2`, each after its `dry-run`,
  run three times for each model on the same day. The tables show the first.

| First request of a run | `qwen/qwen4-35b-a3b` plain / Typeshift | `z-ai/glm-5.3-flash` plain / Typeshift |
|---|---|---|
| No tools | 46 / 46 | 30 / 30 |
| A toolset of three tools | 759 / 759 | 659 / 659 |
| A sub-agent | 518 / 527 | 457 / 469 |
| Structured output | 46 / 46 | 30 / 30 |
| `UseQuestions()`, Typeshift only | - / 591 | - / 574 |

Typeshift sends the same input tokens as the plain call. The sub-agent's first request is 9 or 12 tokens longer.

### The smoke against a real provider

- **Version:** 0.1.0-alpha.8.181 for the smoke, 0.1.0-alpha.8.192 for its rerun, and 0.1.0-alpha.8.196, with the
  same library as .192, for `cancellation` alone.
- **Date:** 2026-12-17.
- **Target:** the OpenAI-compatible Chat Completions shape, model `qwen/qwen4-35b-a3b`, with `z-ai/glm-5.3-flash` as
  the second model.
- **Command:** `smoke --spend`, after its `dry-run`, and `smoke --spend --check cancellation`.

The smoke passed 17 of its 19 checks. It sent 34 requests, with 5,664 input and 3,707 output tokens, for 0.0019 EUR.
The rerun passed 16. It sent 35 requests, with 5,653 input and 4,138 output tokens, for 0.0021 EUR.

| Check | Verdict | Why |
|---|---|---|
| `probe`, `run`, `stream`, `raw-path`, `tool-call`, `approval`, `question`, `resume`, `compaction`, `sub-agent`, `handoff`, `connector`, `resolved-default-provider`, `timeout-fallback`, `timeout`, `burst` | pass | |
| `structured-output` | pass, then inconclusive | In the rerun the answer did not fill the result, also after a retry with a blunter prompt. |
| `cancellation` | fail, fail, then pass | The run after the cancelled stream answered with no text in the smoke and its rerun; its other findings held: the stream was cancelled, charged its worst case and gave its slot back. Run alone on the same library, it passed: the next run answered, with 149 output tokens for its one word. Offline, the cancelled run stores the question, the one update that arrived and its end, and the next run sends the model the question, that partial answer and the new input, with no tool call and no error; the loopback's run answers. So the empty answers are the model's. The check now reads an empty answer as the other answer checks do, inconclusive when the model reasoned or reached the output cap, and names the finish reason, the tokens and what the cancelled run stored. |
| `fallback-unknown-model` | blocked | The provider answers an unknown model with 401, which the policy reads as `Auth` and rightly does not fall back on. |

The ledger, `tools/Typeshift.Tools.Performance/ledger.json`, holds 14 invocations, 7,869 requests, 32,713,825 input
tokens (27,491,584 of them cached) and 983,350 output tokens. The live runs of 2026-12-17 spent 1.4603 EUR at the
dated prices of [Tokens against a real provider](#tokens-against-a-real-provider): 0.0039 EUR for the smoke and its
rerun, 1.4544 EUR for six `measure live` invocations, three per model, none above 0.32 EUR, 0.0018 EUR for M12 alone
on `z-ai/glm-5.3-flash`, and 0.0002 EUR for `cancellation` alone. The four earlier entries carry no prices, and the
tool charges them at the dearer model's, so it reads the whole ledger as 1.4770 EUR of its 21.00 EUR cap.

## Related

- [Decisions](./decisions.md): why the built behavior is shaped the way it is.
- [Architecture](./architecture.md): where each behavior lives in the code.
