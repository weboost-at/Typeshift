---
title: Running agents
description: Run an agent through its host, change provider, model or settings for one run, get typed answers, stream, and test it.
---

# Running agents

You run an agent through its host, `AgentHost<TAgent>`. A run takes the user's message and returns
Microsoft.Extensions.AI's `ChatResponse`, with the tool calls the model made on the way.

## Run an agent

<!-- snippet: run -->
<a id='snippet-run'></a>
```cs
await using var scope = provider.CreateAsyncScope();
var support = scope.ServiceProvider.GetRequiredService<AgentHost<SupportAgent>>();

var answer = await support.RunAsync("Where is my refund?");

Console.WriteLine($"{answer.Messages[^1].AuthorName}: {answer.Text}");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/RunningAgents.cs#L14-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-run' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Pass your request's or job's `CancellationToken` as the second argument. It reaches the model calls and the tools.
[Dependency injection](./dependency-injection.md) shows where the host comes from.

### Images and files

`RunAsync` also takes a `ChatMessage`, so the message can carry images or files:

<!-- snippet: run-message -->
<a id='snippet-run-message'></a>
```cs
var question = new ChatMessage(
    ChatRole.User,
    [
        new TextContent("Is this the charge on my statement?"),
        new DataContent(statement, "image/png")
    ]);

var charge = await support.RunAsync(question, ct);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/RunningAgents.cs#L36-L45' title='Snippet source file'>snippet source</a> | <a href='#snippet-run-message' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Whether the model reads them depends on the provider and model.

## Change settings, provider or model for one run {#per-run-choices}

Each `With...` call returns a copy of the host for that choice and leaves the original unchanged. Chain as many as you
need:

| Call | For this run |
|---|---|
| `WithSettingsId(id)` | Applies the settings stored under the id, for example a customer's |
| `WithConversationId(id)` | Continues and stores that [conversation](./conversations.md) |
| `WithProvider(key)`, `WithModel(name)` | Switches provider and model ([Choosing at the call site](./models.md#choosing-at-the-call-site)) |
| `WithModelPolicy(policy)` | Replaces the agent's [model policy](./models.md#the-model-policy) |
| `settings: new TAgent.Settings { ... }` | Overrides configurable values for this run only |

<!-- snippet: run-with-settings-id -->
<a id='snippet-run-with-settings-id'></a>
```cs
var settingsId = 42;

var stored = await support.WithSettingsId(settingsId).RunAsync("Where is my refund?");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/RunningAgents.cs#L67-L71' title='Snippet source file'>snippet source</a> | <a href='#snippet-run-with-settings-id' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Run settings are the agent's generated `Settings` record. Values you leave `null` keep what the stored settings or
the agent's code say:

<!-- snippet: run-settings -->
<a id='snippet-run-settings'></a>
```cs
var run = new SupportAgent.Settings
{
    Provider = "anthropic",
    Model = "claude-sonnet-5-5",
    Temperature = 0,
    SearchTickets = new TicketToolset.SearchTicketsOverrides { IncludeClosed = true },
    SearchArticles = new KnowledgeToolset.SearchArticlesOverrides { Language = "de" }
};

var thorough = await support.WithSettingsId(settingsId).RunAsync("Where is my refund?", settings: run);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/RunningAgents.cs#L98-L109' title='Snippet source file'>snippet source</a> | <a href='#snippet-run-settings' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

[Settings](./settings-and-stores.md#settings-layering) explains which layer wins.

## Get a typed answer {#structured-output}

`RunAsync<T>` asks the model for JSON in `T`'s schema and returns it typed in `Result`:

<!-- snippet: structured-output -->
<a id='snippet-structured-output'></a>
```cs
var report = await support.WithSettingsId(settingsId).RunAsync<RefundStatus>("Summarize the refund.");

Console.WriteLine($"{report.Result.Invoice}: {report.Result.State}");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/RunningAgents.cs#L113-L117' title='Snippet source file'>snippet source</a> | <a href='#snippet-structured-output' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: structured-output-type -->
<a id='snippet-structured-output-type'></a>
```cs
internal sealed record RefundStatus(string Invoice, RefundState State, DateOnly? Expected);

internal enum RefundState
{
    Requested,
    Approved,
    Paid
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/RunningAgents.cs#L210-L219' title='Snippet source file'>snippet source</a> | <a href='#snippet-structured-output-type' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- `T`'s XML docs describe its properties to the model.
- `Result` throws when the model answered something else, or when the run ended waiting for an approval.
  `TryGetResult` checks without throwing:

<!-- snippet: typed-run-try -->
<a id='snippet-typed-run-try'></a>
```cs
var chat = support.WithSettingsId(settingsId).WithConversationId(conversationId);

var closing = await chat.RunAsync<RefundStatus>("Close ticket 1234.");

if (closing.TryGetResult(out var status))
    Console.WriteLine($"{status.Invoice}: {status.State}");
else
    Console.WriteLine($"No result yet: {closing.Decisions.Count} decision waits for an answer.");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/RunningAgents.cs#L123-L132' title='Snippet source file'>snippet source</a> | <a href='#snippet-typed-run-try' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Stream the answer {#streaming}

`RunStreamingAsync` yields the model's updates as they arrive, with tool calls running between them:

<!-- snippet: streaming -->
<a id='snippet-streaming'></a>
```cs
await foreach (var update in support.WithSettingsId(settingsId).RunStreamingAsync("Where is my refund?"))
    Console.Write(update.Text);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/RunningAgents.cs#L153-L156' title='Snippet source file'>snippet source</a> | <a href='#snippet-streaming' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- The stream is the run: reading it calls the model, so you can read it once.
- After the last update, `Response` holds the whole `ChatResponse`. `RunStreamingAsync<T>` streams a typed answer the
  same way, with the typed result in `Response.Result`.

## Test an agent {#testing-an-agent}

Run the agent on a fake `IChatClient` that answers from a script. No provider gets called, and each test gets the
same answers. The sample's `ScriptedChatClient` returns its messages in order and records what each call was sent:

<!-- snippet: scripted-chat-client -->
<a id='snippet-scripted-chat-client'></a>
```cs
// A model for tests: it answers each call with the next message of its script, and keeps what each call was sent
internal sealed class ScriptedChatClient(params ChatMessage[] script) : IChatClient
{
    private readonly Queue<ChatMessage> _script = new(script);

    public List<(IReadOnlyList<ChatMessage> Messages, ChatOptions? Options)> Calls { get; } = [];

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Calls.Add(([.. messages], options));
        return Task.FromResult(new ChatResponse(_script.Dequeue()));
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var response = await GetResponseAsync(messages, options, cancellationToken);

        foreach (var update in response.ToChatResponseUpdates())
            yield return update;
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/ScriptedChatClient.cs#L6-L40' title='Snippet source file'>snippet source</a> | <a href='#snippet-scripted-chat-client' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: testing-an-agent -->
<a id='snippet-testing-an-agent'></a>
```cs
var arguments = new Dictionary<string, object?> { ["city"] = "Vienna" };

var model = new ScriptedChatClient(
    new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("call_1", "find_companies", arguments)]),
    new ChatMessage(ChatRole.Assistant, "Found three companies in Vienna."));

await using var runtime = TypeshiftRuntime.Create(model);
await using var research = runtime.CreateHost<ResearchAgent>();

var answer = await research.RunAsync("Which companies are in Vienna?");

var sent = model.Calls[0].Options!;

var result = model.Calls[1].Messages
    .SelectMany(message => message.Contents)
    .OfType<FunctionResultContent>()
    .Single();
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Testing.cs#L16-L34' title='Snippet source file'>snippet source</a> | <a href='#snippet-testing-an-agent' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- `sent` holds what the model received: `ModelId`, `Instructions` and the offered `Tools`. Assert on them to test
  what the agent declares and what settings change.
- The runtime keeps settings and conversations in memory, so tests need no database.
- A tool is a static method, so you can also test it on its own by calling it with its settings.

## Use the agent from other libraries

### Use the agent as an IChatClient {#the-raw-path}

When a library wants an `IChatClient`, create one from the agent. It's the run's whole pipeline: instructions, tools,
settings, middleware and the tool loop:

<!-- snippet: raw-path -->
<a id='snippet-raw-path'></a>
```cs
using var client = await support.WithSettingsId(settingsId).CreateChatClientAsync(settings: run);

var response = await client.GetResponseAsync("Where is my refund?");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/RunningAgents.cs#L160-L164' title='Snippet source file'>snippet source</a> | <a href='#snippet-raw-path' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A call with options of its own may change the conversation id, the response format and add tools. Everything else
comes from the settings you create the client with.

### Use an agent in Agent Framework

Wrap that client in Microsoft Agent Framework's `AIAgent` to use your agent in its workflows:

<!-- snippet: agent-framework -->
<a id='snippet-agent-framework'></a>
```cs
using var client = await support.WithSettingsId(settingsId).CreateChatClientAsync();

AIAgent agent = client.AsAIAgent(new ChatClientAgentOptions
{
    Name = support.Agent.Name,
    Description = support.Agent.Description,
    UseProvidedChatClientAsIs = true
});

var answer = await agent.RunAsync("Where is my refund?");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/AgentFramework.cs#L18-L29' title='Snippet source file'>snippet source</a> | <a href='#snippet-agent-framework' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`UseProvidedChatClientAsIs = true` keeps Agent Framework from adding a second tool loop. Create the client on a host
with a conversation id, and Typeshift stores the conversation.

## What happens in a run {#what-a-run-does}

1. Loads the conversation, if the run has an id.
2. Resolves the options: the agent's code, then stored settings, then run settings. It picks the chat client here,
   so a provider without a client fails now, before anything is stored.
3. Runs your [run middleware](./middleware.md#wrap-every-run) and [context providers](./middleware.md#context-providers).
4. Loops: stores new steps, compacts if needed, calls the model, then runs the requested tools through approval and
   tool middleware. It stops at a final answer, or when a call waits for your app.

Your tools, middleware and store run on the thread pool, not on a UI thread's synchronization context. A tool that
changes the UI posts to it, for example with `Dispatcher.InvokeAsync`.

## Related

- [Dependency injection](./dependency-injection.md)
- [Providers and models](./models.md)
- [Conversations](./conversations.md)
- [API reference](./reference.md#the-agent-host): every member of the host
