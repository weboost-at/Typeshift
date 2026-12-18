---
title: Agents
description: Declare an agent's instructions, model, tools and configurable settings in its constructor.
---

# Agents

An agent is a class that bundles instructions, chat options and tools for one job. You declare everything in its
constructor, and Typeshift reads that declaration when you build.

## Declare an agent

<!-- snippet: agent -->
<a id='snippet-agent'></a>
```cs
internal partial class SupportAgent : Agent
{
    public SupportAgent()
    {
        WithDescription("Answers customers from their tickets and the help center.");

        WithChatOptions()
            .WithProvider("openai")
            .WithModel("gpt-5-mini")
            .WithTemperature(0.3f)
            .Configurable(o => o.ModelId)
            .Configurable(o => o.Instructions)
            .Configurable(o => o.Temperature);

        UseToolset<TicketToolset>()
            .Include(t => t.SearchTickets)
            .Include(t => t.CloseTicket);

        UseToolset<KnowledgeToolset>()
            .Exclude(t => t.DeleteArticle);

        ConfigureSearchTickets()
            .WithLimit(5);

        UseMcpServer("status_page")
            .ReadOnly();

        UseContext<CustomerProfileContext>();

        UseQuestions();
    }

    protected override string GetInstructions(IServiceProvider services)
    {
        var customer = services.GetRequiredService<ICurrentCustomer>();
        return $"Answer {customer.Name} from their tickets and cite help center articles.";
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/SupportAgent.cs#L8-L55' title='Snippet source file'>snippet source</a> | <a href='#snippet-agent' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The class is `partial` and derives from `Agent`, because Typeshift adds members to it, such as
`ConfigureSearchTickets()`. The agent is named after its class in snake_case, `support_agent` here.

| Call | Does |
|---|---|
| `WithInstructions(text)` | Sets the system prompt. |
| `GetInstructions(services)` override | Builds the system prompt per run ([below](#instructions-built-per-run)). |
| `WithDescription(text)` | Describes the agent to other agents that call it. |
| `WithChatOptions()` | Sets the model, provider, temperature and other chat options ([Providers and models](./models.md)). |
| `WithRunOptions()` | Sets the tool loop's limits, the starting mode and compaction. |
| `UseToolset<T>()` | Offers a toolset's tools. |
| `AddTool(Method)` | Adds a tool of the agent's own. |
| `UseAgent<T>()`, `UseHandoff<T>()` | Offers another agent as a tool or a handoff target ([Sub-agents and handoffs](./multi-agent.md)). |
| `UseMcpServer(name)` | Offers an MCP server's tools ([MCP servers](./toolsets.md#mcp-servers)). |
| `UseContext<T>()` | Adds a context provider ([Context providers](./middleware.md#context-providers)). |
| `UseQuestions()` | Lets the model ask the user a question ([Asking the user](./tool-approval.md#asking-the-user)). |

The [API reference](./reference.md#agent) lists every call.

## Instructions built per run

Override `GetInstructions` when the prompt depends on the request, as `SupportAgent` does for the current customer.
`services` is the run's scope, the same one your tools resolve from.

One agent instance serves every run, so read per-run values from `services`, never from a field. If you make
`Instructions` configurable, stored or run settings replace what this method returns.

## Selecting tools

`UseToolset<T>()` offers every tool of a toolset. `Include` keeps only the tools you pick, and `Exclude` drops some:

<!-- snippet: exclude-tools -->
<a id='snippet-exclude-tools'></a>
```cs
UseToolset<TicketToolset>()
    .Exclude(t => t.CloseTicket);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/TriageAgent.cs#L16-L19' title='Snippet source file'>snippet source</a> | <a href='#snippet-exclude-tools' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`t.CloseTicket` is a generated property, one per tool, so a typo or a tool of another toolset fails the build.

## Switching a tool off

Mark a tool `Configurable` on its use, and settings can switch it off, for example for one customer:

<!-- snippet: switchable-tool -->
<a id='snippet-switchable-tool'></a>
```cs
UseToolset<TicketToolset>()
    .Include(t => t.SearchTickets)
    .Include(t => t.GetTicket)
    .Configurable(t => t.SearchTickets);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/ReviewDeskAgent.cs#L21-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-switchable-tool' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: switch-tool-off -->
<a id='snippet-switch-tool-off'></a>
```cs
await review.WithSettingsId(42).UpdateSettingsAsync(settings => settings with { SearchTicketsEnabled = false });
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/AgentSettings.cs#L60-L62' title='Snippet source file'>snippet source</a> | <a href='#snippet-switch-tool-off' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The agent's `Settings` get a `bool? SearchTicketsEnabled`. `false` removes the tool from the run, and `null` leaves
it to the next settings layer. With nothing set, the tool is on.

## A tool of the agent's own

A tool that only one agent needs can be a static method of the agent itself:

<!-- snippet: agent-own-tool -->
<a id='snippet-agent-own-tool'></a>
```cs
internal partial class BillingAgent : Agent
{
    public BillingAgent()
    {
        WithDescription("Settles charges and invoices.");
        WithInstructions("Settle the customer's charges and invoices.");

        WithChatOptions()
            .WithProvider("openai")
            .WithModel("gpt-5-mini");

        AddTool(GetToday)
            .ReadOnly();
    }

    /// <summary>
    /// Returns today's date, to tell whether an invoice is overdue.
    /// </summary>
    private static DateOnly GetToday(IServiceProvider services)
    {
        var time = services.GetService(typeof(TimeProvider)) as TimeProvider ?? TimeProvider.System;
        return DateOnly.FromDateTime(time.GetLocalNow().DateTime);
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/BillingAgent.cs#L3-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-agent-own-tool' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

It works like a toolset's tool ([Tools](./toolsets.md)), and the method may be private. Move it into a toolset once a
second agent needs it.

## Options and what is configurable

`WithChatOptions()` and `WithRunOptions()` set what every run starts from. `Configurable(...)` marks the values that
stored settings or a single run may change. Everything else stays as your code sets it.

<!-- snippet: run-options -->
<a id='snippet-run-options'></a>
```cs
WithRunOptions()
    .WithMaxToolIterations(10)
    .WithConcurrentToolCalls(true)
    .Configurable(r => r.Mode)
    .Configurable(r => r.MaxToolIterations);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/TriageAgent.cs#L21-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-run-options' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- Without `Configurable(o => o.ModelId)`, settings can't switch the model or provider. Your own code still can, at the
  call site ([Choosing at the call site](./models.md#choosing-at-the-call-site)).
- Run options cover the tool loop (`WithMaxToolIterations`, `WithConcurrentToolCalls`), the starting
  [mode](./tool-approval.md#the-three-modes) and [compaction](./conversations.md#compaction).
- Concurrent tool calls share the run's scoped services, which a `DbContext` can't handle
  ([Tool calls at the same time](./dependency-injection.md#tool-calls-at-the-same-time)).

## The generated settings

Every agent gets a nested `Settings` record, here `SupportAgent.Settings`. It holds exactly what you marked
configurable: chat and run options, each tool's configurable settings and the tool switches. Every member is
nullable, and `null` means "keep what the layer below says".

You store a `Settings` per customer or pass one to a single run. [Settings](./settings-and-stores.md) shows both.

## Rules for the constructor

Typeshift reads the constructor's source at build time instead of running it. That's what lets the build fail on a
tool the agent doesn't offer, and it comes with a few rules. The analyzer reports each break as you type.

- Declarations sit directly in the parameterless constructor, one chain per statement: no `if`, loop or helper
  method around them ([TSH014](./diagnostics.md#tsh014), [TSH015](./diagnostics.md#tsh015)).
- Names, descriptions and other declared values are constants ([TSH002](./diagnostics.md#tsh002)).
- An agent derives from `Agent` directly ([TSH017](./diagnostics.md#tsh017)). Share values through constants and code
  through static methods.
- The constructor takes no services. Tools and `GetInstructions` get them per run.

So agents are defined when you build, not at run time. What varies per customer goes into settings.

## Related

- [Tools](./toolsets.md)
- [Providers and models](./models.md)
- [Running agents](./running-agents.md)
- [Settings](./settings-and-stores.md)
