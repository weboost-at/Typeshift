---
title: Chat endpoints
description: "Serve a chat UI from ASP.NET Core: post a message, stream the answer as server-sent events, reload the chat, answer decisions and serve an AG-UI client."
---

# Chat endpoints

A chat UI needs a few endpoints: post a message, get the answer whole or streamed, reload the chat and answer the
decisions a run waits for. This page builds them with minimal APIs. Each chat is a conversation, and the chat's id in
the route is its conversation id.

## Post a message

<!-- snippet: chat-endpoint -->
<a id='snippet-chat-endpoint'></a>
```cs
var chat = app.MapGroup("/chats/{chatId:int}")
    .AddEndpointFilter<ChatOwnerFilter>()
    .AddEndpointFilter<ChatBusyFilter>();

chat.MapPost("/messages", async (
    int chatId,
    ChatInput input,
    AgentHost<SupportAgent> support,
    ICurrentCustomer customer,
    CancellationToken ct) =>
{
    var response = await support
        .WithSettingsId(customer.Id)
        .WithConversationId(chatId)
        .RunAsync(input.Text, ct);

    return ChatReply.From(response);
});
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Web/ChatEndpoints.cs#L19-L38' title='Snippet source file'>snippet source</a> | <a href='#snippet-chat-endpoint' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Answer with records of your own, so your UI's contract doesn't change with Microsoft.Extensions.AI's types:

<!-- snippet: chat-contracts -->
<a id='snippet-chat-contracts'></a>
```cs
internal sealed record ChatInput(string Text);

// A decision writes its own JSON: its kind, its id, and what the UI shows to ask
internal sealed record ChatReply(string Text, IReadOnlyList<Decision> Decisions)
{
    public static ChatReply From(ChatResponse answer) => new(answer.Text, answer.Decisions);
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Web/ChatContracts.cs#L5-L13' title='Snippet source file'>snippet source</a> | <a href='#snippet-chat-contracts' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- The host and `ICurrentCustomer` come from the request's scope ([Dependency injection](./dependency-injection.md)).
- The settings id is the signed-in customer's, never a value from the request, because settings can change the model,
  the instructions and the mode.
- The request's `CancellationToken` cancels the run when the user leaves. Leave it out for a run that has to finish.
- If the provider fails, the message is stored already, so the UI's retry calls `RetryAsync` instead of posting again
  ([Retrying a failed run](./conversations.md#retrying-a-failed-run)).
- A decision writes its own JSON: its `kind` (`approval`, `plan` or `question`), the `id` the UI sends back, and what
  to show, such as the `tool` and its `arguments`.

### Check the chat's owner

Typeshift resumes whichever conversation it's given, so a filter on the group checks that the chat belongs to the
caller. Map every endpoint that takes a chat id on this group:

<!-- snippet: chat-owner-filter -->
<a id='snippet-chat-owner-filter'></a>
```cs
internal sealed class ChatOwnerFilter(IChats chats, ICurrentCustomer customer) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var chatId = int.Parse((string)http.Request.RouteValues["chatId"]!);

        return await chats.BelongsToAsync(chatId, customer.Id, http.RequestAborted)
            ? await next(context)
            : TypedResults.NotFound();
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Web/ChatOwnerFilter.cs#L6-L19' title='Snippet source file'>snippet source</a> | <a href='#snippet-chat-owner-filter' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Another customer's chat answers 404, like a chat that doesn't exist.

## Stream the answer

The streaming endpoint runs the agent the same way and returns server-sent events:

<!-- snippet: chat-stream-endpoint -->
<a id='snippet-chat-stream-endpoint'></a>
```cs
chat.MapPost("/messages/stream", async (
    int chatId,
    ChatInput input,
    AgentHost<SupportAgent> support,
    ICurrentCustomer customer,
    ILogger<SupportAgent> log,
    CancellationToken ct) =>
{
    var updates = support
        .WithSettingsId(customer.Id)
        .WithConversationId(chatId)
        .RunStreamingAsync(input.Text, ct);

    return TypedResults.ServerSentEvents(Events(await StartedAsync(updates, ct), log, ct));
});
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Web/ChatEndpoints.cs#L40-L56' title='Snippet source file'>snippet source</a> | <a href='#snippet-chat-stream-endpoint' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: chat-stream-events -->
<a id='snippet-chat-stream-events'></a>
```cs
private static async IAsyncEnumerable<SseItem<object>> Events(
    IAsyncEnumerable<ChatResponseUpdate> updates,
    ILogger log,
    [EnumeratorCancellation] CancellationToken ct)
{
    await using var reader = updates.GetAsyncEnumerator(ct);
    var failed = false;

    while (true)
    {
        try
        {
            if (!await reader.MoveNextAsync()) break;
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // The response is under way, so the page learns of the failure from an event, and the exception,
            // whose message can name your database or your provider, goes to the log
            log.LogError(exception, "An answer to a chat failed after it began.");
            failed = true;
            break;
        }

        var update = reader.Current;

        if (update.Text is { Length: > 0 } text) yield return new SseItem<object>(text, "text");

        // Decisions come with the run's last update, so each one the UI shows can be answered
        foreach (var decision in update.Decisions)
        {
            yield return new SseItem<object>(decision, "decision");
        }
    }

    // The last event: a stream that ends without one was cut off, by the network for example
    yield return new SseItem<object>("", failed ? "error" : "done");
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Web/ChatEndpoints.cs#L131-L169' title='Snippet source file'>snippet source</a> | <a href='#snippet-chat-stream-events' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

| Event | Data |
|---|---|
| `text` | The text an update adds, as a JSON string. |
| `decision` | A decision the run waits for, sent once the run has ended. |
| `done` | Empty. The run ended, answered or waiting for decisions. |
| `error` | Empty. The run failed after the response began; the exception goes to your log, not the page. |

- A stream that ends without `done` or `error` was cut off, so the page loads the chat again.
- Browsers read the stream with `fetch`, because `EventSource` only sends GET.
- `StartedAsync` reads the first update before the response begins ([below](#a-chat-that-is-answering)).
- When the user leaves, the run stops at its next update. A run that must finish runs as a background job, and the page
  follows it through [live updates](./conversations.md#live-updates).

## Load the chat

A page that opens or reloads a chat shows what it holds so far:

<!-- snippet: chat-history-endpoint -->
<a id='snippet-chat-history-endpoint'></a>
```cs
chat.MapGet("/messages", async (int chatId, AgentHost<SupportAgent> support, CancellationToken ct) =>
    ChatLine.From(await support.WithConversationId(chatId).LoadConversationAsync(ct)));
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Web/ChatEndpoints.cs#L58-L61' title='Snippet source file'>snippet source</a> | <a href='#snippet-chat-history-endpoint' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: chat-line -->
<a id='snippet-chat-line'></a>
```cs
// A line of the chat as its user reads it: the user's messages and the agents' answers, each once
internal sealed record ChatLine(string Role, string Text)
{
    public static IEnumerable<ChatLine> From(IReadOnlyList<ConversationEntry> entries) =>
        entries
            .Where(entry => !entry.IsSummary)
            .SelectMany(entry => entry.Messages)
            .Where(message => message.Role == ChatRole.User || message.Role == ChatRole.Assistant)
            .Where(message => !message.IsBackgroundAnswer)
            .Where(message => message.Text.Length > 0)
            .Select(message => new ChatLine(message.Role.Value, message.Text));
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Web/ChatContracts.cs#L15-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-chat-line' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`ChatLine.From` keeps what a user reads: their messages and the agents' answers, without summaries, tool calls and
background answers.

### Load the decisions

After a reload the page has lost what the last answer asked. `GetDecisionsAsync` reads it again, without a run:

<!-- snippet: chat-decisions-endpoint -->
<a id='snippet-chat-decisions-endpoint'></a>
```cs
chat.MapGet("/decisions", async (int chatId, AgentHost<SupportAgent> support, CancellationToken ct) =>
    (await support.WithConversationId(chatId).GetDecisionsAsync(ct)).Open);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Web/ChatEndpoints.cs#L63-L66' title='Snippet source file'>snippet source</a> | <a href='#snippet-chat-decisions-endpoint' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Answer a decision

The UI posts the user's answer to one decision, by its id:

<!-- snippet: chat-answer-endpoint -->
<a id='snippet-chat-answer-endpoint'></a>
```cs
chat.MapPost("/decisions", async Task<IResult> (
    int chatId,
    DecisionAnswer answer,
    AgentHost<SupportAgent> support,
    ICurrentCustomer customer,
    CancellationToken ct) =>
{
    try
    {
        var resumed = await support
            .WithSettingsId(customer.Id)
            .WithConversationId(chatId)
            .AnswerAsync([answer], ct);

        // Its Decisions list what still waits
        return TypedResults.Ok(ChatReply.From(resumed));
    }
    catch (DecisionClosedException)
    {
        // Answered already, in another tab or by a retry, or passed by a newer message: the UI drops it
        return TypedResults.Conflict();
    }
});
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Web/ChatEndpoints.cs#L68-L92' title='Snippet source file'>snippet source</a> | <a href='#snippet-chat-answer-endpoint' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

| Body | Does |
|---|---|
| `{"decisionId":"...","approved":true}` | Approves. |
| `{"decisionId":"...","approved":false,"reason":"..."}` | Rejects, and tells the model why. |
| `{"decisionId":"...","approved":true,"forConversation":true}` | Approves every later call of the tool too. |
| `{"decisionId":"...","approved":true,"mode":"Auto"}` | Approves a plan and goes on in auto mode. |
| `{"decisionId":"...","answers":[{"selected":["It leaks"]},{"text":"Since Monday."}]}` | Answers questions, one entry each, in order. |

- The UI sends nothing of the call. Typeshift runs the call it stored, with the arguments the user saw
  ([Approving or rejecting](./tool-approval.md#approving-or-rejecting)).
- While other decisions of the chat are open, no model is called and the reply lists them.
- A decision that closed already, answered in another tab for example, answers 409. Clear the UI's prompts when the
  user sends a new message instead, because that expires them.

## Handle a busy chat {#a-chat-that-is-answering}

A conversation has one run at a time, so a second message while an answer streams, or a double click on send, throws
`ConversationBusyException`. This filter answers it with 409 instead of 500:

<!-- snippet: chat-busy-filter -->
<a id='snippet-chat-busy-filter'></a>
```cs
internal sealed class ChatBusyFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (ConversationBusyException)
        {
            // An answer to this chat is under way: a double click on send, a second tab or a retry
            return TypedResults.Conflict();
        }
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Web/ChatBusyFilter.cs#L5-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-chat-busy-filter' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- Add it after the owner filter, so another customer's chat still answers 404.
- The UI keeps the message and offers to send it again, or steers it into the running answer with `TrySteer`.
- On several instances of your app, your store refuses the second run
  ([Running on several instances](./conversations.md#running-on-several-instances)).

A streaming endpoint has begun its response by the time the run starts, so it reads the first update before it
returns. The filter then sees the refusal:

<!-- snippet: chat-stream-start -->
<a id='snippet-chat-stream-start'></a>
```cs
private static async Task<IAsyncEnumerable<ChatResponseUpdate>> StartedAsync(
    IAsyncEnumerable<ChatResponseUpdate> updates,
    CancellationToken ct)
{
    var reader = updates.GetAsyncEnumerator(ct);

    try
    {
        // The run starts with its first update: one that cannot start fails here, before the response begins
        return Rest(reader, await reader.MoveNextAsync());
    }
    catch
    {
        await reader.DisposeAsync();
        throw;
    }
}

private static async IAsyncEnumerable<ChatResponseUpdate> Rest(
    IAsyncEnumerator<ChatResponseUpdate> reader,
    bool any)
{
    await using (reader)
    {
        for (; any; any = await reader.MoveNextAsync())
        {
            yield return reader.Current;
        }
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Web/ChatEndpoints.cs#L98-L129' title='Snippet source file'>snippet source</a> | <a href='#snippet-chat-stream-start' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Serialize a whole response

The endpoints above return your own records. Code that writes Microsoft.Extensions.AI's types as they are, such as a
`ChatResponse` or AG-UI's events, meets the `DecisionRequestContent` that carries a decision, which
Microsoft.Extensions.AI's JSON doesn't know. Call `AddTypeshiftContentTypes()` once on your JSON options, before their
first use, for example
`builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.AddTypeshiftContentTypes())`.

- `AIJsonUtilities.DefaultOptions` is read-only, so call it on a copy, as the AG-UI options below do.
- It works under [Native AOT](./native-aot.md) too.
- The content is written as `decisionRequest`, with the decision in `decision`, the model's call in `callId` and the
  decision's id in `requestId`. Answer by the decision's id.

## Serve an AG-UI client

[AG-UI](https://github.com/ag-ui-protocol/ag-ui) is an open protocol between agents and the UIs that show them. With
the AG-UI .NET SDK's [`AGUI.Server`](https://www.nuget.org/packages/AGUI.Server) package, one more endpoint on the
chat group serves an AG-UI client:

<!-- snippet: ag-ui-endpoint -->
<a id='snippet-ag-ui-endpoint'></a>
```cs
chat.MapPost("/ag-ui", async Task<IResult> (
    int chatId,
    HttpRequest request,
    AgentHost<SupportAgent> support,
    ICurrentCustomer customer,
    CancellationToken ct) =>
{
    var input = (await request.ReadFromJsonAsync<RunAgentInput>(AgUiJson, ct))!;
    var context = input.ToChatRequestContext(AgUiJson, AgUiStream);
    var host = support.WithSettingsId(customer.Id).WithConversationId(chatId);

    // The conversation holds the chat, so a run takes the user's last message or the answers to interrupts
    var updates = input.Resume is { Count: > 0 } resume
        ? host.AnswerStreamingAsync([.. resume.Select(Answer)], ct)
        : host.RunStreamingAsync(context.Messages[^1], ct);

    try
    {
        var events = (await StartedAsync(updates, ct))
            .AsAGUIEventStreamAsync(context, ct)
            .Select(@event => JsonSerializer.Serialize(@event, AgUiJson));

        return TypedResults.ServerSentEvents(events);
    }
    catch (DecisionClosedException)
    {
        // Answered already, in another tab or by a retry: the UI drops the interrupt
        return TypedResults.Conflict();
    }
});
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Web/ChatEndpoints.AgUi.cs#L84-L115' title='Snippet source file'>snippet source</a> | <a href='#snippet-ag-ui-endpoint' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

An AG-UI client sends the whole conversation with every run. Typeshift keeps it under the chat's id, so the endpoint
runs only the last message, or carries out the answers to interrupts.

The JSON options and the mapping of decisions to AG-UI interrupts:

<!-- snippet: ag-ui-options -->
<a id='snippet-ag-ui-options'></a>
```cs
// AG-UI's types first, then Microsoft.Extensions.AI's and the content that carries a decision
internal static readonly JsonSerializerOptions AgUiJson = CreateAgUiJson();

private static readonly AGUIStreamOptions AgUiStream = new AGUIStreamOptions().MapInterrupt(Interrupt);

private static JsonSerializerOptions CreateAgUiJson()
{
    var json = new JsonSerializerOptions(AIJsonUtilities.DefaultOptions) { WriteIndented = false };
    json.TypeInfoResolverChain.Insert(0, AGUIJsonUtilities.DefaultTypeInfoResolver);
    json.AddTypeshiftContentTypes();
    json.MakeReadOnly();
    return json;
}

private static readonly JsonElement ApprovalSchema = JsonElement.Parse(
    """{"type":"object","properties":{"approved":{"type":"boolean"}},"required":["approved"]}""");

private static readonly JsonElement AnswersSchema = JsonElement.Parse(
    """
    {"type":"object","properties":{"answers":{"type":"array","items":{"type":"object","properties":
    {"selected":{"type":"array","items":{"type":"string"}},"text":{"type":"string"}}}}},"required":["answers"]}
    """);

// An approval or a plan ends the run as AG-UI's own tool approval, bound to the model's call, and questions as
// an input request. The id is the decision's, and the decision's JSON is the metadata. A decision without a
// call, content the app made, is a plain interrupt
private static AGUIInterrupt? Interrupt(AIContent content)
{
    if (content is not DecisionRequestContent { Decision: var decision, CallId: var callId })
        return null;

    if (callId is null)
        return new AGUIInterrupt
        {
            Id = decision.Id,
            Reason = "decision",
            Metadata = JsonSerializer.SerializeToElement(decision, AgUiJson)
        };

    var (reason, message, schema) = decision switch
    {
        ApprovalDecision approval => (
            "tool_call",
            $"Approval required for tool call: {approval.Tool}",
            ApprovalSchema),
        PlanDecision => ("tool_call", "Approval required for the plan", ApprovalSchema),
        QuestionDecision questions => (
            "input_required",
            string.Join('\n', questions.Questions.Select(question => question.Text)),
            AnswersSchema),
        _ => ("input_required", decision.Id, AnswersSchema)
    };

    return new AGUIInterrupt
    {
        Id = decision.Id,
        Reason = reason,
        ToolCallId = callId,
        Message = message,
        ResponseSchema = schema,
        Metadata = JsonSerializer.SerializeToElement(decision, AgUiJson)
    };
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Web/ChatEndpoints.AgUi.cs#L16-L80' title='Snippet source file'>snippet source</a> | <a href='#snippet-ag-ui-options' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- Each decision becomes an interrupt with the decision's id, so the run ends with `RUN_FINISHED` and the outcome
  `interrupt`. An approval or a plan becomes AG-UI's tool approval, questions become `input_required`.
- The interrupt's metadata is the decision's JSON, so a UI that knows Typeshift can show the same prompt.
- Without `AddTypeshiftContentTypes()` and Microsoft.Extensions.AI's resolvers in the options, runs end in
  `RUN_ERROR`.

The client answers interrupts in the `resume` of its next run:

<!-- snippet: ag-ui-answer -->
<a id='snippet-ag-ui-answer'></a>
```cs
// A resolved interrupt's payload is the answer endpoint's body without the decision's id: {"approved":true}
private static DecisionAnswer Answer(AGUIResume resume)
{
    if (resume is not { Status: ResumeStatus.Resolved, Payload: { } payload })
        return DecisionAnswer.Reject(resume.InterruptId);

    var body = JsonObject.Create(payload)!;
    body["decisionId"] = resume.InterruptId;
    return body.Deserialize<DecisionAnswer>(AgUiJson)!;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Web/ChatEndpoints.AgUi.cs#L118-L129' title='Snippet source file'>snippet source</a> | <a href='#snippet-ag-ui-answer' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A resolved interrupt's payload is the body [Answer a decision](#answer-a-decision) takes, and a cancelled one rejects.
The agent runs with its own tools and settings, so AG-UI's frontend tools and shared state aren't supported.

## Related

- [Running agents](./running-agents.md)
- [Conversations](./conversations.md)
- [Approval and modes](./tool-approval.md)
- [Dependency injection](./dependency-injection.md)
