# Plan: a default provider resolved for each run

Rulings on this plan's owner calls are in `plans/default-provider/decisions.md`; they win over the text below. In
short: 7.1 is **default** (as written), 7.2 is **keep alpha.8's behavior**, so S3 (6.3), the D89 amendment (5.4) and
the Breaking line of 5.5 are not built.

The user's item 1: "Allow configuring a runtime-resolved `ChatProvider` as the default provider, so agents
automatically use the dynamically configured provider without requiring explicit `.WithProvider()` calls."

Outcome in one line: a scoped `IDefaultProviderResolver`, registered with
`AddTypeshift().WithDefaultProviderResolver<TResolver>()`, names the provider document of every run that names no
provider; it is asked at most once per run, its answer serves every agent of the run that names none (sub-agents,
handoffs, the summary), null leaves the run to today's default provider, and nothing of alpha.8 changes for an app
without a resolver. Additive, no generator change, no stamp change, no diagnostic.

All line numbers are against `main` at `d05279f`. Paths are relative to `/home/user/Typeshift`.

## 1. Code map

### 1.1 Where a run decides its provider today

| Where | What it does |
|---|---|
| `src/Typeshift/Hosting/AgentHost.cs:33-36` | The host's call-site fields `_provider` (`ProviderId?`), `_model`, `_policy`. |
| `src/Typeshift/Hosting/AgentHost.cs:187-196`, `:214-220` | `WithProvider<TProviderId>(key)` (a derived `ChatProvider` re-routes to the document overload, D88 trap) and `WithProvider(ChatProvider)` (blank `Kind` is an `ArgumentException`); both copy the host with a `ProviderId`. |
| `src/Typeshift/Hosting/AgentHost.cs:1429-1430` | `OwnRun`: the `RunHandover` of a run the host's own members start; carries `_provider` and `_policy`. |
| `src/Typeshift/Hosting/AgentHost.cs:1548-1604` | `RunAsync` / `RunStreamingAsync`: `Start.TakeAsync` claims and loads the conversation (may pass the run to the `answering` host), then `ResolveRunAsync`, then `CreateChatClientAsync`. Claim freed in `finally`. |
| `src/Typeshift/Hosting/AgentHost.cs:1656-1687` | `ResolveRunAsync`: calls `ResolveOptionsCoreAsync(handover.SettingsId, settings, handover.Provider, handover.Policy, ct)`, copies the rest of the handover into the options. |
| `src/Typeshift/Hosting/AgentHost.cs:945-946`, `:1329-1330` | Raw path: `ResolveOptionsAsync` and the internal overload `Generated/AgentRuns.cs:441,457` calls; both pass the host's own `_provider`, `_policy`. |
| `src/Typeshift/Hosting/AgentHost.cs:1336-1414` | **The resolution.** `:1348-1352` code's options, `Provider = Agent.Provider`; `:1355-1358` settings layers (code, own stored, settings id, run; D27); `:1360-1365` a handed provider replaces `Provider`, sets `HandedProvider`, nulls `SummaryProvider`; `:1367-1371` a handed policy; `:1373` the host's model; **`:1374` `options.Provider ??= ChatClients.DefaultProvider(_services)`** (the static default, D63); `:1377-1378` a document's `Model` answers a run that names none; `:1380-1390` `Layers`, `RunOptions`. |
| `src/Typeshift/Hosting/AgentHost.cs:1146-1235` | `CreateChatClientAsync(options)`: `GetClientsAsync`, then `EnsureServedAsync`, then the pipeline (`ModelPolicyChatClient` innermost, `:1185-1193`), `LogEvents.RunResolved` at `:1199-1205`. |
| `src/Typeshift/Hosting/AgentHost.cs:1240-1292` | `GetClientsAsync`: takes the client of the run's own provider (`:1247`), of each policy fallback (`:1250-1256`), and of a summary provider once the run can compact (`:1260-1265`); refuses a client with its own tool loop (`:1284-1290`). |
| `src/Typeshift/Hosting/AgentHost.cs:1297-1307` | `EnsureServedAsync`: skips when both provider and policy were handed, else `ReachableProviders.EnsureServedAsync`. |
| `src/Typeshift/Hosting/ReachableProviders.cs:10-38` | For each agent the run may reach (`Reach`, `:41-60`): resolve its provider without the call site (`:23-28`) and check it is served; unless a policy was handed, check its declared policy's provider fallbacks (`:30-36`). |
| `src/Typeshift/Hosting/ReachableProviders.cs:63-85` | `ResolveAsync`: code's provider, stored layers only if `StoresProvider`, then **`:83` `options.Provider ??= ChatClients.DefaultProvider(services)`**. |
| `src/Typeshift/Hosting/ChatClients.cs:15-35` | `GetAsync`: a `ProviderDocument` goes to `ProviderClients`, a key to the keyed client, null to the client registered for every agent; no model and no `DefaultModelId` throws `NoModel`. |
| `src/Typeshift/Hosting/ChatClients.cs:39-42` | `EnsureServed`: checks keys only; a document counts as served. |
| `src/Typeshift/Hosting/ChatClients.cs:46-47` | `DefaultProvider(services)`: `TypeshiftOptions.DefaultProvider`, the key `WithDefaultProvider` named, or null. |
| `src/Typeshift/Hosting/ChatClients.cs:50-65` | `GetRegistered` and `NoDefault(what, model)`: the message "…, which names no provider, and no default provider is registered: …". |
| `src/Typeshift/Hosting/ChatClients.cs:68-83` | `NotServed`: lists registered keys, says when the key is the default provider's. |
| `src/Typeshift/Hosting/ProviderId.cs:119-143` | `ProviderId`, `ProviderId<T>` (a key with its type), `ProviderDocument` (text = `Name ?? Kind`, never the key). |
| `src/Typeshift/Hosting/ProviderClients.cs:20-48`, `:82-110` | One client per equal document; connector resolved from the run's scope on a miss; concurrent equal documents share one connect; a failed connect is forgotten; missing connector message "a document the run was handed, since no IChatProviderConnector is registered". |
| `src/Typeshift/Hosting/IAgentHost.cs:163-173` | `RunHandover` (internal record): settings id, conversation, claim, format, handoffs, entries, caller, retries, `Provider`, `Policy`. |
| `src/Typeshift/Hosting/ResolvedChatOptions.cs:14-24`, `:141-162` | `Provider`, `SummaryProvider`, `HandedProvider`, `HandedPolicy`; `Clone` copies every property by hand (`ResolvedChatOptionsTests` guards it). |
| `src/Typeshift/Agents/SubAgentFunction.cs:38-48` | A sub-agent's handover: caller's settings id, `HandedProvider`, `HandedPolicy`, not the caller's model (D33, D87). |
| `src/Typeshift/Conversations/ConversationChatClient.cs:582-593` | Raw path `TakeAsync` handover (passes the run on to the answering agent). |
| `src/Typeshift/Conversations/ConversationChatClient.cs:665-674` | A handoff's handover: `HandedProvider`, `HandedPolicy` (D34, D87). |
| `src/Typeshift/Compaction/Compaction.cs:255-288` | `TrySummarizeAsync`: the summary runs on `SummaryProvider ?? run.ServingProvider` (the run's own pair, which a fallback may have moved). |
| `src/Typeshift/Hosting/AgentRun.cs:42-49`, `:121`, `:127`, `:132-136` | Public `Provider` (the resolved `ProviderId.Value`), `ResolvedProvider`, `ServingProvider`; private `Read<TId>` behind `TryGetSettingsId`. |
| `src/Typeshift/Hosting/ModelPolicyChatClient.cs:62,73`, `:344-366` | A run's pair starts on `run.ResolvedProvider`; `RunClients` holds every client taken at the start. |
| `src/Typeshift/Hosting/ModelPolicy.cs:201-256`, `:270-280` | `FallbackToModel`, `FallbackToProvider`, `FallbackTo`; `ProviderOf` tells a document from a key; `ModelRule.Provider`. |
| `src/Typeshift/DependencyInjection/TypeshiftBuilder.cs:228-248` | `WithProviderConnector<T>()`: scoped, same class again is a no-op, another (also one the app registered itself) throws "names a second provider connector". The pattern to copy. |
| `src/Typeshift/DependencyInjection/TypeshiftBuilder.cs:284-309` | `WithDefaultProvider(key)`: refuses a `ChatProvider`, a second other key throws. |
| `src/Typeshift/DependencyInjection/TypeshiftOptions.cs:86-87` | `internal ProviderId? DefaultProvider`. |
| `src/Typeshift/Generated/ModuleRegistration.cs:60-75` | `CreateRuntime`: `TypeshiftRuntime.Create(client, configure)` registers `client` as the singleton `IChatClient` (the default client), then runs `configure` on the chain. Not touched. |
| `src/Typeshift/Telemetry/Telemetry.cs:33-35` | `typeshift.provider` span tag = `options.Provider?.ToString()` (a document's `Name ?? Kind`). |
| `src/Typeshift/Telemetry/LogEvents.cs:83` | `RunResolved` (id 10, Debug): agent, model, provider, client type, layers. Highest id is 17. |

### 1.2 Summary of today's flow

A host run claims the conversation, resolves options (layers, call site, then `?? static default`), takes every client
it may use (own, policy fallbacks, summary), checks every reachable agent's provider (`ReachableProviders`, each
`?? static default`), then builds the pipeline. Sub-agents and handoffs get only the call site's provider and policy
through `RunHandover`; each otherwise resolves its own provider, falling to the static default.

## 2. Design

### 2.1 Shapes weighed

| Shape | Verdict |
|---|---|
| **A. A scoped interface the app implements, `IDefaultProviderResolver`, registered on the chain** | **Chosen.** Async with cancellation, so it loads from a database; resolved from the run's scope (D25), so it reads the current customer or tenant a request's middleware or a job filled (D76); one class per app, like the connector (D88); a request object grows by members without breaking (D91). Same shape as `IChatProviderConnector`, `IMcpToolProvider`, `IToolApprovalRule`. |
| B. A delegate on the chain or on `TypeshiftOptions`, `Func<IServiceProvider, CancellationToken, ValueTask<ChatProvider?>>` | Rejected. Service location by hand inside a singleton option; a `Func` is a valid `TProviderId`, so `WithDefaultProvider(lambda)` would bind to the key overload for a typed lambda; harder for an app to test. `ClassifyModelFailure` is a pure function, this needs scoped services. |
| C. A scoped `ChatProvider` registration (`services.AddScoped<ChatProvider>(sp => ...)` or under a well-known key) | Rejected. A DI factory is synchronous: no async load, no cancellation, no settings id; "none" has no clean spelling. |
| D. A default-body member on `IChatProviderConnector` (`GetDefaultAsync`) | Rejected. Two jobs with different lifetimes in one class: the client outlives the request and must be built from the document alone, the choice is per request. |
| E. A scoped holder the app's request middleware fills (`RunProviders.Current = document`) | Rejected. Every entry point (request, job, hub) must fill it: the call site's burden moved, and a forgotten fill silently runs on the house default. |

Further choices, decided:

- **Default, not override.** The resolver answers only a run whose layers name no provider: the call site, the run's
  settings, the settings under the settings id, the agent's own stored settings and its code win, as they win over the
  default provider today (D63: "If they want to use the default provider on purpose, use the default provider"). A
  user's stored pick (`Settings.Provider`) keeps working. The override reading is owner call 7.1.
- **Documents only.** It returns `ChatProvider?`. A per-tenant pick among keyed clients is a document too (the
  connector builds it and `ProviderClients` keeps it); a key result would need a union type. Additive later as a
  default-body member if ever asked.
- **Null leaves the run to the default provider of D63**: the key `WithDefaultProvider` names, else the client
  registered for every agent, else it throws as today (with the resolver named). An app picks strictness by what it
  registers: strict bring-your-own-key registers no static default; a house fallback registers one. Throwing on null
  was weighed: it forces the house account into a document too and breaks `TypeshiftRuntime.Create(client)` apps.
- **Once per run, on first need.** The run that was handed no default creates a per-run holder; the first agent of the
  run that takes the default asks the resolver, the rest of the run (sub-agents, handoffs, the summary) shares the
  answer through `RunHandover`. The start-of-run check (`ReachableProviders`) resolves every reachable agent's
  provider, so a need shows at the start and a null with no static default fails the run before it stores anything.
  A run whose agents all name keys never asks it (an internal job in a scope without a customer keeps working).
  Asking per agent was weighed: N calls, and the start check would call it per reached agent; the standing answer is
  that a run's provider serves the run.
- **No cache across runs in Typeshift.** Each run asks again; the client is what is expensive, and `ProviderClients`
  already keeps one per equal document (D88). Caching the load is the app's (it knows when a key rotates).
- **Lifetime: scoped**, resolved from the services of the run that first needs it, which for sub-agents and handoffs
  is the same scope (`use.Host(caller.Services)`, `handoff(services)`).
- **A second resolver throws**, the same class again is a no-op, one the app registered itself counts (exactly the
  connector's rule, `TypeshiftBuilder.cs:228-248`). The resolver and `WithDefaultProvider(key)` coexist: no conflict.
- **Stable, not `[Experimental]`.** The surface is two members and a request class that grows by members; the user
  asked for the feature for the beta.
- **No new log event, no new span tag.** `RunResolved` and `typeshift.provider` already name a document by
  `Name ?? Kind`; `AgentRun.Provider` is the document.
- **`TypeshiftRuntime.Create(client)` gets no new overload.** Its `client` is the default client, which answers the
  runs the resolver names no document for; a strict console app's resolver throws instead of returning null.

### 2.2 Public API (exact)

New file `src/Typeshift/Hosting/IDefaultProviderResolver.cs`:

```cs
namespace Typeshift;

// D92: the app's one class that names the provider of a run that names none, such as the account of the customer a
// request is for; asked once for a run, from its scope
/// <summary>
/// Names the provider document of each run that names no provider at its call site, in the agent's settings or in its
/// code, such as the account of the customer a request is for. Register yours with
/// <c>AddTypeshift().WithDefaultProviderResolver&lt;TResolver&gt;()</c>. Typeshift resolves it from the services of the
/// run, so it may read what the run's scope holds, and asks it at most once for a run: the run's sub-agents, the agents
/// it hands off to and its summary take the same answer where they name no provider. Your
/// <see cref="IChatProviderConnector"/> turns the document into a client, kept for every equal document.
/// More in the guide:
/// <see href="https://weboost-at.github.io/Typeshift/guide/models#the-default-provider">The default provider</see>.
/// </summary>
public interface IDefaultProviderResolver
{
    /// <summary>
    /// Returns the provider document of the run, or null to leave the run to the default provider: the key
    /// <c>WithDefaultProvider</c> names, or else the client registered for every agent. An exception fails the run
    /// before it stores anything.
    /// </summary>
    /// <param name="request">The run that asks: its agent and its settings id.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>The document, or null for the default provider.</returns>
    ValueTask<ChatProvider?> ResolveAsync(DefaultProviderRequest request, CancellationToken cancellationToken);
}
```

New file `src/Typeshift/Hosting/DefaultProviderRequest.cs`:

```cs
/// <summary>
/// The run an <see cref="IDefaultProviderResolver"/> names a provider for.
/// </summary>
public sealed class DefaultProviderRequest
{
    internal DefaultProviderRequest(Agent agent, StoreId? settingsId);

    /// <summary>
    /// The agent of the run that asks: the one your code runs, or the one that answers its conversation in its place.
    /// Its sub-agents and the agents it hands off to take the same answer.
    /// </summary>
    public Agent Agent { get; }

    /// <summary>
    /// Reads the settings id the run's host was given with <c>WithSettingsId</c>, the id of a customer for example.
    /// </summary>
    /// <param name="id">The id, when the run has one of <typeparamref name="TId"/>.</param>
    /// <typeparam name="TId">The id's type, as <c>WithSettingsId</c> was given it.</typeparam>
    /// <returns>Whether the run has a settings id of that type; false without one, or with another type.</returns>
    public bool TryGetSettingsId<TId>([MaybeNullWhen(false)] out TId id) where TId : notnull;
}
```

- Internal constructor, as `AgentRun`'s: an app tests its resolver through a run (`TypeshiftRuntime.Create` over a
  scripted client), as it tests middleware.
- Move `AgentRun.Read<TId>` (`AgentRun.cs:132-136`) to an internal static `StoreId.TryRead<TId>(StoreId? stored,
  out TId id)` in `Storage/StoreId.cs` and call it from both (no duplicated helper).

Added to `src/Typeshift/DependencyInjection/TypeshiftBuilder.cs`, after `WithDefaultProvider` (`:309`):

```cs
// D92: the app's one resolver, scoped as the connector is (D88); a second one throws, as a second connector does
/// <summary>
/// Registers the class that names the provider document of each run that names no provider, scoped: Typeshift resolves
/// it from the services of the run, at most once for a run, and runs that it names none for go to the default
/// provider. An app has one resolver: the same class again changes nothing, and another throws.
/// More in the guide: <see href="https://weboost-at.github.io/Typeshift/guide/models#the-default-provider">The
/// default provider</see>.
/// </summary>
/// <typeparam name="TResolver">The resolver.</typeparam>
/// <returns>The same chain.</returns>
/// <exception cref="InvalidOperationException">Another default provider resolver is registered.</exception>
public TypeshiftBuilder WithDefaultProviderResolver<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TResolver>()
    where TResolver : class, IDefaultProviderResolver
```

Body: a copy of `WithProviderConnector`'s (`:232-247`) over `IDefaultProviderResolver`, with
`_services.AddScoped<IDefaultProviderResolver, TResolver>()`. The guide links point at `models#the-default-provider`
(exists today); the docs slice that adds the resolver's own section moves them to its anchor (see 5.1).

Lines `PublicApi.verified.txt` gains (the received file sorts them; nothing else may change):

```
public sealed class Typeshift.DefaultProviderRequest
public Typeshift.Agent Typeshift.DefaultProviderRequest.Agent { get; }
public bool Typeshift.DefaultProviderRequest.TryGetSettingsId<TId>(out TId id) where TId : notnull
public interface Typeshift.IDefaultProviderResolver
abstract System.Threading.Tasks.ValueTask<Typeshift.ChatProvider?> Typeshift.IDefaultProviderResolver.ResolveAsync(Typeshift.DefaultProviderRequest request, System.Threading.CancellationToken cancellationToken)
public Typeshift.TypeshiftBuilder Typeshift.TypeshiftBuilder.WithDefaultProviderResolver<TResolver>() where TResolver : class, Typeshift.IDefaultProviderResolver
```

**Additive against alpha.8:** two new types and a new method on the sealed `TypeshiftBuilder`; no member of an
existing interface, record or `Typeshift.Generated` type changes. `GeneratedContract.verified.txt` does not change and
`KnownTypes.StampVersion` stays 25: nothing under `src/Typeshift/Generated` or `src/Typeshift.Generators` is touched.
Package validation against 0.1.0-alpha.8 passes. No diagnostic is added or changed: TSH029 (storable provider id
types), TSH006 and TSH041 (dropped host copies) concern keys an agent names and host copies, neither of which this
touches; the chain call needs no analyzer check, as `WithProviderConnector` has none.

### 2.3 Internal changes

New `src/Typeshift/Hosting/RunDefaultProvider.cs`:

```cs
// D92: the default provider of one run: the document the app's resolver names for it, else the default provider
// (D63). Asked at most once for the run, when an agent of it first takes the default; its sub-agents and the agents it
// hands off to share it through their handover. A resolution that failed or was cancelled is not kept
internal sealed class RunDefaultProvider(Agent agent, StoreId? settingsId)
{
    public Task<ProviderId?> GetAsync(IServiceProvider services, CancellationToken ct);
}
```

`GetAsync`:
1. `services.GetService<IDefaultProviderResolver>()` is null: return `ChatClients.DefaultProvider(services)`.
2. Else, under a `Lock`, return the kept task when it is neither faulted nor cancelled, else start and keep
   `ResolveAsync`: `await resolver.ResolveAsync(new DefaultProviderRequest(agent, settingsId), ct)`, with
   `ConfigureAwait(false)` (CA2007).
3. Null: `ChatClients.DefaultProvider(services)`. A document whose `Kind` is null or white space: throw E2 (3.2).
   Else `new ProviderDocument(document)`.
4. A waiter other than the starter awaits the kept task with `.WaitAsync(ct)`.

Edits:

| File | Change |
|---|---|
| `Hosting/AgentHost.cs:1336-1341` | `ResolveOptionsCoreAsync` gains `RunDefaultProvider? defaults` before `ct`. `:1330` passes null; `ResolveRunAsync` (`:1661-1666`) passes `handover.Default`. |
| `Hosting/AgentHost.cs:1374` | Replace with `options.Default = defaults ??= new RunDefaultProvider(Agent, settingsId);` then `options.Provider ??= await defaults.GetAsync(_services, ct).ConfigureAwait(false);`. The document-model line `:1377` then covers a resolved document unchanged. Comment cites D92 beside D63. |
| `Hosting/AgentHost.cs:1297-1307` | `EnsureServedAsync` passes `resolved.Default` to `ReachableProviders.EnsureServedAsync`. |
| `Hosting/ReachableProviders.cs:10-17`, `:63-68`, `:83` | Both methods take the `RunDefaultProvider`; `:83` becomes `options.Provider ??= await defaults.GetAsync(services, ct).ConfigureAwait(false);`. Comment `:3-7`: "else the run's default (D92)". |
| `Hosting/IAgentHost.cs:163-173` | `RunHandover` gains `RunDefaultProvider? Default = null` last; its comment names it. |
| `Hosting/ResolvedChatOptions.cs:14-24`, `:141-162` | `public RunDefaultProvider? Default { get; set; }` with a D92 comment, and its line in `Clone`. |
| `Agents/SubAgentFunction.cs:40-48` | `Default: options.Default`; comment names D92. |
| `Conversations/ConversationChatClient.cs:582-593`, `:665-674` | `Default: options.Default` in both handovers. |
| `Hosting/ChatClients.cs:59-65` | `NoDefault` takes `services`; when `services.GetService<IDefaultProviderResolver>()` is not null it inserts the resolver clause (E1). The text without a resolver stays byte for byte (asserted at `ChatClientResolutionTests.cs:~140-155`). |
| `Hosting/AgentRun.cs:42-49` | `Provider` docs: "…or the `ChatProvider` document the call site handed the run or your `IDefaultProviderResolver` named for it." |
| `Hosting/ChatProvider.cs:6-16`, `Hosting/IChatProviderConnector.cs:61-71` | Summaries name the resolver as the other way a document reaches a run. |
| `DependencyInjection/TypeshiftBuilder.cs:267-274` | `WithDefaultProvider` summary: "…serves every run that names none and that your `IDefaultProviderResolver`, when registered, names no document for." |
| `Hosting/AgentHost.cs:199-207`, `:1121-1145` | `WithProvider(ChatProvider)` summary: the call site's document wins and the resolver is not asked. `CreateChatClientAsync` `<exception>`: "no provider while your resolver named none and no default provider is registered". |

Not touched: the generator, `ModuleRegistration`, `TypeshiftOptions`, `ProviderClients`, `Compaction` (the summary
reads `run.ServingProvider`, which is the resolved document), `ModelPolicyChatClient`, telemetry.

## 3. Behavior rules

### 3.1 Rules (each a test)

- **R1. Precedence of the run's provider**, first that names one wins:
  1. the call site, `host.WithProvider(key or document)`: serves the whole run, and the resolver is never asked;
  2. the run's `Settings.Provider`; 3. settings under the settings id; 4. the agent's own stored settings (D27);
  5. the agent's code, `WithChatOptions().WithProvider(key)`;
  6. **the resolver's document**;
  7. the key `WithDefaultProvider(key)` names; 8. the client registered for every agent (`AddChatClient`,
     `TypeshiftRuntime.Create(client)`);
  9. none: throws E1.
- **R2. Model precedence unchanged:** call site, run settings, settings id, own stored, code, then the run's document's
  `Model` (handed or resolved), then the client's `ChatClientMetadata.DefaultModelId`, else `NoModel`. So an agent
  that names `WithModel` in code asks the customer's provider for that model; the docs say to leave the model to the
  document or make it configurable for such agents.
- **R3. At most once per run.** A run and every agent it reaches through sub-agents and handoffs ask the resolver at
  most once, from the scope of the run; each later run asks again.
- **R4. Only on need.** A run whose agent and every reachable agent name a provider, or that was handed one at its call
  site, never asks it.
- **R5. Request contents.** `Agent` is the agent of the run that created the holder: the host's agent, or the agent
  that answers the conversation in its place (D34). `TryGetSettingsId<TId>` reads the run's settings id typed (a
  sub-agent's run has its caller's, D33).
- **R6. Null** leaves every agent of the run that takes the default to rules 7-9.
- **R7. Sub-agents** that name no provider run on the run's resolved document with their own model (R2); a sub-agent
  that names a key keeps it. **Handoffs** the same. A sub-agent that needs the default while its caller named a key
  makes the start check ask the resolver, so a null with no static default fails the run before it calls a model.
- **R8. Summary.** Runs on the run's provider (the resolved document) unless a `SummaryProvider` in settings names
  another; a resolved default is not a call-site provider, so it does not override `SummaryProvider` (D86, D87).
- **R9. Clients.** A resolved document gets its client from the connector through `ProviderClients`: equal documents
  share one client across runs, a rotated key is a new client (D88). No connector: E4.
- **R10. Failures happen before anything is stored.** The resolver runs inside option resolution, after the
  conversation is claimed and loaded and before the run's span, entries or client; a resolver exception, E1, E2 or E4
  leaves the conversation's entries as they were and frees the claim (`finally` at `AgentHost.cs:1566-1569`).
- **R11. Raw path.** `ResolveOptionsAsync` asks the resolver as a run does; the options carry the document as their
  provider, and `CreateChatClientAsync` with those options does not ask again.
- **R12. Observability.** `AgentRun.Provider` is the document, `typeshift.provider` and the response entries carry its
  `Name ?? Kind`, never `ApiKey`; `RunResolved` names it.
- **R13. Registration.** One resolver per app (E3); the same class twice registers it once; it is scoped; it coexists
  with `WithDefaultProvider(key)`.
- **R14. `TypeshiftRuntime.Create(client, typeshift => typeshift.WithDefaultProviderResolver<T>())`** works: the host
  from `CreateHost` has its own scope, the resolver resolves there, and the runtime's `client` answers when the
  resolver returns null.
- **R15 (only with owner call 7.2 = skip).** While a run is on a provider document, handed or resolved, and its call
  site handed no model policy, every rule of the agents' declared policies whose provider is not that document does
  not apply: `FallbackToProvider` and `FallbackTo` rules to another provider are dropped from the run's policy
  (`AgentRun.RunOptions.ModelPolicy` shows the reduced one; `Agent.ModelPolicy` stays as declared). Retries,
  `FallbackToModel`, fallbacks to that same document and the timeout apply. The start check (`GetClientsAsync`,
  `ReachableProviders`) takes and checks only the rules that apply, so a dropped fallback nothing serves no longer
  fails a customer's run at its start. A policy handed at the call site applies as given.

### 3.2 Exceptions and the words a user searches for

| # | Type | Thrown by | Message (words that always hold in bold) |
|---|---|---|---|
| E1 | `InvalidOperationException` | `ChatClients.NoDefault` when a resolver is registered | "No chat client serves {what}, **which names no provider, and no default provider is registered**, **and the default provider resolver {Type} named none for the run**: register a client for every agent with services.AddChatClient(client) or TypeshiftRuntime.Create(client), name a registered one with WithDefaultProvider(key), **or return a provider document from the resolver**. Or name the run's provider with host.WithProvider(provider), WithChatOptions().WithProvider(provider) or in the agent's settings." Without a resolver: today's text, unchanged. |
| E2 | `InvalidOperationException` | `RunDefaultProvider.GetAsync` | "The default provider resolver {Type} **named a provider document without a Kind** for the agent '{agent}': set the document's Kind, which your IChatProviderConnector switches on." |
| E3 | `InvalidOperationException` | `WithDefaultProviderResolver<T>()` | "WithDefaultProviderResolver<{T}>() **names a second default provider resolver**, and {Held or "a factory"} is registered as the IDefaultProviderResolver already: an app has one resolver. Register one of them." |
| E4 | `InvalidOperationException` | `ProviderClients.ConnectAsync` (existing, unchanged) | "…**a document the run was handed, since no IChatProviderConnector is registered**…" |
| E5 | the resolver's own | `IDefaultProviderResolver.ResolveAsync` | Reaches the caller as thrown (an `OperationCanceledException` for the caller's token included). |

`{Type}` is `TypeNames.Of(resolver.GetType())` (`Storage/StoreAccess.cs:172`).

## 4. Tests

All in `tests/Typeshift.Tests` unless noted, following `AGENTS.md` "Tests" (names, AAA comments, one assertion per
statement, `Data` catalog, `Ct`, gates). The first test of each new message asserts the whole message.

### 4.1 Support (new or extended)

- `Hosting/Support/Resolvers.cs` (new): `DocumentResolver` (returns the document a test sets on a shared
  `ResolvedProviders` singleton, counts calls, records each `DefaultProviderRequest`'s agent name and
  `TryGetSettingsId<int>`/`<Guid>` result); `NoneResolver` (returns null, counts); `FailingResolver` (throws
  `InvalidOperationException(Reason)`); `GatedResolver` (waits on a `TaskCompletionSource` gate with the token, for the
  holder's concurrency test); `TenantResolver` (reads a scoped holder the test fills through `host.Services`).
- `Hosting/Support/DefaultProviderAgents.cs` (new): `TenantAgent` (no provider, no model); `TenantModelAgent` (no
  provider, `WithModel(Model)`); `TenantLeadAgent` (no provider, `UseAgent<TenantHelperAgent>()`);
  `TenantHelperAgent` (no provider, own model); `KeyedTenantLeadAgent` (names `"scripted"`,
  `UseAgent<TenantHelperAgent>()`); `TenantFrontAgent` (no provider, `UseHandoff<TenantBackAgent>()`);
  `TenantBackAgent` (no provider, own model); `TenantCompactingAgent` (no provider, `WithMaxInputTokens`, for the
  summary). Reuse `ModelOnlyAgent`, `VendorAgent`, `PolicyAgent`, `CountingConnector`, `Connections`,
  `CustomerProvider` where they fit.

### 4.2 `Hosting/DefaultProviderResolverTests` (new, `HostTestBase`, `_register` hook as `ChatClientResolutionTests`)

- `Given_A_Resolver_A_Run_That_Names_No_Provider_Runs_On_Its_Document`
- `Given_A_Resolver_A_Streaming_Run_That_Names_No_Provider_Runs_On_Its_Document`
- `Given_A_Resolver_A_Run_Whose_Agent_Names_A_Provider_Does_Not_Ask_It`
- `Given_A_Resolver_Settings_That_Name_A_Provider_Win_Over_It`
- `Given_A_Resolver_A_Provider_At_The_Call_Site_Wins_And_It_Is_Not_Asked`
- `Given_A_Resolver_A_Document_At_The_Call_Site_Wins_Over_Its_Document`
- `Given_A_Resolver_That_Names_None_The_Default_Provider_Serves_The_Run`
- `Given_A_Resolver_That_Names_None_The_Client_For_Every_Agent_Serves_The_Run`
- `Given_A_Resolver_That_Names_None_And_No_Default_The_Run_Fails_Naming_The_Resolver` (whole E1 message)
- `Given_A_Resolver_That_Names_None_And_No_Default_The_Run_Stores_No_Entry_And_Frees_Its_Conversation`
- `Given_A_Resolver_That_Throws_The_Run_Fails_With_Its_Exception`
- `Given_A_Resolver_That_Throws_The_Run_Stores_No_Entry`
- `Given_A_Resolver_Whose_Document_Has_No_Kind_The_Run_Fails_Naming_The_Resolver` (whole E2 message)
- `Given_A_Resolver_And_No_Connector_The_Run_Fails_Naming_The_Registration`
- `Given_A_Resolver_Its_Documents_Model_Answers_A_Run_That_Names_None`
- `Given_A_Resolver_A_Model_The_Agent_Names_Wins_Over_Its_Documents_Model`
- `Given_A_Resolver_A_Model_At_The_Call_Site_Wins_Over_Its_Documents_Model`
- `Given_A_Resolver_Equal_Documents_Of_Two_Runs_Share_One_Client`
- `Given_A_Resolver_Each_Run_Asks_It_Again`
- `Given_A_Resolver_It_Reads_The_Runs_Settings_Id_Typed`
- `Given_A_Resolver_It_Reads_What_The_Hosts_Scope_Holds`
- `Given_A_Resolver_It_Is_Asked_With_The_Agent_Of_The_Run`
- `Given_A_Resolver_Run_Middleware_Sees_Its_Document_As_The_Provider`
- `Given_A_Resolver_The_Response_Entry_Names_Its_Documents_Name_And_Not_Its_Key`
- `Given_A_Resolver_The_Raw_Paths_Client_Runs_On_Its_Document`
- `Given_A_Resolver_The_Raw_Path_Asks_It_Once_For_Its_Options_And_Client`

### 4.3 `Hosting/RunDefaultProviderTests` (new, `UnitTestBase`; internals are visible to the test project)

- `Given_Two_Asks_At_Once_The_Resolver_Is_Asked_Once`
- `Given_A_Resolution_That_Failed_The_Next_Ask_Asks_Again`
- `Given_A_Resolution_That_Was_Cancelled_The_Next_Ask_Asks_Again`
- `Given_No_Resolver_It_Returns_The_Default_Provider`

### 4.4 Existing classes

- `Registration/ProviderRegistrationTests`: `Given_A_Second_Default_Provider_Resolver_Of_Another_Type_The_Chain_Throws_Naming_Both`
  (whole E3), `Given_A_Resolver_The_App_Registered_Itself_The_Chains_Other_Resolver_Throws`,
  `Given_The_Same_Default_Provider_Resolver_Twice_It_Is_Registered_Once`,
  `Given_A_Default_Provider_Resolver_It_Is_Registered_Scoped`,
  `Given_A_Default_Provider_And_A_Resolver_The_Chain_Keeps_Both`.
- `Hosting/TypeshiftRuntimeTests`: `Given_A_Runtime_With_A_Resolver_A_Run_Of_Its_Host_Runs_On_Its_Document`,
  `Given_A_Runtime_With_A_Resolver_That_Names_None_Its_Client_Serves_The_Run`.
- `MultiAgent/SubAgentTests`: `Given_A_Resolver_A_Sub_Agent_That_Names_No_Provider_Runs_On_Its_Document_With_Its_Own_Model`,
  `Given_A_Resolver_A_Sub_Agent_That_Names_A_Provider_Keeps_It`,
  `Given_A_Resolver_A_Run_And_Its_Sub_Agent_Ask_It_Once`,
  `Given_A_Resolver_And_A_Lead_That_Names_A_Provider_Its_Sub_Agent_Runs_On_Its_Document`,
  `Given_A_Resolver_That_Names_None_And_No_Default_A_Sub_Agent_That_Names_None_Fails_The_Run_Before_It_Calls_A_Model`.
- `MultiAgent/HandoffTests`: `Given_A_Resolver_The_Agent_Handed_To_Runs_On_Its_Document_With_Its_Own_Model`,
  `Given_A_Resolver_A_Run_And_The_Agent_It_Hands_Off_To_Ask_It_Once`,
  `Given_A_Resolver_The_Agent_That_Answers_The_Conversation_Is_Named_In_Its_Request`.
- `Compaction/CompactionTests`: `Given_A_Resolver_The_Summary_Runs_On_Its_Document`,
  `Given_A_Resolver_And_A_Summary_Provider_In_Settings_The_Summary_Runs_On_That_Provider`.
- `Telemetry/TelemetryTests`: `Given_A_Resolved_Document_The_Runs_Span_Carries_Its_Name_And_Not_Its_Key`.
- Only with owner call 7.2 = skip, `Hosting/ModelPolicyRunTests` (fixture `ProviderFallbackAgent` beside
  `PolicyAgent`: `.Handle(Unavailable).FallbackToProvider(OtherProvider).Or(Rejected).FallbackToModel(FallbackModel)`):
  `Given_A_Document_At_The_Call_Site_The_Agents_Fallback_To_A_Provider_Does_Not_Apply`,
  `Given_A_Document_At_The_Call_Site_The_Agents_Fallback_To_A_Model_Applies`,
  `Given_A_Document_At_The_Call_Site_And_A_Policy_Its_Fallback_To_A_Provider_Applies`,
  `Given_A_Document_At_The_Call_Site_A_Fallback_Nothing_Serves_Does_Not_Fail_Its_Start`,
  `Given_A_Resolved_Document_The_Agents_Fallback_To_A_Provider_Does_Not_Apply`,
  `Given_A_Run_On_A_Key_The_Agents_Fallback_To_A_Provider_Applies` (pins that keys keep alpha.8 behavior);
  `MultiAgent/SubAgentTests`: `Given_A_Document_At_The_Call_Site_A_Sub_Agents_Fallback_Nothing_Serves_Does_Not_Fail_Its_Start`.

### 4.5 Guard tests the slices must keep green

`PublicApiSurfaceTests` (accept the six lines of 2.2, nothing else), `PublicApiDocumentationTests` (tags and guide
links), `RunTimeErrorTests` (rows of 5.2 quote real text), `ResolvedChatOptionsTests` (`Clone` carries `Default`),
`AllocationBudgetTests` (one small holder per run, inside `RunBudget` 28,000), `DecisionCitationTests` (D92 cited
only once its entry and index row exist: the decision lands in slice 1, see 6), `TestConventionTests`.

## 5. Docs, samples, changelog

### 5.1 For the agent that rewrites `docs/guide/models.md`

Section: the resolver belongs to the documents part of the page (today "Providers your customers bring", which the
rewrite renames), as a subsection after "The connector". Proposed heading `### Resolving the default provider`
(anchor `#resolving-the-default-provider`); whoever names it moves the XML links of 2.2 (`IDefaultProviderResolver`,
`WithDefaultProviderResolver`) to it in the same commit, and the rows of 5.2. A rename of
`#providers-your-customers-bring` must also move the XML links at `Hosting/ChatProvider.cs:14-15`,
`Hosting/IChatProviderConnector.cs:69-70`, `DependencyInjection/TypeshiftBuilder.cs:222-223`,
`Hosting/AgentHost.cs:205-206` and every page link (`PublicApiDocumentationTests` and `lint.mjs` fail otherwise).

Facts to state (technical register):
- `IDefaultProviderResolver.ResolveAsync(DefaultProviderRequest, CancellationToken)` returns `ChatProvider?`; register
  with `WithDefaultProviderResolver<T>()`, scoped, one per app (a second class throws).
- Asked only for a run in which an agent names no provider in any layer (R1), at most once per run (R3), from the
  run's scope; `request.Agent`, `request.TryGetSettingsId<TId>`.
- Its document serves every agent of the run that names none: sub-agents and handoffs with their own models, the
  summary unless settings name a `SummaryProvider` (R7, R8). It is a default: anything a layer names wins.
- Null: the static default (`WithDefaultProvider` key, else the client for every agent), else the run throws, naming
  the resolver (E1). Strict bring-your-own-key: register no static default; mixed: register one.
- Model: the document's `Model` answers a run that names none; an agent's `WithModel` wins over it, so agents that run
  on customers' accounts leave the model to the document or make it configurable (R2).
- Clients: the connector builds one per equal document and Typeshift keeps it (D88); return value-equal documents for
  one account (a record loaded anew each run is equal by value; a member of a reference type without value equality,
  such as an array, breaks that and connects per run).
- Failures (resolver throws, E1, E2, E4) end the run before it stores anything; a row each in "When a provider
  fails".
- Precedence table rows for "Registering clients": "No provider | A resolver that returns a document | The client
  your connector built for an equal document" and "No provider | A resolver that returns null | As without a
  resolver".
- `TypeshiftRuntime.Create(client, ...)`: `client` answers the runs the resolver returns null for.
- The warning "Load only the document of the customer the run is for" applies to the resolver too: it reads the
  customer from the scope (or the settings id the app set), never from the request body.
- With owner call 7.2 = skip: in "The model policy" and "A policy at the call site": on a provider document, the
  provider fallbacks of the agents' declared policies do not apply; hand a policy at the call site to fall back on
  purpose.
- The "Choosing at the call site" text: a document handed there wins over the resolver, which is then not asked.

Sample regions (slice 4 writes them; the rewrite embeds them):
- `default-provider-resolver`: `samples/Typeshift.Samples.Docs/Hosting/CustomerAccounts.cs`, class
  `CustomerAccounts(ICurrentCustomer customer, ICustomerProviders providers) : IDefaultProviderResolver` returning
  `customer.Plan == "Business" ? await providers.LoadAsync(customer.Id, cancellationToken) : null` (shows the null
  path to the app's own default).
- `default-provider-by-settings-id`: same file, class `SettingsAccounts(ICustomerProviders providers)` returning
  `request.TryGetSettingsId<int>(out var customer) ? await providers.LoadAsync(customer, cancellationToken) : null`
  (answers the deferred "loader from a settings id to a provider document").
- `default-provider-resolver-registration`: in a new scenario `samples/Typeshift.Samples.Docs/Scenarios/DefaultProviders.cs`,
  `services.AddTypeshift().WithProviderConnector<Connectors>().WithDefaultProviderResolver<CustomerAccounts>();`
  inside a `Show...` method the scenario does not run (the real `Connectors` would call OpenAI); the scenario builds
  its own services with `CannedConnector`-like recording connector (private to the scenario), the default client
  `client`, `SampleCustomer`, `SampleCustomerProviders`, and `WithDefaultProviderResolver<CustomerAccounts>()`, runs
  `ResearchAgent` (names no provider) from a scope and `Expect`s that it answered and that the connector was asked for
  customer 7's `CustomerProvider`; then the same with `SettingsAccounts`: `WithSettingsId(7)` runs on the document,
  no settings id runs on the default client (the connector is not asked again). `Program.cs` calls
  `await DefaultProviders.RunAsync(client);` after `NoContainer.RunAsync`. New files only, so no region of another
  file moves.

### 5.2 Other pages (slice 4, unless a row says slice 1)

| Page | Change |
|---|---|
| `docs/guide/diagnostics.md#errors-at-run-time` (slice 1, with the messages) | Row 1300 (`which names no provider…`): cause adds "or your default provider resolver named none"; fix adds "return a document from the resolver". New row E1: `named none for the run`, `return a provider document from the resolver`. New row E2: `named a provider document without a Kind`. Row 1304 (E4): cause "A host was handed a `ChatProvider`, or your default provider resolver returned one, and your app registered no connector". Row 1305: add `names a second default provider resolver`. |
| `docs/guide/registration.md#the-chain` (`:89-90`) | Row: `WithDefaultProviderResolver<TResolver>()` / "The `IDefaultProviderResolver` that names the provider document of each run that names no provider; a second call with another class throws" / Scoped. Line `:113`: "…or the document your default provider resolver names, or the default provider's". |
| `docs/guide/glossary.md` | New row "Default provider resolver" (`<a id="default-provider-resolver">`), alphabetically after "Default provider". Update "Default provider" (the resolver's document comes first), "Provider" (`:39`), "Provider document" (`:40`: "…or your default provider resolver returns it"), "Connector" (`:23`). |
| `docs/guide/observability.md:54` | `typeshift.provider`: "…or a provider document's `Name`, else its `Kind`, whether the call site handed it or your default provider resolver named it". |
| `docs/guide/what-is-typeshift.md#before-you-ship` (`~:150`) | The bring-your-own-key line: "…register no default provider…, and hand each run the document of the customer the request belongs to, or let your default provider resolver load it from what the request's scope knows, never from what the request sends". |
| `docs/guide/settings-and-stores.md:59-60` | After the call-site sentence: "A run that names no provider in any layer takes the document your default provider resolver names, else the default provider ([link])". |
| `docs/guide/how-a-run-works.md:49-55` (step 2) | "…A run that names no provider asks your default provider resolver here, once for the run." |
| `docs/guide/multi-agent.md:53-57` | "`ResearchAgent`, which names no provider, the default provider's, or the document your resolver named for the run, the same its caller took". |
| `docs/contributing/architecture.md:152-153` | "…and a run that names no provider takes the run's default: the document the app's resolver names, once for the run, else the default provider (D63, D92)." |
| `docs/contributing/status.md:36` (slice 2) | Add `DefaultProviderResolverTests`, `RunDefaultProviderTests` to the providers row. |
| `docs/contributing/decisions.md` (slice 1) | D92 entry after D89 (`:891`), index row after D91 (`:123`): `| D92 | [A default provider resolved for each run](#d92) | Runtime | In force |`. Edits: D63 decision bullet (`:920`): "A resolver's document comes before both (D92)."; D87 "Every provider a run may reach" (`:767`): "else the run's default (D92)"; D88 decision (`:793`): "…or, for a run that names no provider, the app's resolver names one (D92)". With 7.2 = skip, D89 gains the bullet in 5.4. |

### 5.3 Decision D92 (draft; number it after the highest at build time)

```markdown
### D92. A default provider resolved for each run {#d92}

- **Status:** owner, for 1.0.0-beta.1.
- **Context:** the default provider (D63) is a key fixed at registration, and a customer's document reached a run
  only at its call site (D87, D88), so an app whose customers bring their own accounts loaded the document and
  handed it in at every call site, and a call site that forgot ran on the app's own default or failed. The owner:
  "Allow configuring a runtime-resolved `ChatProvider` as the default provider, so agents automatically use the
  dynamically configured provider without requiring explicit `.WithProvider()` calls."
- **Decision:** `IDefaultProviderResolver`, registered with `WithDefaultProviderResolver<T>()`, scoped and one per
  app, as the connector is (D88): a second class throws. A run in which an agent names no provider in any layer asks
  it with a `DefaultProviderRequest`, the agent and the run's settings id, and that agent runs on the document it
  returns, which the connector turns into a client that `ProviderClients` keeps per equal document; the document's
  `Model` answers a run that names none. Null leaves the run to the default provider of D63, and with none the run
  throws, naming the resolver. It is a default: the call site, the settings layers and the agent's code win over it,
  as they win over the default provider, so a user's stored pick keeps working.
- **Once per run:** the run that was handed no default makes a `RunDefaultProvider`, which asks the resolver when an
  agent of the run first takes the default and keeps the answer; the run's sub-agents and the agents it hands off to
  take it through `RunHandover.Default`, and the summary runs on the run's provider. The start-of-run check of every
  provider a run may reach (D87) resolves each agent's provider, so a need shows at the start, and a run whose agents
  all name keys never asks. A resolution that failed or was cancelled is not kept. A run handed a provider at its
  call site asks nothing, since that provider serves it all.
- **Documents only:** a choice among the app's keyed clients is a document too, which the connector builds once.
- **Where:** `Hosting/IDefaultProviderResolver.cs`, `Hosting/DefaultProviderRequest.cs`,
  `Hosting/RunDefaultProvider.cs`, `Hosting/AgentHost.cs` (`ResolveOptionsCoreAsync`), `Hosting/ReachableProviders.cs`,
  `Hosting/IAgentHost.cs` (`RunHandover`), `Hosting/ResolvedChatOptions.cs`, `Hosting/ChatClients.cs` (`NoDefault`),
  `Agents/SubAgentFunction.cs`, `Conversations/ConversationChatClient.cs`, `DependencyInjection/TypeshiftBuilder.cs`.
- **Alternatives:** a delegate on the chain, which locates services by hand and binds as a key to
  `WithDefaultProvider`; a scoped `ChatProvider` registration, synchronous and without the settings id; a second
  member of the connector, whose client outlives the request the choice belongs to; a holder the app's request
  middleware fills, which moves the call site's burden to every entry point; a resolver that overrides the agent's
  code and settings like a call-site provider, which ignores a user's stored pick; asking it for each agent of a run;
  throwing on null, which forces the app's own account into a document. D87 left "a selector service the app
  implements, asked before each run" among its alternatives; this takes it for the default alone.
```

### 5.4 D89 amendment (not built: ruling 7.2 keeps alpha.8's behavior)

Add after "Who it serves" in D89:

```markdown
- **A customer's account stays the run's:** while a run is on a provider document, handed at its call site or named
  by the default provider resolver (D92), and its call site handed no policy, the rules of the agents' declared
  policies that fall back to another provider do not apply (`ModelPolicy.StayingOn`): a document is a customer's
  account, and a rule the agent's code wrote for the app's own providers would move the customer's prompt and its
  cost to the app's. Retries, fallbacks to a model or to that document and the timeout apply, and the start of the run
  checks only the rules that apply. A policy handed at the call site applies as given, since the app's code chose it
  for this run, as `FallbackToProvider("house")` beside a customer's account does.
```

### 5.5 `CHANGELOG.md` under `## [Unreleased]`

```markdown
### Added

- `IDefaultProviderResolver`, registered with `AddTypeshift().WithDefaultProviderResolver<TResolver>()`, names the
  provider document of each run that names no provider, such as the account of the customer a request is for, so a
  call site no longer hands it in with `host.WithProvider(document)`. Typeshift asks it once for a run, from the run's
  scope, with the agent and the run's settings id (`DefaultProviderRequest`); the run's sub-agents, the agents it
  hands off to and its summary take the same document where they name no provider, and null leaves the run to the
  default provider.
```

With owner call 7.2 = skip, also:

```markdown
### Changed

- **Breaking:** a run on a provider document, handed at its call site or named by the default provider resolver,
  no longer falls back to another provider by a rule of its agent's own model policy (`TYPESHIFT001`): such
  `FallbackToProvider` and `FallbackTo` rules are skipped, so a failure no longer moves the customer's prompt to your
  app's provider, and a fallback nothing serves no longer fails the run at its start. To fall back on purpose, hand
  the run a policy: `host.WithModelPolicy(ModelPolicy.Handle(...).FallbackToProvider("house"))`.
```

## 6. Slices

Order: S1, S2, S3 (if 7.2 = skip), S4. The models.md section (5.1) is written by the models.md rewrite, after S4
(it needs S4's regions); if that rewrite runs before S4, S4 adds a short section under the proposed heading in the
page's current register and the rewrite reworks it.

### 6.1 S1. Resolver API and per-run resolution (strongest model: public API, concurrency)

- **Goal:** R1-R6, R9-R13 working for single agents, the raw path and registration; the plumbing for sub-agents,
  handoffs and `TypeshiftRuntime.Create` in place (S2 pins them).
- **Order:** `StoreId.TryRead` (move from `AgentRun`); `IDefaultProviderResolver`, `DefaultProviderRequest`;
  `WithDefaultProviderResolver`; `RunDefaultProvider`; `ResolveOptionsCoreAsync` and its callers; `ResolvedChatOptions`
  (+`Clone`); `RunHandover.Default` and the three handovers; `ReachableProviders`; `ChatClients.NoDefault`; XML docs
  of 2.3; tests 4.1, 4.2, 4.3, the registration tests of 4.4; accept `PublicApi.verified.txt`; diagnostics rows (5.2,
  slice-1 rows), D92 with its index row and the D63/D87/D88 edits (code cites D92, so `DecisionCitationTests` needs
  the entry in this slice); CHANGELOG Added line.
- **Files (~24):** `src/Typeshift/Hosting/{IDefaultProviderResolver,DefaultProviderRequest,RunDefaultProvider}.cs`
  (new), `Hosting/{AgentHost,ReachableProviders,ResolvedChatOptions,IAgentHost,ChatClients,AgentRun,ChatProvider,IChatProviderConnector}.cs`,
  `Storage/StoreId.cs`, `Agents/SubAgentFunction.cs`, `Conversations/ConversationChatClient.cs`,
  `DependencyInjection/TypeshiftBuilder.cs`; `tests/Typeshift.Tests/Hosting/{DefaultProviderResolverTests,RunDefaultProviderTests}.cs`
  (new), `Hosting/Support/{Resolvers,DefaultProviderAgents}.cs` (new), `Registration/ProviderRegistrationTests.cs`;
  `tests/Typeshift.Generators.Tests/Snapshots/PublicApi.verified.txt`; `docs/guide/diagnostics.md`,
  `docs/contributing/decisions.md`, `CHANGELOG.md`.
- **Done shows:** the build of `AGENTS.md` "Build and test" warning-free, the suite green three times, the snapshot
  diff exactly the six lines of 2.2, `GeneratedContract.verified.txt` and every generator snapshot unchanged,
  `npm run docs:check` green, the demos build, both console publishes run.
- **Reviewer looks hardest at:** the old `NoDefault` text unchanged without a resolver; the resolver never asked when
  a call-site provider is handed or every reachable agent names a key; the holder created once per run and handed to
  sub-agents and handoffs (all three handover sites); `RunDefaultProvider`'s lock, kept task, retry after a fault or
  cancel, and `WaitAsync(ct)` for other waiters; `ConfigureAwait(false)` on every await; the claim freed when the
  resolver throws; `Clone` carries `Default`; XML `<exception>` tags and guide links resolve; no
  `Typeshift.Generated` change.

### 6.2 S2. Multi-agent, summary and telemetry coverage (mid tier)

- **Goal:** R7, R8, R12, R14 pinned across agents and for `TypeshiftRuntime.Create`; fix in `src` whatever S1's
  plumbing missed.
- **Order:** fixtures if S1 left any out; the `SubAgentTests`, `HandoffTests`, `CompactionTests`, `TelemetryTests`
  and `TypeshiftRuntimeTests` tests of 4.4; the new test classes into the providers row of
  `docs/contributing/status.md:36` (`DefaultProviderResolverTests`, `RunDefaultProviderTests`).
- **Files (~8):** those five test classes, `Hosting/Support/DefaultProviderAgents.cs`, `docs/contributing/status.md`,
  at most a fix in the handover sites or `ReachableProviders`.
- **Done shows:** the suite green three times, including under `-- -culture da-DK` once (no formatting change
  expected).
- **Reviewer looks hardest at:** "asked once" counted across a run with a sub-agent and a handoff; a sub-agent with
  its own model on the document; the start-of-run failure when a sub-agent needs a default nobody serves; the summary
  provider in settings winning over the resolved document; no key in span tags.

### 6.3 S3. Declared provider fallbacks on a document (not built: ruling 7.2)

- **Goal:** R15.
- **Order:** internal `ModelPolicy.StayingOn(ProviderId provider)` (rules whose `Provider` is null or equal to
  `provider`, same timeout); in `ResolveOptionsCoreAsync`, after the provider is final and before
  `options.RunOptions = run` (`AgentHost.cs:1390`): when `policy is null && options.Provider is ProviderDocument`,
  `run = run with { ModelPolicy = run.ModelPolicy.StayingOn(options.Provider) }`; in
  `ReachableProviders.EnsureServedAsync` (`:30-36`), for a reached agent whose provider (the handed one, else the one
  `ResolveAsync` found) is a document, check only the rules `StayingOn` keeps; tests of 4.4 (7.2 list); D89 bullet
  (5.4); CHANGELOG Changed line; `docs/guide/models.md` lines in "The model policy" and "A policy at the call site"
  unless the rewrite has not landed yet, in which case hand the facts to it.
- **Files (~8):** `Hosting/ModelPolicy.cs`, `Hosting/AgentHost.cs`, `Hosting/ReachableProviders.cs`,
  `tests/Typeshift.Tests/Hosting/ModelPolicyRunTests.cs`, `Hosting/Support/PolicyAgent.cs`,
  `MultiAgent/SubAgentTests.cs`, `docs/contributing/decisions.md`, `CHANGELOG.md`.
- **Done shows:** a run on a key behaves as in alpha.8 (the pinning test), the suite green three times.
- **Reviewer looks hardest at:** a policy handed at the call site untouched; a fallback to the same document kept;
  `Agent.ModelPolicy` unchanged; `GetClientsAsync` no longer takes clients for dropped rules; the samples
  (`HelpCenterAgent`'s policy falls back to `"openai"`) still run, since its runs are on keys.

### 6.4 S4. Samples and the pages around them (mid tier; `update-docs` playbook)

- **Goal:** the sample regions of 5.1 running in the docs scenarios, and every page of 5.2 not done in S1.
- **Files (~11):** `samples/Typeshift.Samples.Docs/Hosting/CustomerAccounts.cs` (new),
  `Scenarios/DefaultProviders.cs` (new), `Program.cs`; `docs/guide/{registration,glossary,observability,what-is-typeshift,settings-and-stores,how-a-run-works,multi-agent}.md`,
  `docs/contributing/architecture.md`; `docs/guide/models.md` only for the fallback section described in 6 (order).
- **Done shows:** `dotnet run --project samples/Typeshift.Samples.Docs -c Release --no-build` passes with the new
  scenario, `npm run docs:snippets:check` and `npm run docs:check` green.
- **Reviewer looks hardest at:** leads and pitch lines untouched or reread; no fact stated twice (the resolver's
  canonical page is `models.md`, the others link); the sample loads the document by the scope's customer, never from
  input; no region of an existing file moved without `npm run docs:snippets`.

## 7. Owner calls

### 7.1 Default or override

Does the resolved document act as a **default** (only for runs in which no layer names a provider; an agent's code
`WithProvider(key)` and a user's stored `Settings.Provider` win), or as an **implicit call-site provider** (it serves
the whole run and wins over the agent's code and settings, as `host.WithProvider(document)` does)?
**Safe default taken: default**, from the user's words "as the default provider" and D63. Alternative: override,
which needs `HandedProvider` semantics for the resolved document (summary provider ignored, every agent on it) and
would make an agent that names `WithProvider("local")` in code run on the customer's account.

### 7.2 Declared provider fallbacks while a run is on a document (alpha.8 open item a)

With a document handed at the call site, or now resolved, and no policy handed, may the agent's own declared policy
`FallbackToProvider` to a key of the app's, moving a customer's call off their account?
The planner proposed skipping them. **Ruled: keep alpha.8's behavior** (decisions.md, ruling 2). S3 is dropped, R15
is not a rule, and the models page says that a fallback declared in an agent's code applies whichever provider the run
is on, so a call site that must stay on its document hands a policy of its own.

### 7.3 Decided without an owner call

- Alpha.8 open item (b), "a loader from a settings id to a provider document": covered. The resolver reads
  `request.TryGetSettingsId<TId>`, and the `default-provider-by-settings-id` region shows it; no separate loader.
- Null falls to the static default; documents only; once per run on first need; scoped; one per app; stable (not
  `[Experimental]`); no new log event or span tag; no `TypeshiftRuntime.Create` overload; no Console (AOT) sample
  change (no reflection, no generic type made at run time: `ProviderDocument` is not generic, the chain call carries
  `DynamicallyAccessedMembers` as `WithProviderConnector` does).

## 8. Risks

| Risk | Guard |
|---|---|
| The user meant override (7.1). | Owner call before S1; the override variant changes one block of `ResolveOptionsCoreAsync` and the precedence rows. |
| An alpha.8 message changes for apps without a resolver. | E1's clause only with a resolver registered; the existing full-message test stays as is. |
| The resolver is asked more than once per run, or by a sub-agent from another scope. | `RunHandover.Default` at all three handover sites; "asked once" tests in S1 and S2; `RunDefaultProviderTests` for concurrent asks. |
| A run fails mid-way where it should fail at its start (sub-agent needs a default nobody serves). | `ReachableProviders` resolves through the same holder; the S2 start-failure test. |
| A failed or cancelled resolution poisons the run's later asks. | Not kept (`RunDefaultProviderTests`). |
| A resolver that reads the request body sends one customer's run to another's account. | Docs warning and before-you-ship line; the sample reads the scope's customer. |
| Value equality of app records breaks (array members), so a client per run and connection churn. | Docs fact in 5.1; `ProviderClients` behavior unchanged and tested. |
| Allocation per run grows. | One holder (~40 bytes) per run; `AllocationBudgetTests` runs in S1. |
| `ResolvedChatOptions.Clone` forgets `Default`, so a raw-path call's sub-agent asks again. | `ResolvedChatOptionsTests` and the raw-path "asked once" test. |
| The models.md rewrite renames anchors that XML docs link to. | 5.1 lists every link to move; `PublicApiDocumentationTests` and `lint.mjs` fail otherwise. |
| Background sub-agents outliving the host's scope ask the resolver from a disposed scope. | The start check resolves before the run starts, so the holder is filled; same constraint as every scoped service of a background sub-agent today. |
| S3 drops a fallback an app relied on. | Experimental API (D91 allows it with a changelog line); a **Breaking** line names the call-site policy to write instead; runs on keys pinned unchanged. |
