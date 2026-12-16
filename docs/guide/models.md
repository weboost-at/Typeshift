---
title: Models and providers
description: Register chat clients, build clients from provider documents at run time, see how a run resolves its provider and model, and set what a run does when a model call fails.
---

# Models and providers

You register a chat client for each provider your agents use, and every run then takes a provider and a model: the
provider picks the `IChatClient` that serves the run, and the model is the name it sends as `ChatOptions.ModelId`.
Typeshift resolves both when the run starts, from the call site, the agent's settings or its code, and for a run that
names no provider from the default provider: the document your resolver names for the run, or else the default your
app registered. A provider or a model nothing serves fails the run before it stores anything.

## Providers, clients and models

A run's provider is a key or a provider document, and each reaches its client another way:

| Provider | Example | Its client | Set up with |
|---|---|---|---|
| A key | `"openai"`, an enum member, a `Guid` | The `IChatClient` your app registered under that key | `services.AddKeyedChatClient(key, client)` |
| A provider document | A record derived from `ChatProvider` | The client your connector built from it, which Typeshift keeps | `AddTypeshift().WithProviderConnector<T>()` |
| None | | The default provider's: the client of the document your resolver names, the keyed client `WithDefaultProvider` names, or the default client | `WithDefaultProviderResolver<T>()`, `WithDefaultProvider(key)`, `services.AddChatClient(client)` |

- The model is text that goes out as `ChatOptions.ModelId` in every request, so one client serves every model of its
  provider.
- The provider and the model are chosen apart, each through its own layers, so a run may take its provider from one
  place and its model from another.
- What the run names alone decides its client. Nothing stands in for a provider nothing serves.

## How a run finds its client and model

A run resolves its provider and its model when it starts, each from the first source below that names one. The flow
shows the provider: a key finds the client registered under it, a document the client the cache holds or the
connector builds, a run that names neither takes the default provider, and anything nothing serves throws.

```mermaid
flowchart TD
    start([A run starts]) --> named{What does the first layer name?}
    named -- a key --> keyed{A client under the key?}
    named -- a document --> cache[The cached client, or the connector's]
    named -- nothing --> fallback{The default provider}
    fallback -- a resolved document --> cache
    fallback -- a key --> keyed
    fallback -- the default client --> client[The run's client]
    fallback -- none --> fail[InvalidOperationException]
    keyed -- yes --> client
    keyed -- no --> fail
    cache --> client
```

The provider, rank 1 first:

| Rank | Source | Named with |
|---|---|---|
| 1 | The call site | `host.WithProvider(key)` or `host.WithProvider(document)` ([Choosing at the call site](#choosing-at-the-call-site)) |
| 2 | A settings layer: the run's settings, then those under the settings id, then the agent's own stored settings ([Settings layering](./settings-and-stores.md#settings-layering)) | `Provider`, with `Configurable(o => o.ModelId)` |
| 3 | The agent's code | `WithChatOptions().WithProvider(key)` |
| 4 | Your default provider resolver | The document `ResolveAsync` returns; null passes the run on ([A default provider per run](#a-default-provider-per-run)) |
| 5 | The default provider's key | `WithDefaultProvider(key)` ([The default provider](#the-default-provider)) |
| 6 | The default client | `services.AddChatClient(client)` or `TypeshiftRuntime.Create(client)` |

When none of them names a provider, the run throws an `InvalidOperationException`.

The model, rank 1 first:

| Rank | Source | Named with |
|---|---|---|
| 1 | The call site | `host.WithModel(model)` |
| 2 | A settings layer, in the order above | `Model`, with `Configurable(o => o.ModelId)` |
| 3 | The agent's code | `WithChatOptions().WithModel(model)` |
| 4 | The run's provider document | Its `Model` |
| 5 | The client's own model | `ChatClientMetadata.DefaultModelId`: Typeshift sends no `ModelId`, and the client applies its own |

When none of them names a model, the run throws an `InvalidOperationException`.

- A key finds only the client registered under an equal key, as the container compares keys: by type and value. So
  `"OpenAI"` is not `"openai"`, and an enum member is not its name as text. Nothing stands in for a key nothing
  serves, the default provider included, so a typo never reaches another account's client.
- A layer that sets only `Model` keeps the provider of the layer below, so a layer that switches providers sets both.
- A provider the call site names serves the whole run: sub-agents, the agents a handoff reaches and the summary. The
  call site's model is the host's agent's alone. Without a provider at the call site, each agent the run reaches
  resolves its own, from its settings under the run's settings id, its code, then the run's default provider.
- The run takes its clients before it stores its input and before its `invoke_agent` span starts: its own, each one
  its model policy falls back to, and the summary provider's when it can compact because it has a `MaxInputTokens`.
  It also checks that a client is registered under each key the agents it may call or hand off to name, so a
  sub-agent nothing serves fails the run at its start, not at its first call
  ([When a provider fails](#when-a-provider-fails)).

## Registering clients

Register the `IChatClient` of each provider your agents name by key, with Microsoft.Extensions.AI's registration
calls. With one provider, one client registered for every agent is enough:

<!-- snippet: chat-client -->
<a id='snippet-chat-client'></a>
```cs
services.AddChatClient(openAi);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.cs#L37-L39' title='Snippet source file'>snippet source</a> | <a href='#snippet-chat-client' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

With several providers, register one client per provider, with the provider's name as its key:

<!-- snippet: keyed-chat-clients -->
<a id='snippet-keyed-chat-clients'></a>
```cs
services.AddKeyedChatClient("openai", openAi);
services.AddKeyedChatClient("anthropic", anthropic);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.cs#L18-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-keyed-chat-clients' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

| Call | Registers | Serves |
|---|---|---|
| `services.AddChatClient(client)` | The default client | The runs that resolve no provider, unless a default provider names another |
| `services.AddKeyedChatClient(key, client)` | A client under a key of any type ([The provider id type](#the-provider-id-type)) | The runs whose provider is that key |
| `TypeshiftRuntime.Create(client)` | The default client of a runtime without a container ([The runtime](./registration.md#the-runtime)) | As `AddChatClient` |

- `openAi` and `anthropic` stand for the clients your app builds ([A real client](#a-real-client)). An app may
  register both kinds: a default client, and clients under the providers some agents name.
- Typeshift resolves a registered client from the run's services and never disposes it: your app's container does.
- A client must not run a tool loop of its own ([Wrapping a client](#wrapping-a-client) says why).
- An agent that names no model runs on the client's own model, the one you built it with, so a demo or a local test
  needs nothing else.
- The message of a key nothing serves lists the keys of your `IChatClient` registrations. Typeshift reads them from
  the service collection, because a container cannot list its keys, so a registration for `KeyedService.AnyKey` adds
  none.

<!-- Kept for the links in the XML docs of 0.1.0-alpha.8 -->
<a id="providers-your-customers-bring"></a>

## Provider documents

A provider document is a `ChatProvider`: a provider described as data, which your app keeps in its own storage and
hands to a run in place of a key. Your connector builds the client from it, and Typeshift keeps that client for every
run handed an equal document.

Use documents for the providers your app learns about while it runs, such as a key per tenant, an endpoint per
region, a key your app rotates in its database or a local server a user adds on a settings page. Providers known when
the app starts are simpler as registered clients. Derive a record from `ChatProvider`:

<!-- snippet: provider-document -->
<a id='snippet-provider-document'></a>
```cs
// A provider document: a record your app keeps in its own storage, with the members it needs
internal sealed record StoredProvider(Guid Id, int Owner) : ChatProvider;
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/StoredProvider.cs#L3-L6' title='Snippet source file'>snippet source</a> | <a href='#snippet-provider-document' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

| Member | Type | Meaning |
|---|---|---|
| `Kind` | `string`, required | Which client your connector builds, such as `openai`. A blank `Kind` is refused with an `ArgumentException` |
| `Name` | `string?` | What spans, entries, log lines and messages show for the provider; `Kind` when null |
| `Endpoint` | `Uri?` | The address the client calls; null for the vendor's own |
| `ApiKey` | `string?` | The key, or a reference your connector resolves. Left out of `ToString()`, spans, logs, entries and messages, and written nowhere |
| `Model` | `string?` | The run's model when no layer names one |
| Your record's members | Yours | Part of its equality and of its `ToString()` |

- Two documents are one provider when they are of the same record type and every member is equal, yours included. A
  rotated key or a new endpoint is a new provider with a client of its own, and the old client is disposed once idle.
- A member that compares by reference, such as an array or a `List<T>`, makes every loaded document a new provider
  and a new connector call. Keep your members to text, numbers, `Guid`s, enums and records of those.
- Typeshift saves, loads and lists no document, so where the record lives, a table, a file or memory, is your app's
  choice.

Load the document from your storage, and hand it to the host:

<!-- snippet: provider-document-run -->
<a id='snippet-provider-document-run'></a>
```cs
var document = await providers.LoadAsync(customer.Id, ct);

var reply = await support
    .WithSettingsId(customer.Id)
    .WithProvider(document)
    .RunAsync("Where is my refund?", ct);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/RunningAgents.cs#L87-L94' title='Snippet source file'>snippet source</a> | <a href='#snippet-provider-document-run' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`IStoredProviders` stands for that storage. A run takes a document in these places:

| Call | Where |
|---|---|
| `host.WithProvider(document)`, `IAgentHost.WithProvider(document)` | The call site, serving the whole run ([Choosing at the call site](#choosing-at-the-call-site)) |
| `FallbackToProvider(document)`, `FallbackTo(document, model)` | A model policy's fallback, connected when the run starts ([The model policy](#the-model-policy)) |
| `IDefaultProviderResolver.ResolveAsync` | The default of a run that names no provider ([A default provider per run](#a-default-provider-per-run)) |
| `WithChatOptions().WithProvider(...)`, `WithDefaultProvider(...)` | Neither: both refuse a document with an `ArgumentException`, and a settings layer stores keys only ([TSH029](./diagnostics.md#tsh029)) |

::: danger A document from the request picks the endpoint and the key
A run handed a document calls the endpoint in it with the key in it, so build none from what a request sends. Load it
from your storage by an id your app derives, such as the owner of the authenticated request, which a resolver reads
from its scope or from the settings id your app set. Keep `ApiKey` plain, encrypted at rest or as a reference such as
`vault:providers/42` that your connector resolves.
:::

### The connector

One class of your app's turns a document into a client: an `IChatProviderConnector`, registered once on the chain.

<!-- snippet: provider-connector -->
<a id='snippet-provider-connector'></a>
```cs
internal sealed class Connectors : IChatProviderConnector
{
    public ValueTask<IChatClient> ConnectAsync(ChatProvider provider, CancellationToken cancellationToken) =>
        ValueTask.FromResult(provider.Kind switch
        {
            "openai" => OpenAi(provider),
            "anthropic" => new AnthropicClient { ApiKey = provider.ApiKey }.AsIChatClient(provider.Model),
            _ => throw new InvalidOperationException($"No connector for the provider kind '{provider.Kind}'.")
        });

    // The document's key and endpoint, and its model as the client's own
    private static IChatClient OpenAi(ChatProvider provider)
    {
        var options = new OpenAIClientOptions();
        if (provider.Endpoint is { } endpoint) options.Endpoint = endpoint;

        var key = provider.ApiKey
            ?? throw new InvalidOperationException($"The provider '{provider.Name}' has no key.");

        return new OpenAIClient(new ApiKeyCredential(key), options)
            .GetChatClient(provider.Model ?? "gpt-5-mini")
            .AsIChatClient();
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/Connectors.cs#L8-L33' title='Snippet source file'>snippet source</a> | <a href='#snippet-provider-connector' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: provider-connector-registration -->
<a id='snippet-provider-connector-registration'></a>
```cs
services.AddTypeshift()
    .WithProviderConnector<Connectors>();
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.cs#L91-L94' title='Snippet source file'>snippet source</a> | <a href='#snippet-provider-connector-registration' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- It is registered scoped. The same class again changes nothing, and another class throws an
  `InvalidOperationException` that names both, so one connector switches on `Kind`.
- Typeshift resolves it from the scope of the run that needs a client the cache does not hold, so `ConnectAsync` may
  use that scope's services, such as a vault client.
- The client outlives that scope and serves later runs, so build it from the document alone, and keep no scoped
  service, such as a `DbContext` or the current user, in it.
- A null client fails the run with an `InvalidOperationException`, and an exception fails it with that exception,
  both before the run stores anything. Nothing is kept, so the next run with an equal document calls the connector
  again.
- Without a connector, a run handed a document fails with an `InvalidOperationException` that names
  `WithProviderConnector<T>()`.

### The client cache

Typeshift keeps one client per equal document, in a cache that lives as long as the runtime, and owns every client in
it:

| When | Typeshift |
|---|---|
| A run takes a document the cache does not hold | Calls the connector and keeps the client under the document |
| Runs take equal documents at the same time | Calls the connector once; the other runs wait for that call |
| The run that calls the connector is cancelled | A waiting run that was not cancelled calls it again |
| The connector throws or returns null | Keeps nothing, so the next run calls it again |
| A run uses the client | Holds it until the run ends, a streamed run until its stream ends or is disposed; sub-agents on the same document share it |
| No run held the client for `ProviderClientIdleTime` | Disposes it when a later run takes a document's client, looking at most once a minute; no timer runs |
| The runtime is disposed | Disposes every client it kept. A client that connects after that is disposed, and its run fails with an `ObjectDisposedException` |

| Option | Type | Default | Limit |
|---|---|---|---|
| `TypeshiftOptions.ProviderClientIdleTime`, set with `WithOptions(options => ...)` | `TimeSpan` | 10 minutes | Zero or more; a negative time throws an `ArgumentOutOfRangeException` |

- Typeshift disposes the clients your connector returns, so never return one your app registers or shares elsewhere.
  It never disposes the clients your app registered.
- Calls of `ConnectAsync` for equal documents never overlap. Calls for different documents may, also on one connector
  when their runs share a scope, so a connector that keeps state guards it.
- A document stays in memory while its client is kept, and is written nowhere.

## The default provider

The default provider serves every run that resolves no provider: the document your
[resolver](#a-default-provider-per-run) names for the run, else the keyed client `WithDefaultProvider(key)` names,
or else the client registered with `AddChatClient`. With several providers, name the key among your keyed clients:

<!-- snippet: default-provider -->
<a id='snippet-default-provider'></a>
```cs
services.AddKeyedChatClient("openai", openAi);
services.AddKeyedChatClient("anthropic", anthropic);

services.AddTypeshift()
    .WithDefaultProvider("openai");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.cs#L26-L32' title='Snippet source file'>snippet source</a> | <a href='#snippet-default-provider' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- An agent that names no provider then runs on `openai`, and one with `WithProvider("anthropic")` on `anthropic`.
- Your app has one default provider. The same key again changes nothing, and another key throws an
  `InvalidOperationException` that names both, rather than leave the order of two calls to decide.
- A `ChatProvider` throws an `ArgumentException`, since the default provider is the key of a registered client. A
  document for the runs that name none comes from the resolver below.
- A key nothing serves fails the runs that take it, and the message says that the key is the default provider's and
  lists the keys that are registered.
- Without any default provider, a run that names none fails. That is what you want when every run must name its
  provider or be handed a document, since no run then lands on a client of your app's by accident.

### A default provider per run

When the default differs from run to run, such as a key per tenant, a key fixed at registration cannot name it. Your
app registers a default provider resolver instead: a class that implements `IDefaultProviderResolver` and returns the
[provider document](#provider-documents) of the run, as `ChatProvider?`. Typeshift resolves it from the run's scope,
so it reads whom the request is for from the services your app filled there:

<!-- snippet: default-provider-resolver -->
<a id='snippet-default-provider-resolver'></a>
```cs
// The customer comes from the request's scope, which the app filled, and never from what the request sent
internal sealed class StoredProviderResolver(ICurrentCustomer customer, IStoredProviders providers)
    : IDefaultProviderResolver
{
    public async ValueTask<ChatProvider?> ResolveAsync(
        DefaultProviderRequest request,
        CancellationToken cancellationToken) =>
        customer.Plan == "Business"
            ? await providers.LoadAsync(customer.Id, cancellationToken)
            : null;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/StoredProviderResolver.cs#L3-L15' title='Snippet source file'>snippet source</a> | <a href='#snippet-default-provider-resolver' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: default-provider-resolver-registration -->
<a id='snippet-default-provider-resolver-registration'></a>
```cs
services.AddTypeshift()
    .WithProviderConnector<Connectors>()
    .WithDefaultProviderResolver<StoredProviderResolver>();
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/DefaultProviders.cs#L16-L20' title='Snippet source file'>snippet source</a> | <a href='#snippet-default-provider-resolver-registration' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- `WithDefaultProviderResolver<T>()` registers it scoped, as the connector is, and your app has one. The same class
  again changes nothing, and another throws an `InvalidOperationException` that names both
  ([The chain](./registration.md#the-chain)).
- Typeshift asks the resolver only for a run in which no layer names a provider: no call site, no stored setting and
  no `WithProvider` in an agent's code. It asks at most once for a run, when an agent first takes the default, and
  keeps the answer.
- The document serves every agent of the run that names no provider, sub-agents and the agents a handoff reaches
  included, and the summary unless the settings name a summary provider. It is a default: a provider a layer names
  wins, and so does a document handed in at the call site, which leaves the resolver unasked.
- Null leaves the run to the default provider above. With none registered, the run fails with an
  `InvalidOperationException` that names the resolver, so an app that registers a default provider too serves some
  runs on its own account on purpose.
- The document's `Model` answers a run that names none. An agent's `WithModel` wins over it, so agents that run on
  documents leave the model to the document or make it configurable.
- The document goes through the connector and the [client cache](#the-client-cache), so the resolver needs a
  connector. A record loaded again for each run is equal by value and keeps its client.
- The request holds the agent and the run's settings id. A resolver that keys on the id reads it with
  `TryGetSettingsId`, and returns null for a run without one:

<!-- snippet: default-provider-by-settings-id -->
<a id='snippet-default-provider-by-settings-id'></a>
```cs
internal sealed class SettingsProviderResolver(IStoredProviders providers) : IDefaultProviderResolver
{
    public async ValueTask<ChatProvider?> ResolveAsync(
        DefaultProviderRequest request,
        CancellationToken cancellationToken) =>
        request.TryGetSettingsId<int>(out var owner)
            ? await providers.LoadAsync(owner, cancellationToken)
            : null;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/StoredProviderResolver.cs#L17-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-default-provider-by-settings-id' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- A resolver that throws and a document without a `Kind` each fail the run before it stores anything
  ([When a provider fails](#when-a-provider-fails)). `TypeshiftRuntime.Create(client)` takes the client for the runs
  the resolver returns null for.

## Naming a model

`WithModel` takes the model as the provider's API names it, as the
[getting started](./getting-started.md#_3-write-an-agent) agent's `WithModel("gpt-5-mini")` does. `WithProvider`
names the provider apart from the model, by its key:

<!-- snippet: agent-model -->
<a id='snippet-agent-model'></a>
```cs
WithChatOptions()
    .WithProvider("openai")
    .WithModel("gpt-5-mini")
    .WithTemperature(0.3f)
    .Configurable(o => o.ModelId)
    .Configurable(o => o.Instructions)
    .Configurable(o => o.Temperature);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/SupportAgent.cs#L15-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-agent-model' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Configurable(o => o.ModelId)` adds `Provider` and `Model` to the agent's
[`Settings`](./generated-members.md#settings), so stored settings or a run can pick another provider and model. Each
layers on its own ([How a run finds its client and model](#how-a-run-finds-its-client-and-model)), so an agent may
name a model and leave its provider to the default, or name a provider and leave the model to the client. A settings
layer may name a provider for an agent that names none in code, as a string.

Leave out `WithProvider` and `WithModel` but keep `Configurable(o => o.ModelId)`, and the choice is the user's.
Every run then takes its provider and model from stored settings or from the run's own settings, and a run without a
provider takes the default provider. Store the pick under a settings id, from a settings page that offers your
providers and their models, for example:

<!-- snippet: configure-settings -->
<a id='snippet-configure-settings'></a>
```cs
await support.WithSettingsId(42).UpdateSettingsAsync(settings => settings with
{
    Provider = "anthropic",
    Model = "claude-sonnet-5-5",
    Instructions = "Answer in German.",
    SearchTickets = settings.SearchTickets with { Limit = 20 }
});
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/AgentSettings.cs#L14-L22' title='Snippet source file'>snippet source</a> | <a href='#snippet-configure-settings' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A provider in settings picks among the clients your app registered, and so whose key pays for the run. So a
settings page offers the providers the user may pick, rather than taking one from the request as it is
([Settings from a request](./settings-and-stores.md#settings-from-a-request)).

## The provider id type

A provider is the key an agent passes to `WithProvider`, and that key's type is the agent's provider id type.
`WithProvider("openai")` names a `string`, which suits most apps. You may name providers by a type of
your own instead: an enum suits providers known in code, so the compiler checks each one you name, and a `Guid` suits
providers that are rows in your database. Each agent takes the type from its own `WithProvider`, so one app can run an
agent of enum providers beside agents of strings.

Pass a value of your type to `WithProvider`, here a member of the Native AOT sample's enum:

<!-- snippet: provider-enum -->
<a id='snippet-provider-enum'></a>
```cs
internal enum Provider
{
    Scripted
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Console/Chat/Providers.cs#L6-L11' title='Snippet source file'>snippet source</a> | <a href='#snippet-provider-enum' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: provider-enum-model -->
<a id='snippet-provider-enum-model'></a>
```cs
WithChatOptions()
    .WithProvider(Provider.Scripted)
    .WithModel("scripted-model")
    .WithTemperature(0.2f)
    .Configurable(o => o.ModelId)
    .Configurable(o => o.Temperature);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Console/Companies/ResearchAgent.cs#L14-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-provider-enum-model' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Register the provider's client under the enum's value, as you register one under a string:

<!-- snippet: provider-enum-client -->
<a id='snippet-provider-enum-client'></a>
```cs
services.AddKeyedChatClient(Provider.Scripted, new ScriptedChatClient());
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Console/Program.cs#L23-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-provider-enum-client' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- Keyed services take keys of any type, so the runs of this agent find the client under `Provider.Scripted`, and
  the runs of an agent with string providers the clients under their strings, in one app. A run of this agent that
  names no provider takes the default provider, whatever its type.
- With `Configurable(o => o.ModelId)`, the agent's `Settings` store its provider, so a user's pick is a `Provider`
  too. An agent that makes its model configurable and names no provider in code, without `WithProvider`, stores
  providers as strings.
- A stored provider that the type no longer has, such as an enum member you renamed or removed, fails the load of
  its settings and every run that applies them, naming the stored text
  ([The stored JSON](./settings-and-stores.md#the-stored-json)). Change the stored values before you ship the rename.
- `Settings` store a provider as a single value, so an agent whose `Settings` store one needs a string, a number, a
  `Guid` or an enum ([TSH029](./diagnostics.md#tsh029)). The generated `Settings` name the type in a file of their
  own, so it may not be nested as `private` or `protected` or be a `file` type, and a public agent's must be public
  ([TSH006](./diagnostics.md#tsh006)).

## Choosing at the call site

`WithProvider` and `WithModel` on the agent's host return a copy of the host that runs on the provider and model you
name, as [`WithSettingsId`](./settings-and-stores.md#ids-of-your-own-types) returns one for a settings id:

<!-- snippet: call-site-provider -->
<a id='snippet-call-site-provider'></a>
```cs
var premium = await support
    .WithProvider("anthropic")
    .WithModel("claude-sonnet-5-5")
    .RunAsync("Where is my refund?");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/RunningAgents.cs#L75-L80' title='Snippet source file'>snippet source</a> | <a href='#snippet-call-site-provider' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- What the call site names wins over the agent's code and over every settings layer. The model needs no
  `Configurable(o => o.ModelId)`: the allow list guards what stored data may change, and the call site is your app's
  code.
- The provider serves the whole run, and the model the host's agent alone
  ([How a run finds its client and model](#how-a-run-finds-its-client-and-model)). A document handed here wins over
  your resolver, which the run then does not ask.
- A copy leaves the host it came from as it was, and a later copy keeps what an earlier one named, so
  `support.WithSettingsId(42).WithProvider("anthropic")` carries both. A copy whose result your code drops changes
  nothing, which the analyzer reports ([TSH041](./diagnostics.md#tsh041)).
- `IAgentHost`, the host of an agent your code does not name, has the same copies
  ([The catalog](./registration.md#the-catalog)). Their signatures are in
  [`WithProvider` and `WithModel`](./generated-members.md#withprovider-and-withmodel).

## The summary model

[Compaction](./conversations.md#compaction) summarizes the oldest turns with the run's own model unless you name
another. In code you name only the model, and the run's provider serves it:

<!-- snippet: long-running-options -->
<a id='snippet-long-running-options'></a>
```cs
WithRunOptions()
    .WithMode(AgentMode.Plan)
    .WithMaxToolIterations(500)
    .WithMaxInputTokens(150_000)
    .WithSummaryModel("claude-haiku-5-5")
    .Configurable(r => r.MaxToolIterations)
    .Configurable(r => r.SummaryModel);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/CodingAgent.cs#L24-L32' title='Snippet source file'>snippet source</a> | <a href='#snippet-long-running-options' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

With `Configurable(r => r.SummaryModel)`, stored settings or a run may name another provider for it too:

<!-- snippet: summary-provider -->
<a id='snippet-summary-provider'></a>
```cs
var settings = new CodingAgent.Settings
{
    SummaryProvider = "openai",
    SummaryModel = "gpt-5-mini"
};
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.cs#L152-L158' title='Snippet source file'>snippet source</a> | <a href='#snippet-summary-provider' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

| Named | The summary runs on |
|---|---|
| Nothing | The run's provider and model |
| `WithSummaryModel(model)`, or `SummaryModel` in settings | The run's provider, that model |
| `SummaryProvider` and `SummaryModel` in settings | That provider, that model |
| `SummaryProvider` alone in settings | That provider, the run's model |
| A provider the call site names | That provider; a `SummaryProvider` in settings is ignored, and a `SummaryModel` still applies |

::: warning The summary model follows the run's provider
The run's provider is whichever provider the layers resolved for that run, so it changes when a user switches the
agent to another provider. The summary model named in code then goes to that provider too, which may not know it.
Make the summary model configurable wherever users switch providers.
:::

A summary call that fails does not end the run, whether the model is down, its provider throws for it, or the run's
provider does not know it:

1. When the summary named a model or a provider of its own, the run's own provider and model write the summary
   instead.
2. When that call fails too, or the run's own model was the one asked, the run's call goes out without a summary and
   with the oldest tool results cleared. The provider answers it, or rejects it for its length.

Typeshift logs each failed summary call as a warning and records its exception on the run's span. Watch for them,
because every compaction asks a failing summary model again before it falls back.

Only a call fails that softly. A `SummaryProvider` that no client is registered for fails the run when it starts,
as the run's own provider does, if the run can compact because it has a `MaxInputTokens`
([How a run finds its client and model](#how-a-run-finds-its-client-and-model)).

## A real client

Each provider's client library has an adapter to `IChatClient` for Microsoft.Extensions.AI. Add your provider's
package and register one client for the provider, as the snippets below the table show for the first three:

| Provider | Package | The client |
|---|---|---|
| OpenAI | [`Microsoft.Extensions.AI.OpenAI`](https://www.nuget.org/packages/Microsoft.Extensions.AI.OpenAI) | `OpenAIClient` |
| Anthropic | [`Anthropic`](https://www.nuget.org/packages/Anthropic) | `AnthropicClient` |
| Ollama, LM Studio | `Microsoft.Extensions.AI.OpenAI` | `OpenAIClient`, at the server's endpoint |
| Azure OpenAI | [`Azure.AI.OpenAI`](https://www.nuget.org/packages/Azure.AI.OpenAI), with `Microsoft.Extensions.AI.OpenAI` | `AzureOpenAIClient`, at your resource's endpoint and adapted as `OpenAIClient` is ([Microsoft's quickstart](https://learn.microsoft.com/dotnet/ai/quickstarts/build-chat-app?pivots=azure-openai)) |

An agent that offers an MCP server the model provider connects needs a client that sends the server to the provider,
and the default clients of OpenAI's and Anthropic's packages drop it
([Servers the model provider connects](./mcp.md#servers-the-model-provider-connects)).

For OpenAI, add the `Microsoft.Extensions.AI.OpenAI` package:

```bash
dotnet add package Microsoft.Extensions.AI.OpenAI
```

Then register one client for the provider:

<!-- snippet: openai-client -->
<a id='snippet-openai-client'></a>
```cs
var openAi = new OpenAIClient(apiKey)
    .GetChatClient("gpt-5-mini")
    .AsIChatClient();

services.AddKeyedChatClient("openai", openAi);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.cs#L44-L50' title='Snippet source file'>snippet source</a> | <a href='#snippet-openai-client' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- Typeshift names the model in every request as `ChatOptions.ModelId`, so this one client serves every OpenAI model
  your agents name. The model you pass to `GetChatClient` answers only a run that names no model.
- `OpenAIClient` is in the `OpenAI` namespace. Read the API key from your app's configuration, never from code.

For Anthropic, add the `Anthropic` package, which brings its own adapter:

```bash
dotnet add package Anthropic
```

<!-- snippet: anthropic-client -->
<a id='snippet-anthropic-client'></a>
```cs
var anthropic = new AnthropicClient { ApiKey = apiKey }
    .AsIChatClient("claude-sonnet-5-5");

services.AddKeyedChatClient("anthropic", anthropic);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.Anthropic.cs#L12-L17' title='Snippet source file'>snippet source</a> | <a href='#snippet-anthropic-client' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`AnthropicClient` is in the `Anthropic` namespace, and `AsIChatClient` in `Microsoft.Extensions.AI`. As with
OpenAI's client, the run's model goes out in every request, and the model you pass to `AsIChatClient` answers only a
run that names none.

A local server with an OpenAI-compatible API, such as LM Studio or Ollama, works with the OpenAI package. Point the
client at its endpoint, `http://localhost:1234/v1` for LM Studio or `http://localhost:11434/v1` for Ollama, and name
its models in `WithModel`, here as `WithProvider("local").WithModel("qwen3-8b")`. `ApiKeyCredential` is in the
`System.ClientModel` namespace:

<!-- snippet: local-chat-client -->
<a id='snippet-local-chat-client'></a>
```cs
var options = new OpenAIClientOptions
{
    Endpoint = new Uri("http://localhost:1234/v1")
};

var local = new OpenAIClient(new ApiKeyCredential("none"), options)
    .GetChatClient("qwen3-8b")
    .AsIChatClient();

services.AddKeyedChatClient("local", local);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.cs#L55-L66' title='Snippet source file'>snippet source</a> | <a href='#snippet-local-chat-client' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Another provider works the same way, through the `IChatClient` its package offers. A fake client for tests reads the
same requests ([Testing an agent](./running-agents.md#testing-an-agent)).

## Providers from configuration

Your app can read its providers from [configuration](https://learn.microsoft.com/dotnet/core/extensions/configuration)
instead of code, so adding a provider or moving one to another endpoint changes only `appsettings.json`. A local
server takes any key, so its entry may hold one, such as `none`:

```json
{
  "Providers": {
    "openai": {},
    "local": { "Endpoint": "http://localhost:1234/v1", "ApiKey": "none" }
  }
}
```

Each entry under `Providers` becomes a keyed singleton `IChatClient`, registered under the entry's name, here for
providers with an OpenAI-compatible API:

<!-- snippet: providers-from-configuration -->
<a id='snippet-providers-from-configuration'></a>
```cs
foreach (var provider in configuration.GetSection("Providers").GetChildren())
{
    var options = new OpenAIClientOptions();
    if (provider["Endpoint"] is { } endpoint) options.Endpoint = new Uri(endpoint);

    var key = provider["ApiKey"]
        ?? throw new InvalidOperationException($"Providers:{provider.Key}:ApiKey is not configured.");

    var client = new OpenAIClient(new ApiKeyCredential(key), options)
        .GetChatClient("default")
        .AsIChatClient();

    services.AddKeyedChatClient(provider.Key, client);
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.cs#L71-L86' title='Snippet source file'>snippet source</a> | <a href='#snippet-providers-from-configuration' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- The entry's name, such as `openai`, is the provider your agents name in `WithProvider` and your users pick in their
  settings, so a run finds each client by it.
- Keep real keys out of `appsettings.json`. Your app's configuration reads `Providers:openai:ApiKey` from
  [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) in development and from the
  environment variable `Providers__openai__ApiKey` in every environment.
- A provider without a key fails at startup, so a missing secret never surfaces in the middle of a run.

For development, set the key in the app's project folder. `init` writes a `UserSecretsId` into the project file, which
`set` needs:

```bash
dotnet user-secrets init
dotnet user-secrets set "Providers:openai:ApiKey" "<your key>"
```

## Wrapping a client

You may wrap a provider's client before Typeshift gets it, with the `Use...` calls of Microsoft.Extensions.AI's
[client pipeline](https://learn.microsoft.com/dotnet/ai/microsoft-extensions-ai), for example to log each request.
`AddKeyedChatClient` registers the client and returns its builder, which resolves the `ILoggerFactory` from your
services:

<!-- snippet: wrapped-chat-client -->
<a id='snippet-wrapped-chat-client'></a>
```cs
var openAi = new OpenAIClient(apiKey)
    .GetChatClient("gpt-5-mini")
    .AsIChatClient();

services.AddKeyedChatClient("openai", openAi)
    .UseLogging();
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.cs#L111-L118' title='Snippet source file'>snippet source</a> | <a href='#snippet-wrapped-chat-client' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Wrap what concerns a single request, such as logging or a policy of your own written as a `DelegatingChatClient`
([Guarding the answer](./middleware.md#guarding-the-answer) shows one that changes what the model says). At
the `Trace` level, `UseLogging()` logs every message and answer in full, and those are your customers' data
([Message content](./observability.md#message-content)). Two wrappers repeat what Typeshift already does:

- `UseFunctionInvocation()` puts a second tool loop inside the one Typeshift runs, where tool calls would bypass
  your [tool middleware](./middleware.md) and the run's limits, such as `WithMaxToolIterations`. A run on such a
  client fails before it calls the model, with an `InvalidOperationException` that says to register the client
  without it. A wrapper of your own that hides the loop from `GetService` goes unnoticed. A tool that
  [requires approval](./tool-approval.md) still never runs there: the model reads that the call was not approved,
  your app is not asked, and Typeshift logs the event `CallWithoutVerdict` ([Logs](./observability.md#logs)).
- `UseOpenTelemetry()` records every model call again, on Microsoft.Extensions.AI's own source and meter. Typeshift
  already writes a `chat {model}` span and the metrics for each call ([Spans](./observability.md#spans)), so an app that
  listens to both sees every call twice.

A wrapper sits in the provider's place, so it receives a tool result that is a JSON object or array as text, the
JSON without white space ([Results](./toolsets.md#results)). The same holds for a client of your own that stands in
for a provider, such as a fake in your tests: where it reads a result, it parses that text.

### Retries

A client library retries on its own, since it knows which of its errors are worth another try. The OpenAI client
retries timeouts, rate limits and server errors three times by default, and its `RetryPolicy` sets how many times.
`ClientRetryPolicy` is in the `System.ClientModel.Primitives` namespace:

<!-- snippet: client-retries -->
<a id='snippet-client-retries'></a>
```cs
var options = new OpenAIClientOptions
{
    RetryPolicy = new ClientRetryPolicy(maxRetries: 5)
};

var openAi = new OpenAIClient(new ApiKeyCredential(apiKey), options)
    .GetChatClient("gpt-5-mini")
    .AsIChatClient();

services.AddKeyedChatClient("openai", openAi);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.cs#L136-L147' title='Snippet source file'>snippet source</a> | <a href='#snippet-client-retries' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A [model policy](#the-model-policy) retries too, and moves a run to another model or provider. Its tries multiply with
the client's, five of the client's for each of the policy's, so set one of the two: the client's retries for a call
that is merely tried again, the policy's rules when a failure should move the run elsewhere.

### Options of a provider's own

Some request options belong to one provider's API, such as whether OpenAI stores the completion, and
`ChatOptions` has no member for them. Microsoft.Extensions.AI's `RawRepresentationFactory` hands the provider's
client an options object of its own to start the request from. For every agent a client serves, set it where you
register the client, with `ConfigureOptions`:

<!-- snippet: client-request-options -->
<a id='snippet-client-request-options'></a>
```cs
var openAi = new OpenAIClient(apiKey)
    .GetChatClient("gpt-5-mini")
    .AsIChatClient();

services.AddKeyedChatClient("openai", openAi)
    .ConfigureOptions(options =>
        options.RawRepresentationFactory = _ => new ChatCompletionOptions { StoredOutputEnabled = false });
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.cs#L123-L131' title='Snippet source file'>snippet source</a> | <a href='#snippet-client-request-options' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

For one agent, set it in a [run middleware](./middleware.md), which sees the run's options before its model calls:

<!-- snippet: agent-request-options -->
<a id='snippet-agent-request-options'></a>
```cs
internal sealed class UnstoredBilling : IRunMiddleware
{
    public Task InvokeAsync(AgentRun run, Func<Task> next, CancellationToken cancellationToken)
    {
        if (run.Agent is BillingAgent)
            run.Options.RawRepresentationFactory = _ => new ChatCompletionOptions { StoredOutputEnabled = false };

        return next();
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/UnstoredBilling.cs#L6-L17' title='Snippet source file'>snippet source</a> | <a href='#snippet-agent-request-options' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

An agent's `WithChatOptions()` has no call for it: the factory is a function that runs, and an agent's chain only
records values ([How Typeshift reads your code](./how-typeshift-reads-your-code.md)).

## When a provider fails

What your code sees depends on whether the run fails before or after it stores its input in the conversation. The
words in the third column are in every such message, so you can search your logs for them:

| What fails | Exception | Message holds | The run's conversation |
|---|---|---|---|
| No provider and no default provider | `InvalidOperationException` | `which names no provider, and no default provider is registered` | Unchanged |
| A key nothing serves: the run's, its summary's when it can compact, a fallback's, or that of an agent it may reach | `InvalidOperationException` | `No chat client serves {run} on`, `Name a provider that has a client` | Unchanged |
| No model | `InvalidOperationException` | `No model is named for {run}` | Unchanged |
| Your resolver returns null, and no default provider takes the run | `InvalidOperationException` | `named none for the run`, `return a provider document from the resolver` | Unchanged |
| Your resolver returns a document without a `Kind` | `InvalidOperationException` | `named a provider document without a Kind` | Unchanged |
| Your resolver throws | Your resolver's exception | | Unchanged |
| A document and no connector | `InvalidOperationException` | `a document the run was handed, since no IChatProviderConnector is registered` | Unchanged |
| The connector returns null | `InvalidOperationException` | `The IChatProviderConnector returned no client for the provider` | Unchanged |
| The connector throws, such as for a kind it does not know | Your connector's exception | | Unchanged |
| The client runs a tool loop of its own | `InvalidOperationException` | `runs a tool loop of its own` | Unchanged |
| The summary call fails | None: the run goes on ([The summary model](#the-summary-model)) | | Goes on, with a summary by the run's own model or without one |
| A model call fails, such as on a wrong key, an unknown model or a rate limit that outlasts the retries, and no rule of the [model policy](#the-model-policy) handles it | The client library's exception, or `TimeoutException` for the policy's timeout | `sent no answer within` (the timeout) | Ends with an entry that holds an `ErrorContent` |
| A model call fails and a rule of the policy handles it | None: the call is tried again, or goes to another model or provider | | Holds nothing of the failed attempt |

- Typeshift finds the run's clients before the run stores its input, so every row marked "Unchanged" leaves the
  conversation's entries as they were, and fails before the run's `invoke_agent` span starts. The run has loaded the
  conversation by then, and saved a mode its own settings name ([How a run works](./how-a-run-works.md#the-steps)).
  Run the agent again once you fix the cause.
- A run that fails later has stored its input already ([What is stored](./conversations.md#what-is-stored)), so
  running the agent again with the same input puts it into the conversation twice. `RetryAsync` continues the run
  that failed from its stored steps instead ([Retrying a failed run](./conversations.md#retrying-a-failed-run)).
- The OpenAI client throws a `ClientResultException`, from `System.ClientModel`, with the HTTP status in `Status`. A
  timeout that outlasts the retries throws an `AggregateException` instead.
- A streaming run throws each of these from the loop over its updates.
- Typeshift checks only that a model's name is not blank: `WithModel` and `WithSummaryModel` throw an
  `ArgumentException` for a blank model, and a save refuses blank settings
  ([What a save refuses](./settings-and-stores.md#what-a-save-refuses)). It never checks that the model exists: the
  provider rejects an unknown one when a run calls it, so a typo saved on a settings page fails a later run. Check
  the pick against the models the provider offers when your settings page saves it.
- [Errors at run time](./diagnostics.md#errors-at-run-time) lists each message with its fix.

### The model policy

A model policy says what a run does when a model call fails before any of its answer reached your app: try the call
again, move to another model or another provider, or give up waiting. You write it inline, from
`ModelPolicy.Handle(...)`, the way Polly's policies read. An agent declares its own in its run options:

<!-- snippet: model-policy -->
<a id='snippet-model-policy'></a>
```cs
WithRunOptions()
    .WithModelPolicy(ModelPolicy
        .Handle(ModelFailure.Transient).Retry(2, delay: TimeSpan.FromSeconds(1))
        .Or(ModelFailure.Transient | ModelFailure.Rejected).FallbackTo("openai", "gpt-5-mini")
        .Timeout(TimeSpan.FromSeconds(30)));
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/HelpCenterAgent.cs#L16-L22' title='Snippet source file'>snippet source</a> | <a href='#snippet-model-policy' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

| Call | Does | Limits |
|---|---|---|
| `ModelPolicy.None` | One attempt for each model call, as a run without a policy makes | |
| `ModelPolicy.Handle(failures)`, `Or(failures)` | Start a rule for the kinds of failure it handles | At least one kind |
| `Retry(times, delay, backoff)` | Tries the call again on the same provider and model | `times` 1 or more; `delay` zero unless set, from zero to `uint.MaxValue - 1` milliseconds; `backoff` 2 unless set, finite and 1 or more |
| `FallbackToModel(model)` | Moves the run to another model | `model` not blank |
| `FallbackToProvider(provider)` | Moves the run to another provider, with the model it is on | A key, or a document whose `Kind` is not blank |
| `FallbackTo(provider, model)` | Moves the run to another provider and model | As both above |
| `Timeout(untilFirstUpdate)` | Fails an attempt that waits longer for its first update | Above zero and at most `uint.MaxValue - 1` milliseconds, about 49.7 days, or `Timeout.InfiniteTimeSpan` |

A call whose argument breaks its limit throws an `ArgumentOutOfRangeException`, or an `ArgumentException` for a
blank model or `Kind`.

- A model call starts on the pair of provider and model the run resolved. When it fails, the failure gets a kind
  ([Which failure is which](#which-failure-is-which)), and the first rule, top to bottom, that handles the kind and is
  not used up applies. A failure no rule handles reaches your code as the client threw it.
- `Retry` tries up to `times` for each model call of the run and each pair. It waits `delay` before the first try and
  multiplies each later wait by `backoff`.
- A fallback moves the run to another pair for the rest of its model calls, and each fallback applies once in a run.
  A fallback to a provider keeps the model the run is on, for one model that two vendors serve; `FallbackTo` names
  both, for a vendor that names the model otherwise. A provider is a key or a
  [provider document](#provider-documents).
- A fallback declared in an agent's code applies whichever provider the run is on, a document included. A call site
  that must keep the run on its document hands a policy of its own
  ([A policy at the call site](#a-policy-at-the-call-site)).
- `Timeout` counts from the start of an attempt to its first update when the run streams, or to the response when it
  does not. An attempt that waits longer fails as a `Timeout`, which a rule may handle; without one, the run throws a
  `TimeoutException`. An answer that started keeps coming, however long it takes.
- A run checks that a client serves every provider its policy falls back to when it starts, as it checks its own, so
  a fallback nothing serves fails the run before it stores anything, not on the night the first provider is down.
- The policy sits below the steps a conversation stores, so the conversation holds nothing of a failed attempt and
  the user's message once. Once the first update of a streaming answer reached your app, nothing is tried again: the
  failure comes out of the stream, and `RetryAsync` continues the run
  ([Retrying a failed run](./conversations.md#retrying-a-failed-run)).
- Settings cannot store a policy, so `Configurable(r => r.ModelPolicy)` is [TSH012](./diagnostics.md#tsh012).

Each retry and each fallback is an event on the run's span, and each attempt has a chat span of its own
([Spans](./observability.md#spans)). The entry of the answer names the provider and the model that gave it.

::: warning The model policy is experimental
`ModelPolicy`, `ModelFailure`, `WithModelPolicy`, `Agent.ModelPolicy` and `ClassifyModelFailure` may still change
before Typeshift 1.0. Code that uses them gets the compiler error `TYPESHIFT001` until it says it knows: add
`#pragma warning disable TYPESHIFT001` to the file, or `TYPESHIFT001` to the project's `NoWarn`.
:::

### A policy at the call site

The code that runs an agent may hand a run another policy, as it hands it a provider
([Choosing at the call site](#choosing-at-the-call-site)). `Agent.ModelPolicy` is the one the agent's code declares,
to start from:

<!-- snippet: call-site-model-policy -->
<a id='snippet-call-site-model-policy'></a>
```cs
var patient = helpCenter.Agent.ModelPolicy.Timeout(TimeSpan.FromMinutes(2));

var answer = await helpCenter
    .WithModelPolicy(patient)
    .RunAsync("How do I change my plan?");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/ModelPolicies.cs#L24-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-call-site-model-policy' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- The policy of the call site replaces the agent's for the run. Build it from what your app knows when the run
  starts, such as a fallback to a key of your app's when the document's account rejects or limits the call:
  `ModelPolicy.Handle(ModelFailure.Auth | ModelFailure.RateLimit).FallbackToProvider("house")`.
- It serves the whole run: the agent's sub-agents, the agents it hands off to and the summary of a long conversation.
  A sub-agent goes by its own declared policy only in a run that was handed none.

### Which failure is which

Typeshift references no vendor's client library, so it tells the kind of a failure from .NET's own exceptions:

| The model call threw | Kind |
|---|---|
| An `OperationCanceledException` for a token your app cancelled | None: it reaches your code as it is |
| The policy's timeout; a `TimeoutException`; a cancellation your app did not ask for; status 408 or 504 | `Timeout` |
| Status 429 | `RateLimit` |
| Status 401 or 403 | `Auth` |
| Another status of 500 or more; an `HttpRequestException` without a status; a `SocketException`; an `IOException` | `Unavailable` |
| Status 400, 404, 413 or 422, such as for an unknown model or an input too long | `Rejected` |
| Anything else | `Unknown` |

A status is the `StatusCode` of an `HttpRequestException`. `ModelFailure.Transient` is `RateLimit`, `Timeout` and
`Unavailable` together, and `ModelFailure.Any` is every kind.

A client library throws exceptions of its own, as the OpenAI client throws a `ClientResultException` with the status
in `Status`, and those are `Unknown` until your app says what they are. Tell their kind on the registration chain:

<!-- snippet: classify-model-failure -->
<a id='snippet-classify-model-failure'></a>
```cs
services.AddTypeshift()
    .WithOptions(options => options.ClassifyModelFailure = exception => exception switch
    {
        ClientResultException failed => ModelFailure.FromStatus(failed.Status),
        _ => null
    });
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.cs#L99-L106' title='Snippet source file'>snippet source</a> | <a href='#snippet-classify-model-failure' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- Your function answers first, for every failure but your app's own cancellation and the policy's timeout. Null
  leaves the exception to Typeshift's table, and `ModelFailure.None` lets it reach your code as it is.
  `ModelFailure.FromStatus(status)` reads a status as the table does.
- Runs call your function at the same time, so make it thread-safe.
- An `Unknown` failure that no rule of the run's policy can handle logs the warning `UnknownModelFailure`, once for
  each exception type, which names the type to classify ([Logs](./observability.md#logs)). Otherwise a retry that
  never fires looks like a policy that does not work.
- `ContentFilter` comes from your function alone, since no status tells it. A rule for it sends the content one
  vendor refused to another, so decide whether your app wants that. A refusal that arrives as an ordinary answer is
  no failure at all.

## Related

- [Running an agent](./running-agents.md): the run's services.
- [How a run works](./how-a-run-works.md): the steps of a run.
- [Settings and stores](./settings-and-stores.md#settings-layering): where each of a run's values comes from.
- [Registration](./registration.md#the-chain): the chain calls and their lifetimes.
- [Builders](./builders.md#chatoptionsbuilder): every chat and run option.
- [Observability](./observability.md): the spans and metrics of each model call.
- [Diagnostics](./diagnostics.md#errors-at-run-time): each error a run can throw, with its fix.
- [Glossary](./glossary.md): provider, provider document, connector.
