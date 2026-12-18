---
layout: home

hero:
  name: Typeshift
  text: Strongly typed AI agents for .NET
  tagline: Write tools as static methods and agents as small classes, and let the build catch what doesn't fit.
  actions:
    - theme: brand
      text: Get started
      link: /guide/getting-started
    - theme: alt
      text: What is Typeshift?
      link: /guide/what-is-typeshift
    - theme: alt
      text: View on GitHub
      link: https://github.com/weboost-at/Typeshift

features:
  - title: Write tools as methods
    details: A static method with XML docs becomes a tool. Its settings, such as a search limit, are set by your code and can't be changed by the agent.
    link: /guide/toolsets
    linkText: Tools
  - title: Define agents in code
    details: The constructor picks the model, instructions and tools. Configure a tool the agent doesn't offer, and the build fails.
    link: /guide/defining-agents
    linkText: Agents
  - title: Switch providers and models
    details: Name them per agent, per customer or per run, with retries and fallbacks when a model call fails.
    link: /guide/models
    linkText: Providers and models
  - title: Inject agents anywhere
    details: Inject an agent's host into an endpoint or a service, and its tools use that request's services.
    link: /guide/dependency-injection
    linkText: Dependency injection
  - title: Control settings per customer
    details: Set limits, models and instructions per customer or per run, before the agent runs. A typed Settings record holds what you allow to change.
    link: /guide/settings-and-stores
    linkText: Settings
  - title: Keep conversations
    details: Every step is stored as it happens, so a run resumes after a crash. Approve tool calls before they run.
    link: /guide/conversations
    linkText: Conversations
---

## Quick start

```bash
dotnet add package Typeshift --prerelease
```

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

[Getting started](./guide/getting-started.md) writes the toolset this agent uses.
