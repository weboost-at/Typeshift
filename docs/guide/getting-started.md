---
title: Getting started
description: Install Typeshift, write a toolset and an agent, and run it in four steps.
---

# Getting started

You'll build an agent that looks up companies in a city, and run it from a console app.

## 1. Install

```bash
dotnet add package Typeshift --prerelease
```

Typeshift needs .NET 11. Add `using Typeshift;` to your files.

## 2. Write a toolset

A tool is a static method. Its XML docs tell the model what it does:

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

The `settings` parameter is yours, not the model's: Typeshift fills it from this record and from what your code sets
before a run. `Configurable(s => s.Limit)` lets stored settings and single runs change the limit:

<!-- snippet: quickstart-settings-record -->
<a id='snippet-quickstart-settings-record'></a>
```cs
internal record FindCompaniesSettings
{
    public int Limit { get; init; } = 5;

    public bool IncludeInactive { get; init; }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Quickstart/FindCompaniesSettings.cs#L3-L10' title='Snippet source file'>snippet source</a> | <a href='#snippet-quickstart-settings-record' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## 3. Write an agent

The agent picks its model, instructions and tools in its constructor:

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

`ConfigureFindCompanies()` is generated for each tool with settings that the agent offers. Call one for a tool the
agent doesn't offer, and the build fails:

```text
ResearchAgent.cs(18,9): error CS0103: The name 'ConfigureSearchTickets' does not exist in the current context
```

## 4. Run it

Create your provider's `IChatClient`. For OpenAI, add the `Microsoft.Extensions.AI.OpenAI` package:

<!-- snippet: openai-chat-client -->
<a id='snippet-openai-chat-client'></a>
```cs
var client = new OpenAIClient(apiKey)
    .GetChatClient("gpt-5-mini")
    .AsIChatClient();
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Models.cs#L165-L169' title='Snippet source file'>snippet source</a> | <a href='#snippet-openai-chat-client' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Then create the runtime and run the agent:

<!-- snippet: quickstart-runtime -->
<a id='snippet-quickstart-runtime'></a>
```cs
await using var runtime = TypeshiftRuntime.Create(client);
await using var research = runtime.CreateHost<ResearchAgent>();

var first = await research.RunAsync("Vienna");

Console.WriteLine($"{research.Agent.Name}: {first.Text}");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Quickstart/Quickstart.cs#L9-L16' title='Snippet source file'>snippet source</a> | <a href='#snippet-quickstart-runtime' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

```text
research_agent: Found Danube Robotics, Prater Motion and Belvedere Optics.
```

The model called `find_companies` with `Vienna`, and the tool ran with the agent's limit of 3.

In ASP.NET Core you register Typeshift once and inject the agent's host instead:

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

## Store settings per customer

Store settings under any id, such as a customer's. They layer over the agent's code:

<!-- snippet: quickstart-settings -->
<a id='snippet-quickstart-settings'></a>
```cs
var settingsId = 42;

await research.WithSettingsId(settingsId).UpdateSettingsAsync(settings => settings with
{
    Temperature = 0.4f,
    FindCompanies = settings.FindCompanies with { Limit = 2 }
});
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Quickstart/Quickstart.cs#L18-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-quickstart-settings' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: quickstart-run -->
<a id='snippet-quickstart-run'></a>
```cs
var answer = await research.WithSettingsId(settingsId).WithConversationId(1).RunAsync("Vienna");

Console.WriteLine($"{research.Agent.Name}: {answer.Text}");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Quickstart/Quickstart.cs#L28-L32' title='Snippet source file'>snippet source</a> | <a href='#snippet-quickstart-run' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

```text
research_agent: Found Danube Robotics and Prater Motion.
```

The stored limit of 2 wins over the agent's 3. The conversation id keeps the conversation, so the next run with id 1
continues it. Typeshift keeps both in memory until you register a [store](./implementing-a-store.md).

## Next steps

- [Providers and models](./models.md): several providers, per-run model choice, fallbacks
- [Dependency injection](./dependency-injection.md): hosts in requests and background jobs
- [Running agents](./running-agents.md): typed answers, streaming and testing

### Docs for coding assistants

Point your coding assistant at [`llms.txt`](https://weboost-at.github.io/Typeshift/llms.txt) (an index of pages) or
[`llms-full.txt`](https://weboost-at.github.io/Typeshift/llms-full.txt) (the whole guide in one file). Every guide
page is also available as Markdown at its address plus `.md`.

## Related

- [What is Typeshift?](./what-is-typeshift.md)
- [Agents](./defining-agents.md)
- [Tools](./toolsets.md)
