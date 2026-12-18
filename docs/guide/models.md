---
title: Providers and models
description: Register a chat client per provider, pick a provider and model per agent or per run, and decide what happens when a model call fails.
---

# Providers and models

Typeshift runs on any Microsoft.Extensions.AI `IChatClient`. You register one client per provider, an agent names the
provider and model it wants, and any single run can switch both.

## Provider and model

- A **provider** is a key, such as `"openai"`, under which your app registers an `IChatClient`.
- A **model** is a name, such as `"gpt-5-mini"`, that goes out with every request as `ChatOptions.ModelId`. One client
  therefore serves every model of its provider.

Provider and model are resolved separately, so an agent can fix its model and leave the provider to a default, or
the other way round.

## Registering clients

With one provider, register its client for every agent:

<!-- snippet: chat-client -->
<a id='snippet-chat-client'></a>
```cs
services.AddChatClient(openAi);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.cs#L37-L39' title='Snippet source file'>snippet source</a> | <a href='#snippet-chat-client' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<a id="the-default-provider"></a>

With several, register one client per provider under its key, and name the default for agents that don't pick one:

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

[Setting up a client](#setting-up-a-client) shows OpenAI, Anthropic and local servers.

<a id="the-provider-id-type"></a>

## Pick a provider and model in an agent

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

- Both calls are optional. Without `WithProvider` the run takes the default provider. Without `WithModel` it takes
  the client's own default model, the one you built the client with.
- A key can be a string, an enum or a `Guid`, anything the container accepts as a service key. With an enum the
  compiler checks every name.
- `Configurable(o => o.ModelId)` lets stored or run settings change both provider and model
  ([Settings](./settings-and-stores.md)).

## Choosing at the call site

Your code can switch provider and model for one run. This needs no `Configurable`:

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

- The call site wins over settings and the agent's code.
- The provider serves the whole run: sub-agents, handoffs and summaries. The model applies only to this agent.
- `WithProvider` and `WithModel` return a copy of the host, so `support` itself is unchanged.

To let users pick, make the model configurable and store their choice per customer:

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

A stored provider decides whose API key pays for the run, so only offer the providers a user may pick.

## How a run finds its provider and model

A run takes the first source in this table that names a value:

| Order | Provider | Model |
|---|---|---|
| 1 | `host.WithProvider(...)` at the call site | `host.WithModel(...)` at the call site |
| 2 | Run settings, then stored settings (if configurable) | Same |
| 3 | The agent's `WithProvider(...)` | The agent's `WithModel(...)` |
| 4 | Your [default provider resolver](#a-default-provider-per-run) | The resolved provider document's `Model` |
| 5 | `WithDefaultProvider(key)` | The client's own default model |
| 6 | The client from `AddChatClient(...)` or `TypeshiftRuntime.Create(client)` | |

A settings layer that sets only `Model` keeps the provider from below. To switch providers, set both.

## When something doesn't match

Typeshift checks the provider side when a run starts, before it stores anything or calls a model. You fix the cause
and run again.

| Situation | Result |
|---|---|
| A key with no client registered, such as a typo in `WithProvider("opneai")` | `InvalidOperationException` listing the registered keys. Keys match exactly, so `"OpenAI"` isn't `"openai"`, and there's no silent fall back to the default. |
| No provider anywhere and no default | `InvalidOperationException` |
| No model anywhere and the client has no default | `InvalidOperationException` |
| A sub-agent, handoff target, fallback or summary provider with no client | Fails at the start of the run, not on first use |
| A client that runs its own tool loop (`UseFunctionInvocation()`) | `InvalidOperationException`: register the client without it |
| A model name the provider doesn't know | Typeshift doesn't validate model names. The provider rejects the call, and you get the client library's exception, or the [model policy](#the-model-policy) handles it as `Rejected` |
| A model call fails mid-run (bad key, rate limit, outage) | The client library's exception, unless the model policy handles it. The conversation keeps the error; `RetryAsync` continues the run ([Retrying a failed run](./conversations.md#retrying-a-failed-run)) |

Check a user's model pick against what the provider offers when your settings page saves it, since a typo there only
fails later runs. [Errors at run time](./diagnostics.md#errors-at-run-time) lists each message.

<a id="providers-your-customers-bring"></a>

## Provider documents

When providers are only known at run time, such as a key per tenant or a local server a user adds, describe them as
data. Derive a record from `ChatProvider` and keep it in your own storage:

<!-- snippet: provider-document -->
<a id='snippet-provider-document'></a>
```cs
// A provider document: a record your app keeps in its own storage, with the members it needs
internal sealed record StoredProvider(Guid Id, int Owner) : ChatProvider;
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/StoredProvider.cs#L3-L6' title='Snippet source file'>snippet source</a> | <a href='#snippet-provider-document' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`ChatProvider` has `Kind` (which client to build), `Name`, `Endpoint`, `ApiKey` and `Model`. Hand a document to a
run in place of a key:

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

### The connector

One class of yours turns a document into a client:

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

- Typeshift caches one client per equal document and disposes it after 10 minutes without use
  (`TypeshiftOptions.ProviderClientIdleTime`). A rotated key is a new document, so it gets a new client.
- The connector is scoped, but the client outlives the scope: build it from the document alone.
- `ApiKey` never shows up in logs, spans or stored entries.

::: danger Never build a document from request input
A document picks the endpoint and the API key a run calls. Load it from your storage by an id your app derives, such
as the authenticated customer's, not from what the request sends.
:::

### A default provider per run

For "every run of tenant X uses tenant X's key", register a resolver. It runs in the run's scope, so it can read the
current customer:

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

- It's asked only when no call site, setting or agent names a provider, and at most once per run.
- Returning `null` falls back to `WithDefaultProvider` or the default client. With neither, the run fails.

## The model policy

A model policy says what happens when a model call fails before any of its answer reached your app: retry, fall back
to another model or provider, or time out. It reads like Polly:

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

| Call | Does |
|---|---|
| `Handle(kinds)`, `Or(kinds)` | Starts a rule for these kinds of failure |
| `Retry(times, delay, backoff)` | Retries on the same provider and model |
| `FallbackToModel(model)`, `FallbackToProvider(provider)`, `FallbackTo(provider, model)` | Moves the rest of the run elsewhere, once per run |
| `Timeout(untilFirstUpdate)` | Fails an attempt that waits longer for its first update |

<a id="which-failure-is-which"></a>

| Kind | Raised for |
|---|---|
| `Timeout` | The policy's timeout, `TimeoutException`, status 408 or 504 |
| `RateLimit` | Status 429 |
| `Auth` | Status 401 or 403 |
| `Unavailable` | Status 5xx, network errors |
| `Rejected` | Status 400, 404, 413 or 422, such as an unknown model or a too-long input |
| `ContentFilter` | Only your classifier, below |
| `Unknown` | Anything else |

`Transient` is `RateLimit | Timeout | Unavailable`. Vendor libraries throw their own exceptions, such as OpenAI's
`ClientResultException`, which count as `Unknown` until you classify them:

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

- A failed attempt leaves nothing in the conversation, and each retry or fallback is an event on the run's span.
- The call site can replace the agent's policy for one run with `host.WithModelPolicy(policy)`.
- Client libraries retry on their own too (OpenAI three times). Set retries in one place, not both.

::: warning The model policy is experimental
`ModelPolicy` and its types may change before 1.0. Using them reports `TYPESHIFT001`, which you silence with
`#pragma warning disable TYPESHIFT001` or `<NoWarn>`.
:::

## The summary model

[Compaction](./conversations.md#compaction) summarizes old turns with the run's own model unless the agent names
another with `WithSummaryModel(...)`. That model goes to the run's provider, so if users can switch providers, make
`SummaryModel` configurable too. A failing summary call never fails the run: Typeshift falls back to the run's model,
then to clearing old tool results.

## Setting up a client

Each vendor's package adapts its client to `IChatClient`:

| Provider | Package |
|---|---|
| OpenAI | `Microsoft.Extensions.AI.OpenAI` |
| Anthropic | `Anthropic` |
| Azure OpenAI | `Azure.AI.OpenAI` with `Microsoft.Extensions.AI.OpenAI` |
| Ollama, LM Studio | `Microsoft.Extensions.AI.OpenAI`, at the server's endpoint |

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

<!-- snippet: anthropic-client -->
<a id='snippet-anthropic-client'></a>
```cs
var anthropic = new AnthropicClient { ApiKey = apiKey }
    .AsIChatClient("claude-sonnet-5-5");

services.AddKeyedChatClient("anthropic", anthropic);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.Anthropic.cs#L12-L17' title='Snippet source file'>snippet source</a> | <a href='#snippet-anthropic-client' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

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

The model you pass when building a client only serves runs that name no model. Keep API keys in configuration or
user secrets, never in code.

### Wrapping a client

`AddKeyedChatClient` returns Microsoft.Extensions.AI's client builder, so `.UseLogging()` and your own
`DelegatingChatClient`s work as usual. Two wrappers don't fit:

- `UseFunctionInvocation()`: Typeshift runs the tool loop itself, so a run on such a client fails.
- `UseOpenTelemetry()`: Typeshift already records every model call, so you'd see each call twice.

Options only one vendor's API has go through `RawRepresentationFactory`:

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

## Related

- [Agents](./defining-agents.md)
- [Running agents](./running-agents.md)
- [Settings](./settings-and-stores.md)
- [Diagnostics](./diagnostics.md#errors-at-run-time): every run-time error with its fix
