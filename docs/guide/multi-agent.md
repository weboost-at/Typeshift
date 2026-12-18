---
title: Sub-agents and handoffs
description: Let an agent call another agent as a tool, or hand the conversation over to it.
---

# Sub-agents and handoffs

When one agent would need too many tools or too long instructions, split the job. An agent can call another as a
sub-agent, or hand the conversation over to it.

## Choose a sub-agent or a handoff

| | Declared with | Use it when |
|---|---|---|
| Sub-agent | `UseAgent<T>()` | The caller needs an answer to go on, such as research or a lookup. The sub-agent works in a fresh context, and only its answer reaches the caller. |
| Handoff | `UseHandoff<T>()` | Another agent should take over the conversation, such as billing after triage. It answers the user, with the whole conversation. |

## Call another agent as a tool {#sub-agents}

`UseAgent<T>()` offers another agent as a tool, named after the agent and taking one `input`:

<!-- snippet: agent-as-tool -->
<a id='snippet-agent-as-tool'></a>
```cs
internal partial class ReportAgent : Agent
{
    public ReportAgent()
    {
        WithInstructions("Write a market report. Ask research_agent for the companies of each city you cover.");

        WithChatOptions()
            .WithProvider("anthropic")
            .WithModel("claude-sonnet-5-5");

        UseAgent<ResearchAgent>();
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/ReportAgent.cs#L5-L19' title='Snippet source file'>snippet source</a> | <a href='#snippet-agent-as-tool' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Run the caller like any other agent:

<!-- snippet: agent-as-tool-run -->
<a id='snippet-agent-as-tool-run'></a>
```cs
var reports = scope.ServiceProvider.GetRequiredService<AgentHost<ReportAgent>>()
    .WithSettingsId(settingsId);

var report = await reports.RunAsync("Compare the robotics scenes of Vienna and Graz.");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/MultiAgent.cs#L15-L20' title='Snippet source file'>snippet source</a> | <a href='#snippet-agent-as-tool-run' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- The sub-agent runs in a fresh context and returns its answer's text. Its tool calls stay out of the caller's history,
  which keeps a long run's context small, but its tokens count in the caller's `Usage`.
- It needs a description and a lower_snake_case name, since the model reads both to decide when to call it
  ([TSH023](./diagnostics.md#tsh023)). Agents can't call each other in a circle ([TSH026](./diagnostics.md#tsh026)).
- A sub-agent that fails fails its call, like [a tool that fails](./toolsets.md#when-a-tool-fails), and the caller goes
  on.
- With `WithConcurrentToolCalls(true)`, the sub-agents of one model response work at the same time, in the caller's
  scope ([Tool calls at the same time](./dependency-injection.md#tool-calls-at-the-same-time)).

::: warning A sub-agent can't ask your app
A sub-agent can't stop for approval. Its calls that need approval are rejected unless a rule or a standing approval
covers them ([TSH024](./diagnostics.md#tsh024)), and it isn't offered `ask_user` ([TSH034](./diagnostics.md#tsh034)).
Add an [approval rule](./tool-approval.md#approval-rules), or hand off instead.
:::

### Typed answers

`WithResult<T>()` asks the sub-agent for JSON of `T` instead of text, as
[structured output](./running-agents.md#structured-output) does, and the caller's model reads that JSON:

<!-- snippet: agent-as-tool-result -->
<a id='snippet-agent-as-tool-result'></a>
```cs
internal partial class MarketAgent : Agent
{
    public MarketAgent()
    {
        WithInstructions(
            "Compare the markets of the cities you are given. Ask research_agent for each city's companies.");

        WithChatOptions()
            .WithProvider("anthropic")
            .WithModel("claude-sonnet-5-5");

        UseAgent<ResearchAgent>()
            .WithResult<CityCompanies>();
    }
}

internal sealed record CityCompanies(string City, IReadOnlyList<string> Companies);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/MarketAgent.cs#L5-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-agent-as-tool-result' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

If the sub-agent answers without that JSON, the call fails and the caller's model reads why. Under Native AOT, `T`
needs [JSON metadata](./native-aot.md#tool-parameter-and-result-types).

### In the background

`InBackground()` starts the sub-agent and returns at once, so the caller keeps working:

<!-- snippet: background-sub-agent -->
<a id='snippet-background-sub-agent'></a>
```cs
UseAgent<ExploreAgent>()
    .InBackground();
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/CodingAgent.cs#L19-L22' title='Snippet source file'>snippet source</a> | <a href='#snippet-background-sub-agent' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The answer reaches the calling run as a message before its next model call. `message.IsBackgroundAnswer` tells it
apart from what the user wrote, so a chat view can show it as the sub-agent's.

- A run doesn't end while its sub-agents work. Once the model stops calling tools, it waits for the next answer.
- A run that fails, is cancelled or hands off stops its sub-agents first. A tool that ignores its `CancellationToken`
  holds that up.
- A sub-agent that never answered, because the process crashed for example, is reported to the model as lost on the
  conversation's next run, so it can call it again.

The [Coder demo](https://github.com/weboost-at/Typeshift/tree/main/demos/Typeshift.Demos.Coder) has a complete
explorer that works in the background.

## Hand the conversation over {#handoff}

`UseHandoff<T>()` gives the model a `handoff_to_{name}` tool. When the model calls it, the other agent takes over in
the same run, with the whole conversation and its own instructions, tools and stored settings:

<!-- snippet: handoff -->
<a id='snippet-handoff'></a>
```cs
internal partial class TriageAgent : Agent
{
    public TriageAgent()
    {
        WithInstructions("Find out what the customer needs, then hand off to support or billing.");

        WithChatOptions()
            .WithProvider("openai")
            .WithModel("gpt-5-mini");

        UseToolset<TicketToolset>()
            .Exclude(t => t.CloseTicket);

        WithRunOptions()
            .WithMaxToolIterations(10)
            .WithConcurrentToolCalls(true)
            .Configurable(r => r.Mode)
            .Configurable(r => r.MaxToolIterations);

        UseHandoff<SupportAgent>();
        UseHandoff<BillingAgent>();
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/TriageAgent.cs#L5-L33' title='Snippet source file'>snippet source</a> | <a href='#snippet-handoff' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The conversation remembers which agent answered last, and later runs go to that agent, whichever host you start them
on:

<!-- snippet: handoff-run -->
<a id='snippet-handoff-run'></a>
```cs
var triage = scope.ServiceProvider.GetRequiredService<AgentHost<TriageAgent>>()
    .WithSettingsId(settingsId)
    .WithConversationId(21);

var first = await triage.RunAsync("I was charged twice.");
var second = await triage.RunAsync("It was invoice 2024-17.");

Console.WriteLine($"{second.Messages[^1].AuthorName}: {second.Text}");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/MultiAgent.cs#L24-L33' title='Snippet source file'>snippet source</a> | <a href='#snippet-handoff-run' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- A handoff needs a conversation id. Without one, the handoff tools aren't offered.
- The other tool calls of the same model response don't run, and the agent that takes over reads what was left undone.
- Plan mode offers no handoffs, and a run hands off at most ten times, so two agents can't pass the user back and forth
  forever.
- The agent handed to needs a description and a lower_snake_case name too. Unlike sub-agents, handoffs may form
  circles.

## Which provider and settings apply

- **Provider.** Each agent runs on the provider it names, and one that names none takes the run's default. A provider
  your code picks at the call site serves every agent of the run, each with its own model
  ([Choosing at the call site](./models.md#choosing-at-the-call-site)).
- **Settings.** Sub-agents and agents handed to load their own settings stored under the caller's settings id.
  Settings passed to one run apply only to the agent you started it on, except `Mode`, which switches the conversation
  ([Settings](./settings-and-stores.md#settings-layering)).
- **Mode and approvals.** A sub-agent runs in the caller's mode, with its standing approvals and rules.

A run checks the providers of all its sub-agents and handoff targets when it starts, so a missing client fails it
before anything is stored.

## Related

- [Agents](./defining-agents.md)
- [Approval and modes](./tool-approval.md)
- [Conversations](./conversations.md)
- [Settings](./settings-and-stores.md)
