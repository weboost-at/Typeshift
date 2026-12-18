---
title: Middleware and context
description: Wrap every run or tool call for logging, guardrails or audits, and add instructions, messages or tools to an agent's runs with context providers.
---

# Middleware and context

Middleware wraps every run or tool call of every agent, so logging, guardrails and limits live in one place. A context
provider adds instructions, messages or tools to the runs of the agents that use it, such as the customer's profile or
a memory.

## Wrap every run

An `IRunMiddleware` sees each run before the model does. Call `next` to go on, or set `run.Response` and skip `next` to
answer in place of the model, as this one does for questions about passwords:

<!-- snippet: run-middleware -->
<a id='snippet-run-middleware'></a>
```cs
internal sealed class BlockedTopics : IRunMiddleware
{
    public Task InvokeAsync(AgentRun run, Func<Task> next, CancellationToken cancellationToken)
    {
        if (IsBlocked(run.Messages[^1]))
        {
            run.Response = new ChatResponse(new ChatMessage(ChatRole.Assistant, "I can't help with passwords."));
            return Task.CompletedTask;
        }

        return next();
    }

    public ValueTask<ChatMessage?> OnSteeringAsync(
        AgentRun run,
        ChatMessage input,
        CancellationToken cancellationToken) =>
        ValueTask.FromResult(IsBlocked(input) ? null : input);

    private static bool IsBlocked(ChatMessage message) =>
        message.Text.Contains("password", StringComparison.OrdinalIgnoreCase);
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/BlockedTopics.cs#L5-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-run-middleware' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`run` is an `AgentRun`, which context providers and approval rules get too:

| Member | Holds |
|---|---|
| `Agent` | The agent that runs. Middleware runs for every agent, so check it to act on some only. |
| `Messages` | The conversation and the input. A change holds for this run only, and isn't stored. |
| `Options` | The run's `ChatOptions`, with every settings layer applied. |
| `Provider`, `Mode`, `RunOptions` | The provider that serves the run, its mode and its run options. |
| `TryGetSettingsId<TId>`, `TryGetConversationId<TId>` | The ids your app gave the host, typed as you gave them. |
| `Services` | The run's services. |
| `Response` | The answer, once `next` returns. |

- Return without calling `next` or setting `run.Response`, and the run throws.
- Streaming runs go through the same `InvokeAsync`. An answer set in place of the model reaches the caller in one
  piece.
- `OnSteeringAsync` checks input sent while the run works ([below](#steering-input)).

## Wrap every tool call

An `IToolMiddleware` sees each tool call that runs. This one logs which agent calls which tool for which customer:

<!-- snippet: tool-middleware -->
<a id='snippet-tool-middleware'></a>
```cs
internal sealed class AuditToolCalls(ILogger<AuditToolCalls> logger) : IToolMiddleware
{
    public async ValueTask<object?> InvokeAsync(
        FunctionInvocationContext call,
        Func<ValueTask<object?>> next,
        CancellationToken cancellationToken)
    {
        var run = call.Run;
        int? customer = run.TryGetSettingsId<int>(out var id) ? id : null;

        logger.LogInformation(
            "{Agent} calls {Tool} for customer {Customer}",
            run.Agent.Name,
            call.Function.Name,
            customer);

        if (call.Function.Name == WorkspaceToolset.ToolNames.RunCommand)
            logger.LogWarning("{Agent} runs {Command}", run.Agent.Name, call.Arguments["command"]);

        return await next();
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/AuditToolCalls.cs#L7-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-tool-middleware' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- `call` is Microsoft.Extensions.AI's `FunctionInvocationContext`, and `call.Run` is the `AgentRun` from above.
- What it returns is what the model gets. Return without calling `next` to answer in place of the tool.
- A call a rule or your app rejected never reaches it.
- To let the model read why a call failed, catch the exception and throw a `ToolException`
  ([When a tool fails](./toolsets.md#when-a-tool-fails)).

## Register middleware

<!-- snippet: registration -->
<a id='snippet-registration'></a>
```cs
services.AddTypeshift()
    .WithStore<EfTypeshiftStore>()
    .WithRunMiddleware<BlockedTopics>()
    .WithToolMiddleware<AuditToolCalls>();

services.AddKeyedChatClient("openai", fast);
services.AddKeyedChatClient("anthropic", reasoning);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Registration.cs#L19-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-registration' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Both kinds are scoped, so they can take the run's services, such as the current customer. The one you register first
sees the run or call first and finishes last.

## Add context to an agent {#context-providers}

A context provider adds to the runs of the agents that use it, here the current customer's profile:

<!-- snippet: context-provider -->
<a id='snippet-context-provider'></a>
```cs
internal sealed class CustomerProfileContext(ICurrentCustomer customer) : IContextProvider
{
    public ValueTask<AgentContext> GetContextAsync(AgentRun run, CancellationToken cancellationToken) =>
        ValueTask.FromResult(new AgentContext
        {
            Instructions = $"The customer is {customer.Name}, on the {customer.Plan} plan."
        });
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/CustomerProfileContext.cs#L3-L12' title='Snippet source file'>snippet source</a> | <a href='#snippet-context-provider' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The agent names it in its constructor:

<!-- snippet: use-context -->
<a id='snippet-use-context'></a>
```cs
UseContext<CustomerProfileContext>();
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/SupportAgent.cs#L40-L42' title='Snippet source file'>snippet source</a> | <a href='#snippet-use-context' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

It needs no registration. Typeshift resolves it from the run's services, or creates it from them, so its constructor
can take scoped services.

| `AgentContext` part | Goes |
|---|---|
| `Instructions` | After the agent's instructions. |
| `Messages` | After the stored conversation, ahead of the input. |
| `Tools` | After the agent's tools, for this run only. |

- Nothing it adds is stored, so it's asked again on every run.
- A provider Typeshift creates lives for one pass of a run. To keep a cache or a connection across passes, register it
  as scoped yourself.

### Context tools

The tools a provider returns are offered like the agent's own.

- A context tool needs a name no other tool of the run has, or the run throws. Reserved names such as `ask_user` are
  listed under [TSH035](./diagnostics.md#tsh035).
- Wrap one in `ApprovalRequiredAIFunction`, and its calls wait for [approval](./tool-approval.md#requiring-approval).
- Plan mode hides context tools, since they carry no `ReadOnly()` mark. To offer one there, declare it in a toolset
  and mark it `ReadOnly()`.

## Guard steered input and answers

`InvokeAsync` checks the messages a run starts with. Input steered in while it works, and the model's answer, need
checks of their own.

### Steering input

Input [steered](./conversations.md) into a running run joins it inside the tool loop, after `InvokeAsync` saw the
messages. `OnSteeringAsync` sees it first: return it to let it pass, return another message to take its place, or
return `null` to drop it. `BlockedTopics` above drops the same password questions there.

Input that arrives after the answer starts another pass of the run, so middleware can see one run more than once.

::: warning A guardrail has to check steered input too
Without `OnSteeringAsync`, steered input passes unchecked. A guardrail that only reads `run.Messages` misses
everything a user sends while an answer streams.
:::

### Guarding the answer

Run middleware can't change what the model said. By the time `next` returns, the answer is stored and streamed, and
setting `run.Response` then throws. To check or rewrite a model's answer, wrap the provider's client in a
`DelegatingChatClient`:

<!-- snippet: output-guardrail -->
<a id='snippet-output-guardrail'></a>
```cs
internal sealed partial class RedactedCardNumbers(IChatClient inner) : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var response = await base.GetResponseAsync(messages, options, cancellationToken);

        foreach (var text in response.Messages.SelectMany(message => message.Contents).OfType<TextContent>())
        {
            text.Text = CardNumber().Replace(text.Text, "[card number]");
        }

        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // A number can arrive split over two updates, so the answer is checked whole and handed on after that
        var response = await GetResponseAsync(messages, options, cancellationToken);

        foreach (var update in response.ToChatResponseUpdates())
        {
            yield return update;
        }
    }

    [GeneratedRegex(@"\b\d(?:[ -]?\d){12,18}\b")]
    private static partial Regex CardNumber();
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/RedactedCardNumbers.cs#L7-L42' title='Snippet source file'>snippet source</a> | <a href='#snippet-output-guardrail' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: output-guardrail-registration -->
<a id='snippet-output-guardrail-registration'></a>
```cs
services.AddKeyedChatClient("openai", openAi)
    .Use(inner => new RedactedCardNumbers(inner));
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/OutputGuardrail.cs#L17-L20' title='Snippet source file'>snippet source</a> | <a href='#snippet-output-guardrail-registration' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Everything downstream gets the text your wrapper returns: the caller, the stream, the stored conversation and the next
model call. It sees every model call of a run, including the ones between tool calls
([Wrapping a client](./models.md#wrapping-a-client)).

## Related

- [Agents](./defining-agents.md)
- [Approval and modes](./tool-approval.md)
- [Dependency injection](./dependency-injection.md)
- [Observability](./observability.md)
