---
title: How a run works
description: The steps every run passes through, in order, and what your middleware, context providers, approval rules and tool middleware see and can change at each one.
---

# How a run works

A run is one call that starts or resumes an agent through its host, or one call of a client from the
[raw path](./running-agents.md#the-raw-path); the [glossary](./glossary.md) names each member that starts one.
Streaming or not, every run passes through the same steps in the same order, and that order tells you what your
middleware sees, when context is added, which calls ask for approval and what is stored when.

```mermaid
flowchart TD
  start(["RunAsync(input, settings)"]) --> load[Load the conversation]
  load --> resolve[Resolve the options]
  resolve --> conversation[Resume the conversation]
  conversation --> middleware[Run middleware]
  middleware --> context[Context providers]
  context --> mode[Mode]
  mode --> before
  subgraph loop [Tool loop]
    before[Store new steps, then compact] --> model[Call the model under its policy]
    model -->|tool calls| gate[Decide each call]
    gate -->|they may run| tools[Tool middleware, then the tools]
    tools --> before
  end
  gate -->|one waits for your app| asks([ChatResponse with Decisions])
  model -->|an answer| done([ChatResponse])
```

Each step wraps the steps below it, so the answer passes back up through them in reverse order: run middleware sees
the response before the conversation stores how the run ended. The response itself is stored and streamed inside
the tool loop, as each model call answers, so run middleware reads it and cannot change it
([Guarding the answer](./middleware.md#guarding-the-answer)).

## The steps

1. **Load the conversation.** With a conversation id, the host claims the conversation and loads its stored
   entries, once. Within one container, a conversation has one run at a time, and starting a second while the first
   goes on throws ([Conversations](./conversations.md)). If an earlier run
   [handed the conversation off](./multi-agent.md#handoff) to another agent, the agent that answered last answers
   this run too: the steps below are that agent's, and the agent you started the run on resolves nothing. A mode
   the run's settings name is saved here, so whichever agent answers is in it. Without a conversation id, the run
   starts fresh and stores nothing, unless
   [`PersistAllConversations`](./conversations.md#keeping-every-conversation) starts a conversation for it. On the
   [raw path](./running-agents.md#the-raw-path) your code resolved the options before the call, so this step
   follows the next one there.
2. **Resolve the options.** The host builds the run's `ChatOptions` from the agent's code, then the agent's own stored
   settings and those under the settings id, then the run's own settings. It creates the tools the agent offers, their
   settings resolved through the same layers, and adds the sub-agents and the tools of MCP servers after them. The
   layers resolve once, when the run starts ([settings layering](./settings-and-stores.md#settings-layering)). The
   host then takes the run's chat client, and those of the providers its model policy falls back to. A run that names
   no provider asks your default provider resolver here, once for the run. Settings no run
   can go with and a provider no client is registered for fail the run here, before it stores an entry
   ([When a provider fails](./models.md#when-a-provider-fails)).
3. **Resume the conversation.** The run puts the stored entries ahead of the new input, so the model sees the whole
   conversation, and stores the input. It also settles the decisions the conversation waits for: new input expires
   the ones still open, so the model reads that their calls did not run, as it does for the ones your app withdrew,
   and the answers your app gave are carried out as the run's first step
   ([When a decision closes](./tool-approval.md#when-a-decision-closes)). The run is in the conversation's mode, or
   in the agent's own while nothing named one ([Setting the mode](./tool-approval.md#setting-the-mode)).
4. **Run middleware.** Each `IRunMiddleware` wraps the rest of the run ([Middleware and context](./middleware.md)).
5. **Context providers.** Each context provider the agent uses can add instructions, messages and tools to this run.
   The conversation stores none of it, so every run calls the providers again
   ([Context providers](./middleware.md#context-providers)).
6. **Mode.** In plan mode, the run offers the model only the read-only tools and `exit_plan_mode`
   ([The three modes](./tool-approval.md#the-three-modes)). In every mode, an agent that declares `UseQuestions()`
   also offers `ask_user`, in a run with a conversation ([Asking the user](./tool-approval.md#asking-the-user)).
   The run's tools are complete now, and the run fails if two of them share a name
   ([How the agent offers the tools](./mcp.md#how-the-agent-offers-the-tools)). A run without a conversation fails
   here too when a tool it offers needs a decision nothing but your app could make, before any model call
   ([When a call needs approval](./tool-approval.md#when-a-call-needs-approval)).
7. **The tool loop.** Microsoft.Extensions.AI's `FunctionInvokingChatClient` calls the model, runs the tools it asks
   for, each through the tool middleware, and calls the model again until it answers. The
   [run options](./defining-agents.md#run-options) set its limits, such as the most rounds of tool calls. Every
   model response passes a gate before the loop runs its calls. There, approval rules, standing approvals and auto
   mode decide each call of a tool that requires approval, and a rejected call gets the reason as its result. If a
   call remains that only your app can decide, such as a question to the user, the run stores a decision for it,
   runs none of the response's calls and ends ([Approval and modes](./tool-approval.md)). A tool that throws does
   not end the run. The model reads that the call failed, and why when the tool threw a `ToolException`
   ([When a tool fails](./toolsets.md#when-a-tool-fails)).

## Inside the tool loop

Before every model call inside the loop, the run appends the new steps to the conversation: tool results, input your
app [steered](./conversations.md#steering) into the run, and the answers of sub-agents running
[in the background](./multi-agent.md#in-the-background). Steered input joins the run here, below run middleware, so
the run shows it to each middleware's `OnSteeringAsync` before it takes it
([Steering input](./middleware.md#steering-input)). Each model response is stored as it arrives, so a crash
loses at most the calls in flight.

When compaction is on and the estimate of a call reaches the maximum of input tokens, the run compacts what the model
sees, while the stored conversation keeps everything ([compaction](./conversations.md#compaction)).

Below compaction, the run's [model policy](./models.md#the-model-policy) makes the call: on the provider and model the
run is on, tried again or moved to another pair when an attempt fails before any of its answer arrived. Each attempt
goes to its provider's client, which Typeshift traces ([Observability](./observability.md)) and hands each JSON
result of a tool as text without white space ([Results](./toolsets.md#results)). A failed attempt stores nothing, so
the conversation holds the answer of the attempt that succeeded and nothing of those before it.

## What each step can change

| Step | Sees | Can |
|---|---|---|
| Run middleware | The agent, the messages, the options and the mode; each input steered into the run | Change the messages and options of this run, answer in place of the model, or drop or replace steered input |
| Context provider | The run | Add instructions, messages and tools to this run |
| Approval rule | Each call that requires approval, with the arguments the model sent | Approve it, reject it with a reason for the model, or abstain |
| Tool middleware | Each tool call: the function, its arguments, the messages so far | Answer in place of the tool, or end the tool loop |

## Where your code runs

A run never comes back to your app's synchronization context, such as a UI thread's in a WPF, WinForms, MAUI or
Blazor app. Typeshift calls your tools, middleware, context providers and store without it, so an `await` in your
code goes on on the thread pool. The code that started the run still comes back to its own context once the run
answers, so a UI updates from there as usual. A tool or middleware that changes the UI itself posts to it, for
example with `Dispatcher.InvokeAsync`.

## What a run costs

Beside the model's own time and tokens, a run costs you the tokens of what Typeshift adds to a request and a small
amount of time of its own. The time is far less than one model call takes, so a provider's variation hides it. The
tokens are the part you can change.

- **Tools.** Each tool the agent offers sends its name, description and parameter schema with every request, so the
  tokens grow with the number of tools and the words you give them. An agent that offers only the tools it needs, with
  short descriptions, costs less on every call, and [designing your toolsets](./toolsets.md#design-your-toolsets)
  shows how to pick them. An app that writes the same tools with Microsoft.Extensions.AI alone sends the same names,
  descriptions and parameters, and the measured requests of a tool round trip differ only by the agent's name on the
  answer of the assistant, as [Performance](./performance.md#on-a-loopback-provider) shows.
- **Built-in tools.** `UseQuestions()` adds the tool `ask_user`, which
  [asks the user](./tool-approval.md#asking-the-user), and a [sub-agent or a handoff](./multi-agent.md) is a tool of
  its own as well. Each is one more schema in every request of the agents that offer it, and an app that wrote the
  same tool by hand would send it too. A run pays for `ask_user` only where the linked section says the tool is
  offered.
- **Structured output.** `RunAsync<T>` sends the JSON schema of `T` as the response format, which the measured
  provider did not count as input tokens. Another provider may count it.
- **A stored conversation.** The model sees the whole stored history on each call until
  [compaction](./conversations.md#compaction) shrinks it, so a long conversation costs input tokens in step with its
  length, and Typeshift's own time grows with it too.
- **Compaction.** A history that needs a summary costs one more model call, and clearing old tool results does not.
- **Typeshift's own time.** It goes to loading and mapping the conversation, resolving the options, creating the
  tools, the tool loop and storing each entry. It is the time of a run outside its model calls and your tools, which
  the run's [spans](./observability.md) show.

[Performance](./performance.md) holds the measured numbers, from a loopback provider and from real ones, and how to
measure on your machine.

## Related

- [Running an agent](./running-agents.md): the calls that start a run, and the raw path.
- [Middleware and context](./middleware.md): wrapping every run and every tool call, and adding context.
- [Approval and modes](./tool-approval.md): what happens when a call needs approval.
- [Conversations](./conversations.md): storing, resuming and steering runs.
- [How Typeshift reads your code](./how-typeshift-reads-your-code.md): what the build writes before any run.
- [Architecture](../contributing/architecture.md#a-run): the same pipeline from the code's side.
- [Performance](./performance.md): what a run costs beside the model, as measured numbers.
