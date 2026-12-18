---
title: Conversations
description: Store a run's conversation under an id, resume or retry it, watch and steer a live run, and compact a long history.
---

# Conversations

Give the host a conversation id, and Typeshift stores every step of its runs under it. The next run picks up where
the last one ended, even after a crash.

## Store and load a conversation

### Conversation ids

`WithConversationId` returns a copy of the host whose runs all go into one conversation:

<!-- snippet: conversation -->
<a id='snippet-conversation'></a>
```cs
var conversationId = 7;
var chat = support.WithConversationId(conversationId);

await chat.RunAsync("Where is my refund?");
await chat.RunAsync("When will it arrive?");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Conversations.cs#L16-L22' title='Snippet source file'>snippet source</a> | <a href='#snippet-conversation' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The second run continues conversation 7, so the model sees the whole chat.

- Pick the id when a chat starts, usually the key of your own record of the chat, or a new `Guid.CreateVersion7()`.
  Its type picks the store ([Use any type as an id](./settings-and-stores.md#ids-of-your-own-types)).
- A conversation doesn't remember a settings id. A run that should use stored settings needs both:
  `support.WithSettingsId(42).WithConversationId(7)`.
- Without a conversation id, a run stores nothing and offers no handoffs. If its agent has tools that need your
  app's approval, it throws ([Requiring approval](./tool-approval.md#requiring-approval)).

::: danger Check the caller before you use a conversation id
Typeshift resumes whatever conversation it's given. Check the caller against your own record of the chat, as you
would for any id from a request.
:::

### Keeping every conversation

To store runs without a conversation id too, turn on `PersistAllConversations`. Each such run then starts a
conversation under a new `Guid`:

<!-- snippet: persist-all-conversations -->
<a id='snippet-persist-all-conversations'></a>
```cs
services.AddTypeshift()
    .WithOptions(options => options.PersistAllConversations = true);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/KeepEveryConversation.cs#L16-L19' title='Snippet source file'>snippet source</a> | <a href='#snippet-persist-all-conversations' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Here `assistant` is a host without a conversation id. `GetConversationId<Guid>()` reads the new id from the response:

<!-- snippet: persist-all-conversations-run -->
<a id='snippet-persist-all-conversations-run'></a>
```cs
var first = await assistant.RunAsync("Where is my refund?");
var chat = assistant.WithConversationId(first.GetConversationId<Guid>());

var next = await chat.RunAsync("When will it arrive?");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/KeepEveryConversation.cs#L27-L32' title='Snippet source file'>snippet source</a> | <a href='#snippet-persist-all-conversations-run' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

For a store of another id type, hand out new ids with `options.NewConversationIds(() => ...)`. Runs call it at the
same time, so make it thread-safe and return a fresh id every time.

### What is stored

A conversation is a list of entries, appended as they happen: the run's input, each model response with its model and
token usage, the tool results, and an entry that ends the run. Load them for a chat page that reloads, or a job that
looks for interrupted runs:

<!-- snippet: load-conversation -->
<a id='snippet-load-conversation'></a>
```cs
var entries = await support.WithConversationId(conversationId).LoadConversationAsync(ct);

Console.WriteLine($"{entries.Count} entries, {entries.Sum(entry => entry.Usage?.TotalTokenCount)} tokens");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Conversations.cs#L24-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-load-conversation' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- Failed and cancelled runs are stored too. A failed run's last entry holds an `ErrorContent` with the exception's
  message, which can name things your users shouldn't see, so show them a text of your own.
- What a run asks your app isn't among the entries. It's kept beside them as the conversation's decisions, with its
  mode and the tools approved for it ([Approval and modes](./tool-approval.md)).
- A chat page shows the user's and the agents' text, without entries that have `IsSummary` set and without messages
  where `IsBackgroundAnswer` is true ([Chat endpoints](./chat-endpoint.md)).

## Resume or retry a run

Each step is stored as it happens, so a crash loses at most the calls in flight.

### Resuming

`ResumeAsync` continues an interrupted run from its last stored step:

<!-- snippet: resume -->
<a id='snippet-resume'></a>
```cs
var resumed = await support.WithSettingsId(settingsId).WithConversationId(interrupted).ResumeAsync();
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Conversations.cs#L80-L82' title='Snippet source file'>snippet source</a> | <a href='#snippet-resume' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- `ResumeStreamingAsync` streams the continuation. Both also carry out decisions your app answered
  ([Approving or rejecting](./tool-approval.md#approving-or-rejecting)).
- When there's nothing to continue, they throw a `NothingToResumeException`.
- After a restart, a conversation whose last entry has `EndsRun` false was cut off. With several instances, another
  one may still be running it ([Run on several instances](#running-on-several-instances)).

::: warning A tool can be called twice
A tool call cut off by the crash is left out on resume, and the model may make it again. Make tools with side effects
safe to repeat.
:::

### Retrying a failed run

A run that fails at the model call, on a provider error or a timeout, has already stored the user's message. Running
it again would send that message twice, so `RetryAsync` continues from the stored steps instead:

<!-- snippet: retry -->
<a id='snippet-retry'></a>
```cs
try
{
    await refunds.RunAsync(message);
}
catch (HttpRequestException)
{
    // The conversation holds the message already, and the retry sends it once more
    await refunds.RetryAsync();
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Conversations.cs#L89-L99' title='Snippet source file'>snippet source</a> | <a href='#snippet-retry' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- It also continues a run that was cancelled, or whose stream your code left early.
- A "Retry" button pressed twice gets a `NothingToResumeException` the second time.
- To retry on another model or provider, call it on a copy of the host, as in
  `refunds.WithModel("gpt-5-nano").RetryAsync()`. A [model policy](./models.md#the-model-policy) does the same before
  the error reaches your app.

## Watch and steer a run

### Live runs

`ConversationTracker<TId>` knows which conversations have a run going on in this instance of your app, and hands out
their updates. Inject the one of your conversation id type, since the container has one for every type:

<!-- snippet: live-sessions -->
<a id='snippet-live-sessions'></a>
```cs
var tracker = provider.GetRequiredService<ConversationTracker<int>>();

foreach (var run in tracker.Runs)
    Console.WriteLine($"{run.Agent} is answering conversation {run.Conversation} on {run.Model}");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Conversations.cs#L32-L37' title='Snippet source file'>snippet source</a> | <a href='#snippet-live-sessions' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

| Member | Does |
|---|---|
| `Runs` | Lists the runs going on, each with its conversation, agent, model and start time. |
| `WatchRunsAsync(ct)` | Yields the runs going on, then each run as it starts and as it ends, until you cancel. |
| `WatchAsync(conversation, ct)` | Yields a conversation's updates as they happen ([Live updates](#live-updates)). |
| `TrySteer(conversation, input)` | Hands input to the run going on ([Steering](#steering)). |

The tracker lists every customer's runs, so filter them before an endpoint returns them. Native AOT needs
`WithConversationTracker<Guid>()` for the tracker of a value-type id
([Register trackers for value-type ids](./native-aot.md#trackers-of-value-type-ids)).

### Live updates

`WatchAsync` follows a conversation's runs as they happen, for a second tab or a support dashboard. Each run ends
with an update whose `EndsRun` is true:

<!-- snippet: watch-conversation -->
<a id='snippet-watch-conversation'></a>
```cs
await foreach (var update in tracker.WatchAsync(conversationId, ct))
{
    Console.Write(update.Text);

    if (update.EndsRun) break;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Conversations.cs#L109-L116' title='Snippet source file'>snippet source</a> | <a href='#snippet-watch-conversation' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- A watcher that joins mid-run first gets what the run published since its last stored step, such as the answer
  being written. So a page loads the stored entries, then watches.
- Watchers get the model's updates, tool calls and results, decisions and the end of each run, but no input. They
  see only the runs of their own app instance.
- Text is merged and sent at most every 100 ms, and a watcher more than 256 updates behind loses the oldest. Change
  both in `TypeshiftOptions.LiveUpdates`, through `WithOptions`.

### One run at a time

A conversation has one run at a time. Starting a second while the first is going throws a
`ConversationBusyException` before anything is stored, so [steer](#steering) the running one or wait for it to end.
Across instances of your app, your store keeps the same rule
([Refuse a second run](./implementing-a-store.md#refuse-a-second-run)).

### Steering

`TrySteer` hands new input to a run while it works, for example when the user adds a request halfway through. The
model gets it before its next call. When no run takes it, start one:

<!-- snippet: steering -->
<a id='snippet-steering'></a>
```cs
var input = "Send me the invoice too.";

while (!tracker.TrySteer(conversationId, input))
{
    try
    {
        await chat.WithSettingsId(settingsId).RunAsync(input);
        break;
    }
    catch (ConversationBusyException)
    {
        // A run of the conversation began in between and takes the input now
        continue;
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Conversations.cs#L51-L67' title='Snippet source file'>snippet source</a> | <a href='#snippet-steering' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- `TrySteer` returns false when no run of the conversation is going on in this instance. If one starts in the
  meantime, the loop catches its `ConversationBusyException` and steers again.
- A run holds at most 32 inputs, or 262,144 characters, that its model hasn't read yet. More throws a
  `ConversationBusyException`.
- Run middleware sees steering input first ([Wrap every run](./middleware.md#wrap-every-run)), and decisions the run
  was waiting for expire.
- To stop a run, cancel its token. It's stored up to where it stopped.

## Compact a long history {#compaction}

A long run, such as a coding agent's hundreds of model calls, outgrows the model's context. Compaction shrinks the
history each call sees. It's off until `WithMaxInputTokens` sets a limit:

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

Before each model call, Typeshift estimates the input tokens. When the estimate reaches the maximum, it shrinks the
history to the target:

1. It clears the results of the oldest tool calls, and keeps the calls so the model knows what it did. For a tool
   marked `ReadOnly()`, the note tells the model to call it again if it needs the result.
2. If that's not enough, the summary model summarizes the oldest turns.

| Run option | Does | Default |
|---|---|---|
| `WithMaxInputTokens(tokens)` | Turns compaction on at this many input tokens. | Off |
| `WithTargetInputTokens(tokens)` | Sets how far the history shrinks. | Half the maximum |
| `WithSummaryModel(model)` | Picks the model that summarizes ([The summary model](./models.md#the-summary-model)). | The run's model |
| `WithSummaryInstructions(text)` | Replaces Typeshift's English instructions for the summary. | Typeshift's |

The stored conversation keeps everything. Compaction appends an entry with `IsSummary` set, and later runs start
from it. The instructions, the latest `write_todos` call and what [context providers](./middleware.md#context-providers)
added are never cleared or summarized.

## Run on several instances {#running-on-several-instances}

Behind a load balancer, or during a rolling deploy, two instances of your app can serve the same chat. Only what your
store keeps reaches both:

| Holds across instances, through your store | Stays in the instance that runs the conversation |
|---|---|
| One run at a time, though the run that loses may have called the model already | The `ConversationBusyException` before a second run starts |
| Each decision is answered once, and an approved call starts once | Steering, the tracker and live updates |
| The conversation's mode and the tools approved for it | Knowing whether a run is going on at all |

So route each conversation to one instance, for example with sticky sessions keyed by the conversation id. Resume a
conversation only when no other instance can be running it, for example once its last entry's `At` is older than a
limit you choose.

## When the store fails

When the store can't save a step, the run goes on to its end and then throws a `ConversationStoreException`, whose
`Response` holds the answer. With `WithOptions(o => o.StoreFailure = StoreFailure.ContinueRun)`, the run returns the
answer instead, with `ConversationIncomplete` set.

## Related

- [Running agents](./running-agents.md)
- [Stores](./implementing-a-store.md): keeping conversations in your database.
- [Approval and modes](./tool-approval.md): the decisions a run asks your app.
- [Chat endpoints](./chat-endpoint.md): a conversation per chat, behind ASP.NET Core endpoints.
