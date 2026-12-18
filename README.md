<a id="readme-top"></a>

<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/public/brand/logo-dark.svg">
  <img src="docs/public/brand/logo.svg" alt="Typeshift by weboost" height="56">
</picture>

**Strongly typed AI agents and tools for .NET, built on [Microsoft.Extensions.AI](https://learn.microsoft.com/dotnet/ai/microsoft-extensions-ai).**

<a href="https://www.nuget.org/packages/Typeshift"><img src="https://img.shields.io/nuget/vpre/Typeshift?style=flat-square&label=nuget" alt="NuGet"></a>
<a href="https://github.com/weboost-at/Typeshift/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/weboost-at/Typeshift/ci.yml?branch=main&style=flat-square&label=ci" alt="CI"></a>
<a href="https://weboost-at.github.io/Typeshift/"><img src="https://img.shields.io/badge/docs-guide-blue?style=flat-square" alt="Documentation"></a>
<a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-green?style=flat-square" alt="License: MIT"></a>
<img src="https://img.shields.io/badge/.NET-11-512bd4?style=flat-square" alt=".NET 11">

**[Documentation](https://weboost-at.github.io/Typeshift/)** ·
[Getting started](https://weboost-at.github.io/Typeshift/guide/getting-started) ·
[Changelog](CHANGELOG.md)

</div>

Tools are static methods, agents are small classes, and the build fails when they don't fit together. Any
`IChatClient` serves the model.

> [!NOTE]
> Typeshift is in beta: releases only add API, except members marked experimental.

## Quick start

```bash
dotnet add package Typeshift --prerelease
```

A tool is a static method, and its XML docs tell the model what it does. Its `settings` are yours: you set them in
code, per customer or per run before the agent runs, and the agent can't change them, so the tool behaves the way
you decided:

<!-- snippet: quickstart-toolset -->
<a id='snippet-quickstart-toolset'></a>
```cs
internal partial class CompanyToolset : Toolset
{
    public CompanyToolset()
    {
        WithDisplayName("Companies");

        AddTool(FindCompanies)
            .WithSettings<FindCompaniesSettings>()
            .Configurable(s => s.Limit);
    }

    /// <summary>
    /// Finds the companies of a city.
    /// </summary>
    /// <param name="city">The city the companies are based in.</param>
    public static IReadOnlyList<Company> FindCompanies(string city, FindCompaniesSettings settings) =>
    [
        .. Companies
            .Where(company => company.City.Equals(city, StringComparison.OrdinalIgnoreCase))
            .Where(company => company.Active || settings.IncludeInactive)
            .Take(settings.Limit)
    ];

    private static readonly Company[] Companies =
    [
        new("Danube Robotics", "Vienna", Active: true),
        new("Prater Motion", "Vienna", Active: true),
        new("Belvedere Optics", "Vienna", Active: true),
        new("Graz Gearworks", "Graz", Active: false)
    ];
}

internal sealed record Company(string Name, string City, bool Active);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Quickstart/CompanyToolset.cs#L3-L37' title='Snippet source file'>snippet source</a> | <a href='#snippet-quickstart-toolset' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

An agent picks its model, instructions and tools in its constructor:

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

Run it with your provider's `IChatClient`:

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

Or register Typeshift in ASP.NET Core and inject the agent's host:

<!-- snippet: minimal-api -->
<a id='snippet-minimal-api'></a>
```cs
builder.Services.AddTypeshift();
builder.Services.AddChatClient(client);

var app = builder.Build();

app.MapGet("/research/{city}", async (string city, AgentHost<ResearchAgent> research) =>
    (await research.RunAsync(city)).Text);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/MinimalApi.cs#L21-L29' title='Snippet source file'>snippet source</a> | <a href='#snippet-minimal-api' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

[Getting started](https://weboost-at.github.io/Typeshift/guide/getting-started) walks through every line.

## Why Typeshift

- **The build catches mistakes.** Configure a tool the agent doesn't offer, and it fails to compile. The analyzer
  reports the rest as you type.
- **Providers and models are easy to switch.** Name them per agent, per customer or per run, with retries and
  fallbacks, and get a clear error when a provider isn't registered.
- **You stay in control of the settings.** Limits, filters and options that tools and runs use are set by your code,
  per customer or per run, before the agent runs, never by the model. Each agent gets a typed `Settings` record of
  exactly what you allow to change.
- **It's still Microsoft.Extensions.AI.** Tools are `AIFunction`s and a run returns a `ChatResponse`.
- **It publishes with Native AOT.** Generated code never reflects over your types.

## Features

| Feature | |
|---|---|
| [Providers and models](https://weboost-at.github.io/Typeshift/guide/models) | Several providers, per-run choice, model policies |
| [Tools](https://weboost-at.github.io/Typeshift/guide/toolsets) | Static methods, settings only your code controls, MCP servers |
| [Dependency injection](https://weboost-at.github.io/Typeshift/guide/dependency-injection) | Tools use the current request's services |
| [Settings](https://weboost-at.github.io/Typeshift/guide/settings-and-stores) | Per customer and per run, in memory or your database |
| [Conversations](https://weboost-at.github.io/Typeshift/guide/conversations) | Resume after a crash, steer a run, watch it live, compaction |
| [Approval and modes](https://weboost-at.github.io/Typeshift/guide/tool-approval) | Approve tool calls, plan first, or run in auto mode |
| [Sub-agents and handoffs](https://weboost-at.github.io/Typeshift/guide/multi-agent) | Agents as tools, or handing a conversation on |
| [Middleware and context](https://weboost-at.github.io/Typeshift/guide/middleware) | Wrap runs and tool calls, add context to every run |
| [Observability](https://weboost-at.github.io/Typeshift/guide/observability) | OpenTelemetry spans, metrics and logs |

<details>
<summary><b>A coding agent in one class</b></summary>

<!-- snippet: coding-agent -->
<a id='snippet-coding-agent'></a>
```cs
internal partial class CodingAgent : Agent
{
    public CodingAgent()
    {
        WithInstructions(
            "Work in the customer's workspace. Read before you change anything, and run the tests after every change.");

        WithChatOptions()
            .WithProvider("anthropic")
            .WithModel("claude-sonnet-5-5");

        UseToolset<WorkspaceToolset>();

        UseAgent<ExploreAgent>()
            .InBackground();

        WithRunOptions()
            .WithMode(AgentMode.Plan)
            .WithMaxToolIterations(500)
            .WithMaxInputTokens(150_000)
            .WithSummaryModel("claude-haiku-5-5")
            .Configurable(r => r.MaxToolIterations)
            .Configurable(r => r.SummaryModel);
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/CodingAgent.cs#L5-L35' title='Snippet source file'>snippet source</a> | <a href='#snippet-coding-agent' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

</details>

## Contributing

Contributions are welcome. [`AGENTS.md`](AGENTS.md) maps each task to its playbook, and the
[contributing guide](https://weboost-at.github.io/Typeshift/contributing/) covers building, testing and the docs. Code
may be written with AI. Docs may be drafted with AI, but a person reviews and rewrites them.

## License

[MIT](LICENSE)

<p align="right"><a href="#readme-top">↑ Back to top</a></p>
