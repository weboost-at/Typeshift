---
title: API reference
description: Every builder call, registration call, host member and generated member of Typeshift, one line each.
---

# API reference

Every call and member in one place, one line each. The rules every declaration follows, such as constants only and
one chain per statement, are in [Rules for the constructor](./defining-agents.md#rules-for-the-constructor).

## Toolset calls {#toolset}

Calls in a toolset's constructor ([Tools](./toolsets.md)).

| Call | Does |
|---|---|
| `WithDisplayName(string)` | Names the toolset for people, such as in a tool picker. `DisplayName` reads it back. |
| `AddTool(Delegate)` | Declares a tool backed by a static method, such as `AddTool(SearchTickets)`, and returns its [`ToolBuilder`](#toolbuilder). A lambda or an instance method is [TSH003](./diagnostics.md#tsh003). |

## Tool calls {#toolbuilder}

The calls after `AddTool(...)`, in a toolset or an agent. They come in any order.

| Call | Does |
|---|---|
| `WithName(string)` | Replaces the name derived from the method. Must be lower_snake_case ([TSH008](./diagnostics.md#tsh008)). |
| `WithDescription(string)` | Replaces the method's `<summary>`. A tool with neither is [TSH009](./diagnostics.md#tsh009). |
| `RequiresApproval()` | Calls wait for your app's approval ([Requiring approval](./tool-approval.md#requiring-approval)). |
| `ReadOnly()` | Marks a tool that changes nothing. [Plan mode](./tool-approval.md#plan-mode) offers only these. |
| `WithSettings<TSettings>()` | Adds a settings record that stays in code, except the members `Configurable` names. |
| `WithConfigurableSettings<TSettings>()` | Adds a settings record whose settable members are all configurable, except those `NotConfigurable` names. `[Obsolete]` members stay out. |
| `Configurable(s => s.Member)` | After `WithSettings`: lets stored or run settings change the member. |
| `NotConfigurable(s => s.Member)` | After `WithConfigurableSettings`: keeps the member in code. |

- `TSettings` is a record whose parameterless constructor sets the defaults ([TSH005](./diagnostics.md#tsh005)), and
  the tool's method takes it as a parameter ([TSH010](./diagnostics.md#tsh010)).
- A configurable member needs a public `set` or `init` ([TSH013](./diagnostics.md#tsh013)) and a type settings can
  store ([Storable types](./toolsets.md#storable-types)).

## Agent calls {#agent}

Calls in an agent's constructor ([Agents](./defining-agents.md)). Rows that start with a dot continue the call above.

| Call | Does |
|---|---|
| `WithName(string)` | Names the agent. Default: the class name in snake_case. Its messages carry it as `AuthorName`. |
| `WithDescription(string)` | Describes the agent in place of its `<summary>`. Sub-agents and handoff targets need one ([TSH023](./diagnostics.md#tsh023)). |
| `WithInstructions(string)` | Sets the system prompt. |
| `GetInstructions(IServiceProvider)` override | Builds the system prompt per run, from the run's services. |
| `WithStorageKind(string)` | The kind stores key the agent's `Settings` by. Default: the class name, so set it before you rename the class. |
| `WithSchemaVersion(int)` | The schema version of stored `Settings`, 1 by default. Raise it after renaming or removing a configurable member. |
| `WithChatOptions()` | Returns the [`ChatOptionsBuilder`](#chatoptionsbuilder). |
| `WithRunOptions()` | Returns the [`RunOptionsBuilder`](#runoptionsbuilder). |
| `UseToolset<T>()` | Offers every tool of the toolset. |
| `.Include(t => t.X)`, `.Exclude(t => t.X)` | Offers only the picked tools, in that order, or all but them. One or the other per use. |
| `.RequiresApproval(t => t.X)` | Calls of that tool wait for approval. |
| `.Configurable(t => t.X)` | Lets settings switch the tool off ([Switching a tool off](./defining-agents.md#switching-a-tool-off)). |
| `AddTool(Delegate)` | Adds a tool of the agent's own, a static method of the agent, and returns its [`ToolBuilder`](#toolbuilder). |
| `UseAgent<T>()` | Offers another agent as a tool with one `input` parameter ([Sub-agents and handoffs](./multi-agent.md)). |
| `.InBackground()` | Returns at once and delivers the answer later ([In the background](./multi-agent.md#in-the-background)). |
| `.WithResult<T>()` | Asks the sub-agent for JSON of `T`. |
| `UseHandoff<T>()` | Offers `handoff_to_{name}`, which hands the conversation to the other agent. |
| `UseQuestions()` | Offers `ask_user`, which asks the user one to four questions ([Asking the user](./tool-approval.md#asking-the-user)). |
| `UseMcpServer(string)` | Offers an MCP server's tools through your `IMcpToolProvider` ([MCP servers](./toolsets.md#mcp-servers)). |
| `.RequiresApproval()`, `.ReadOnly()` | Applies to all of the server's tools. |
| `UseContext<T>()` | Adds an `IContextProvider` to every run ([Context providers](./middleware.md#context-providers)). |

A toolset used twice or a tool picked twice is [TSH025](./diagnostics.md#tsh025). Picking a tool the use doesn't offer
is [TSH043](./diagnostics.md#tsh043).

## Chat options {#chatoptionsbuilder}

`WithChatOptions()` sets the `ChatOptions` every run starts from. Typeshift has no defaults of its own: an option
nothing sets stays null, and the provider's default applies. `Configurable(o => o.X)` adds an option to the agent's
[`Settings`](#settings), even one the code doesn't set.

| Call | Sets | Configurable |
|---|---|---|
| `WithModel(string)` | `ModelId`. Default: the client's own model ([Providers and models](./models.md)) | Yes, as `Model` |
| `WithProvider(TProviderId)` | The provider key. Default: the default provider | Yes, as `Provider`, through `Configurable(o => o.ModelId)` |
| `WithInstructions` or `GetInstructions` on the agent | `Instructions` | Yes |
| `WithTemperature(float)` | `Temperature` | Yes |
| `WithMaxOutputTokens(int)` | `MaxOutputTokens` | Yes |
| `WithTopP(float)` | `TopP` | Yes |
| `WithTopK(int)` | `TopK` | Yes |
| `WithFrequencyPenalty(float)` | `FrequencyPenalty` | Yes |
| `WithPresencePenalty(float)` | `PresencePenalty` | Yes |
| `WithSeed(long)` | `Seed` | Yes |
| `WithStopSequences(params string[])` | `StopSequences` | Yes |
| `WithAllowMultipleToolCalls(bool)` | `AllowMultipleToolCalls` | Yes |
| `WithReasoning(ReasoningOptions)` | `Reasoning` | Yes |
| `WithResponseFormat(ChatResponseFormat)` | `ResponseFormat` | No |
| `WithToolMode(ChatToolMode)` | `ToolMode` | No |
| `WithTools(params AITool[])` | Adds tools of no toolset, such as a `HostedWebSearchTool` | No |
| `WithReadOnlyTools(params AITool[])` | The same, and plan mode offers them | No |
| `WithAdditionalProperty<T>(string key, T value)` | A provider-specific entry in `AdditionalProperties` | No |

- Making a "No" option configurable is [TSH012](./diagnostics.md#tsh012).
- A run sets `ConversationId`, `ContinuationToken` and `AllowBackgroundResponses` itself. Set
  `RawRepresentationFactory` on the client or in a run middleware.

## Run options {#runoptionsbuilder}

`WithRunOptions()` sets the tool loop's limits, the starting mode and compaction. Every option but the model policy
may be `Configurable(r => r.X)`.

| Call | Default | Range | Does |
|---|---|---|---|
| `WithMode(AgentMode)` | `Default` | `Default`, `Plan`, `Auto` | The [mode](./tool-approval.md#the-three-modes) runs start in. Configurable on an agent with approval tools is [TSH037](./diagnostics.md#tsh037). |
| `WithMaxToolIterations(int)` | 40 | 1 or more | The most rounds of tool calls in one run. Sub-agents and handoffs count their own. |
| `WithMaxConsecutiveToolErrors(int)` | 3 | 0 or more | Failed rounds in a row before the tool's exception ends the run. |
| `WithConcurrentToolCalls(bool)` | off | | Runs one response's tool calls at the same time ([Tool calls at the same time](./dependency-injection.md#tool-calls-at-the-same-time)). |
| `WithMaxInputTokens(int)` | off | above 0 | Turns [compaction](./conversations.md#compaction) on at this many input tokens. |
| `WithTargetInputTokens(int)` | half the maximum | above 0, below the maximum | How far compaction shrinks the history. |
| `WithSummaryModel(string)` | the run's model | not blank | The model that writes compaction summaries. Configurable, it adds `SummaryProvider` too ([The summary model](./models.md#the-summary-model)). |
| `WithSummaryInstructions(string)` | Typeshift's, in English | not blank | The summary model's instructions. |
| `WithModelPolicy(ModelPolicy)` | `ModelPolicy.None` | | Retries, fallbacks and timeouts of model calls ([Retry or fall back on failure](./models.md#the-model-policy)). Experimental, never configurable. |

- The values resolve into a `RunOptions` record, each property named like its call without `With`. Run middleware
  reads it as `run.RunOptions`.
- A value out of range throws where it enters: `ArgumentOutOfRangeException` from the agent's constructor,
  `ArgumentException` from a settings save, `InvalidOperationException` from a run before it calls the model.

## AddTypeshift() calls {#the-chain}

`AddTypeshift()` returns a `TypeshiftBuilder`, and `TypeshiftRuntime.Create(client, typeshift => ...)` takes the same
calls ([Dependency injection](./dependency-injection.md)).

| Call | Registers | Lifetime |
|---|---|---|
| `WithStore<TStore>(replace: false)` | `TStore` as each store interface it implements ([Stores](./implementing-a-store.md#register-your-store)) | Singleton |
| `WithStore(store, replace: false)` | Your own instance, which the container never disposes | Singleton |
| `WithStore(provider => ..., replace: false)` | A store your factory builds | Singleton |
| `WithFileStore(configure, replace: false)` | The file store, as `IAgentSettingsStore`. `Folder` defaults to `typeshift` under `AppContext.BaseDirectory` | Singleton |
| `WithProviderConnector<T>()` | The `IChatProviderConnector` that builds clients from provider documents ([The connector](./models.md#the-connector)) | Scoped |
| `WithDefaultProvider(key)` | The provider of runs that name none ([Use several providers](./models.md#use-several-providers)) | |
| `WithDefaultProviderResolver<T>()` | The `IDefaultProviderResolver` that picks a provider document per run ([A default provider per run](./models.md#a-default-provider-per-run)) | Scoped |
| `WithOptions(options => ...)` | `TypeshiftOptions`, below | Singleton |
| `WithConversationTracker<TId>()` | The tracker of one id type, needed for value types under [Native AOT](./native-aot.md#trackers-of-value-type-ids) | Singleton |
| `WithApprovalRule<T>()` | One more `IToolApprovalRule` ([Approval rules](./tool-approval.md#approval-rules)) | Scoped |
| `WithRunMiddleware<T>()` | One more `IRunMiddleware` ([Wrap every run](./middleware.md#wrap-every-run)) | Scoped |
| `WithToolMiddleware<T>()` | One more `IToolMiddleware` ([Wrap every tool call](./middleware.md#wrap-every-tool-call)) | Scoped |
| `WithMcpToolProvider<T>()` | The `IMcpToolProvider` behind `UseMcpServer` ([MCP servers](./toolsets.md#mcp-servers)) | Scoped |
| `WithConsoleTrace(writer = null)` | A trace of each run, one line per step ([Runs in the console](./observability.md#runs-in-the-console)) | Singleton |
| `Services` | The `IServiceCollection`, for anything else, such as logging | |

- A second store for the same interface throws unless it passes `replace: true`. So does a second connector,
  default provider or resolver that differs from the first.
- Middleware wraps in registration order: the first registered is the outermost.
- Each `WithOptions` call changes the same options:

| Option | Default | Does |
|---|---|---|
| `PersistAllConversations` | `false` | Stores runs without a conversation id under a new id ([Keeping every conversation](./conversations.md#keeping-every-conversation)) |
| `NewConversationIds<TId>(create)` | A version 7 `Guid` | Creates those ids |
| `StoreFailure` | `FailRun` | `ContinueRun` returns the answer when the store fails to append a step |
| `LiveUpdates` | `PublishInterval` 100 ms, `MaxPendingUpdates` 256 | How runs publish [live updates](./conversations.md#live-updates) |
| `ProviderClientIdleTime` | 10 minutes | How long an unused client of a provider document lives |
| `ClassifyModelFailure` | none | Tells the model policy the kind of an exception Typeshift doesn't know |

`AddTypeshift()` registers these by itself, for your project and every project it references:

| Service | Lifetime |
|---|---|
| Each toolset and agent | Singleton |
| `AgentHost<TAgent>` per agent | Transient. Resolving it from the root provider throws |
| `IAgentHost`, keyed by the agent's kind | Transient |
| `ITypeshiftRuntime` | Singleton |
| `ConversationTracker<TId>` of any id type | Singleton |
| The JSON contexts of each assembly | Singleton |

Without a store, settings, conversations and decisions live in memory, and the first save logs a warning.

## The runtime

`ITypeshiftRuntime`, from `AddTypeshift()` or `TypeshiftRuntime.Create`.

| Member | Does |
|---|---|
| `TypeshiftRuntime.Create(client, configure = null)` | Creates a runtime without a container. `client` serves runs that name no provider, and `configure` takes [the chain](#the-chain). |
| `CreateHost<TAgent>()` | Creates a host with a scope of its own. Dispose it. |
| `CreateHost(Type)`, `CreateHost(string kind)` | The same, as an `IAgentHost` ([Pick an agent by name](./dependency-injection.md#pick-an-agent-by-name)). Throws `ArgumentException` for an unknown agent. |
| `Agents` | Each agent as an `AgentInfo`: `Type`, `Name`, `Kind`, `Description`, `SwitchableTools`. |
| `Toolsets` | Each toolset as a `ToolsetInfo`: `Type`, `DisplayName`, `Tools`, each with `Name`, `Description`, `IsReadOnly`, `RequiresApproval`. |
| `Services` | The root services, for singletons such as a `ConversationTracker<TId>`. |
| `DisposeAsync()`, `Dispose()` | Disposes a runtime from `Create` and its singletons, but not the client. A container's runtime ignores it. |

## The agent host

`AgentHost<TAgent>` runs one agent. `IAgentHost` has the same members without the agent's type or its generated
`Settings`, and its copies are `IAgentHost`s too. Every async member takes
`CancellationToken cancellationToken = default` last.
[Errors at run time](./diagnostics.md#errors-at-run-time) lists what they throw.

### Runs

Every member here but `CreateChatClientAsync(ChatOptions)` also has a generated overload that takes
`Settings? settings = null` before the token ([Settings](./settings-and-stores.md#settings-layering)).

| Member | Returns | Does |
|---|---|---|
| `RunAsync(input)` | `Task<ChatResponse>` | Runs on a `string` or a `ChatMessage`. |
| `RunAsync<TResult>(input)` | `Task<ChatResponse<TResult>>` | Asks for JSON of `TResult`, typed in `Result` ([Get a typed answer](./running-agents.md#structured-output)). |
| `RunStreamingAsync(input)` | `StreamingRun` | Streams the updates. It runs as you read it, once ([Streaming](./running-agents.md#streaming)). |
| `RunStreamingAsync<TResult>(input)` | `StreamingRun<TResult>` | Streams, then gives the typed result. |
| `ResumeAsync()`, `ResumeStreamingAsync()` | `Task<ChatResponse>`, `StreamingRun` | Continues an interrupted run or answered decisions ([Resuming](./conversations.md#resuming)). |
| `RetryAsync()`, `RetryStreamingAsync()` | `Task<ChatResponse>`, `StreamingRun` | Also continues a run that failed or was cancelled ([Retrying a failed run](./conversations.md#retrying-a-failed-run)). |
| `AnswerAsync(answers)`, `AnswerStreamingAsync(answers)` | `Task<ChatResponse>`, `StreamingRun` | Records answers to decisions, then continues once none is open ([Approving or rejecting](./tool-approval.md#approving-or-rejecting)). |
| `ResolveOptionsAsync()` | `Task<ChatOptions>` | The run's layered options and tools, without running. |
| `CreateChatClientAsync()`, `CreateChatClientAsync(ChatOptions)` | `Task<IChatClient>` | The agent as an [IChatClient](./running-agents.md#the-raw-path). `IAgentHost` has only the second. |

Resume, retry and answer have `<TResult>` forms as well, which return `ChatResponse<TResult>` or
`StreamingRun<TResult>`.

### Settings members

Generated for each agent, so `IAgentHost` doesn't have them. They work on the agent's own settings, or on those
under the host's settings id ([An agent's own settings](./settings-and-stores.md#an-agent-s-own-settings)).

| Member | Returns | Does |
|---|---|---|
| `LoadSettingsAsync()` | `Task<Stored<Settings>>` | The stored settings and their `Version`, or empty settings at version 0. Layers nothing. |
| `SaveSettingsAsync(settings, loadedVersion)` | `Task<long>` | Saves if the stored version is still `loadedVersion` and returns the new one. Throws `StoreConflictException` otherwise. |
| `UpdateSettingsAsync(update)` | `Task<Stored<Settings>>` | Loads, applies `update` and saves, again on a conflict, up to ten times. |

### Copies

Each returns a copy of the host in the same scope, with the host's ids and earlier choices. The host itself stays as
it was.

| Member | The copy's runs |
|---|---|
| `WithSettingsId<TId>(id)` | Load and save settings under `id`. The id's type picks the store. |
| `WithConversationId<TId>(id)` | Store and continue the conversation `id`. |
| `WithProvider<TProviderId>(key)` | Run on that provider, over code and settings ([Choosing at the call site](./models.md#choosing-at-the-call-site)). |
| `WithProvider(ChatProvider)` | Run on a [provider document](./models.md#provider-documents). |
| `WithModel(string)` | Ask for that model. |
| `WithModelPolicy(ModelPolicy)` | Use that [model policy](./models.md#the-model-policy). Experimental. |

`TId` is any type that isn't nullable. For a nullable value type such as `Guid?`, the overload takes its value.

### Conversation and decisions

These need a conversation id and start no run.

| Member | Returns | Does |
|---|---|---|
| `LoadConversationAsync()` | `Task<IReadOnlyList<ConversationEntry>>` | Every stored entry, in order ([What is stored](./conversations.md#what-is-stored)). |
| `GetDecisionsAsync()` | `Task<ConversationDecisions>` | `Open` decisions, `CanResume`, `Standing` approvals and the `Mode`. |
| `RecordAnswersAsync(answers)` | `Task<ConversationDecisions>` | Records answers without continuing. |
| `CancelDecisionsAsync()` | `Task<ConversationDecisions>` | Withdraws open decisions and answers no run has started on. |
| `SetModeAsync(AgentMode)` | `Task` | Switches the conversation's mode from its next run. |
| `RevokeStandingApprovalAsync(tool, server = null)` | `Task` | Withdraws a standing approval. |

### Properties and disposal

| Member | Is |
|---|---|
| `Agent` | The agent singleton, with `Name`, `Description` and `ModelPolicy`. A `TAgent`, or an `Agent` on `IAgentHost`. |
| `Services` | The scope the host's runs resolve from. Copies share it. |
| `DisposeAsync()`, `Dispose()` | Disposes the scope of a host from `CreateHost`, once for the host and all its copies. An injected host owns nothing. A run after that throws `ObjectDisposedException`. |

Prefer `await using`: `Dispose()` throws when a scoped service is only `IAsyncDisposable`.

## Generated members

Typeshift adds these to your agents and toolsets when you build. Members hidden from code completion are plumbing,
and this page leaves them out.

### Settings

Every agent gets a nested `Settings` record that holds exactly what you marked configurable. Each member is nullable,
and `null` keeps the layer below ([Settings](./settings-and-stores.md#settings-layering)).

| Declaration | Member |
|---|---|
| `WithChatOptions().Configurable(o => o.ModelId)` | `Provider`, of the agent's provider key type, and `string? Model` |
| `WithChatOptions().Configurable(o => o.X)` | `X`, such as `float? Temperature` |
| `WithRunOptions().Configurable(r => r.X)` | `X`, such as `int? MaxToolIterations` |
| `WithRunOptions().Configurable(r => r.SummaryModel)` | `SummaryProvider` and `string? SummaryModel` |
| A tool with configurable settings | `{Tool}`, its [overrides record](#overrides-records), never null |
| `UseToolset<T>().Configurable(t => t.X)` | `bool? XEnabled` |

A name that's already taken, such as a tool named `kind`, gets a `Tool` suffix. The record is also what a store
keeps:

| Member | Is |
|---|---|
| `static string Kind` | The key stores use: `WithStorageKind`, or the class name. Two agents of one kind is [TSH022](./diagnostics.md#tsh022). |
| `static int SchemaVersion` | 1, or what `WithSchemaVersion` sets. |
| `Serialize()` | Writes the record as JSON. |
| `static Deserialize(string json)` | Reads it back. Throws `JsonException` for a newer schema version. |

### Configure methods

For each tool it offers that has a settings record, an agent gets a private `Configure{Tool}()`. It returns a builder
with a `With{Member}(value)` for each settable member, configurable or not, such as
`ConfigureSearchTickets().WithLimit(5)`. The values apply over the record's defaults for every run of the agent. A
tool the agent doesn't offer has no such method, so configuring it doesn't compile.

### Overrides records

A tool with a configurable member gets a `{Tool}Overrides` record, nested in its toolset or, for a tool of the
agent's own, in the agent, such as `TicketToolset.SearchTicketsOverrides`.

- It has one nullable `init` property per configurable member. A member named like one of the record's own, such
  as `ApplyTo`, gets a `Value` suffix, while the JSON keeps the name.
- A toolset with configurable settings must be as accessible as any public agent that offers it
  ([TSH006](./diagnostics.md#tsh006)).

### ToolNames

Each toolset, and each agent with tools of its own, gets a nested `public static class ToolNames` with a
`const string` per tool. `TicketToolset.ToolNames.CloseTicket` is `"close_ticket"`, and it works in patterns and
`switch` arms. A member of yours named `ToolNames` is [TSH018](./diagnostics.md#tsh018).

`ToolList<TToolset>` gets a property per tool too, such as `t.CloseTicket`, which `Include`, `Exclude`,
`RequiresApproval` and `Configurable` pick from.

## Related

- [Agents](./defining-agents.md): declaring an agent, and the rules for the constructor.
- [Tools](./toolsets.md): toolsets, parameters and tool settings.
- [Dependency injection](./dependency-injection.md): registering Typeshift and injecting the host.
- [Running agents](./running-agents.md): runs, streaming and structured output.
