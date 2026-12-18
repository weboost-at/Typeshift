---
title: What is Typeshift?
description: Typeshift is a .NET library for strongly typed AI agents and tools on Microsoft.Extensions.AI.
---

# What is Typeshift?

Typeshift is a .NET library for building AI agents in a strongly typed way. A tool is a static method, an agent is a
small class, and the build fails when they don't fit together. It runs on Microsoft.Extensions.AI, so any
`IChatClient` works as the model.

<!-- snippet: quickstart-agent -->
<a id='snippet-quickstart-agent'></a>
```cs
internal partial class ResearchAgent : Agent
{
    public ResearchAgent()
    {
        WithDescription("Researches the companies of a city.");
        WithInstructions("Find companies with the find_companies tool and list them.");

        WithChatOptions()
            .WithModel("gpt-5-mini")
            .WithTemperature(0.2f)
            .Configurable(o => o.Instructions)
            .Configurable(o => o.Temperature);

        UseToolset<CompanyToolset>();

        ConfigureFindCompanies()
            .WithLimit(3);
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Quickstart/ResearchAgent.cs#L3-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-quickstart-agent' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: typeshift-runtime -->
<a id='snippet-typeshift-runtime'></a>
```cs
await using var runtime = TypeshiftRuntime.Create(client);
await using var research = runtime.CreateHost<ResearchAgent>();

var answer = await research.RunAsync("Vienna");

Console.WriteLine($"{research.Agent.Name}: {answer.Text}");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/NoContainer.cs#L14-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-typeshift-runtime' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

::: warning Typeshift is in beta
Releases from 1.0.0-beta.1 on only add API, except members marked experimental. These pages follow `main`, so they
can be ahead of the newest package, whose version is next to the logo.
:::

## What you get

- **Mistakes caught at build time.** Configure a tool the agent doesn't offer, and the build fails. The analyzer
  reports the rest as you type ([Diagnostics](./diagnostics.md)).
- **Tools without schemas.** Static methods with XML docs become `AIFunction`s ([Tools](./toolsets.md)).
- **Providers and models per agent or per run**, with clear errors when a provider isn't registered
  ([Providers and models](./models.md)).
- **Settings your code controls.** Limits, models and instructions are set per customer or per run before the agent
  runs, and the agent can't change them. A typed `Settings` record holds exactly what you allow to change
  ([Settings](./settings-and-stores.md)).
- **Dependency injection** that gives tools the current request's services
  ([Dependency injection](./dependency-injection.md)).
- **Conversations** that are stored step by step and resume after a crash ([Conversations](./conversations.md)).
- **Approval, plan and auto modes, sub-agents and handoffs, middleware, MCP servers, OpenTelemetry and Native AOT.**

## What it builds on and leaves to you

Tools are `AIFunction`s, options are `ChatOptions`, the tool loop is `FunctionInvokingChatClient` and a run returns a
`ChatResponse`. You keep the types you know.

Typeshift ships no provider SDK, no endpoints and no database. You register your provider's `IChatClient`, write the
endpoints your app needs ([Chat endpoints](./chat-endpoint.md) shows a chat UI's), and implement a
[store](./implementing-a-store.md) when settings and conversations must survive a restart.

## Typeshift or Agent Framework?

Microsoft Agent Framework also builds on Microsoft.Extensions.AI. It creates agents at run time and adds workflows,
orchestrations and protocol hosting. Typeshift defines agents in code, checked at build time, and keeps typed
settings and conversations in your store.

You can use both: a Typeshift agent runs as an Agent Framework `AIAgent`
([Use an agent in Agent Framework](./running-agents.md#use-an-agent-in-agent-framework)).

## Before you ship

The defaults suit a first run, not production. Before you ship:

- Register a store; without one, everything lives in memory ([Stores](./implementing-a-store.md#register-your-store)).
- Check that the caller owns a conversation before you run, watch or steer it by an id from a request
  ([Conversations](./conversations.md)).
- Mark as configurable only what customers may change, and never take a settings id or a provider document from the
  request ([Settings](./settings-and-stores.md#settings-layering)).
- Decide which tool calls wait for a person, and write approval rules before anything runs in auto mode
  ([Approval and modes](./tool-approval.md)).
- Throw `ToolException` with messages the model provider may see, and make tools with side effects safe to repeat.
- Treat tools of MCP servers you don't control as untrusted ([MCP servers](./toolsets.md#mcp-servers)).
- Turn on compaction for long conversations ([Compaction](./conversations.md#compaction)).
- With several instances, route each conversation to one instance
  ([Running on several instances](./conversations.md#running-on-several-instances)).
- Keep API keys in configuration, and capture message content in traces only where your backend may keep it
  ([Observability](./observability.md)).

## Related

- [Getting started](./getting-started.md)
- [Agents](./defining-agents.md)
- [Providers and models](./models.md)
