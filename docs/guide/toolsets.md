---
title: Tools
description: Write tools as static methods in a toolset, control their behavior with settings your code sets, and offer MCP servers' tools.
---

# Tools

A tool is a static method with XML docs. Typeshift turns it into the `AIFunction` the model calls, and builds its JSON
schema from the parameters and docs, so there's no schema to keep in sync.

## Write a toolset

A toolset groups tools that agents usually offer together, such as everything about tickets:

<!-- snippet: toolset -->
<a id='snippet-toolset'></a>
```cs
internal partial class TicketToolset : Toolset
{
    public TicketToolset()
    {
        WithDisplayName("Tickets");

        AddTool(SearchTickets)
            .ReadOnly()
            .WithSettings<SearchTicketsSettings>()
            .Configurable(s => s.IncludeClosed)
            .Configurable(s => s.Limit);

        AddTool(GetTicketAsync)
            .WithDescription("Reads one ticket by its number.")
            .ReadOnly();

        AddTool(CloseTicketAsync)
            .RequiresApproval();
    }

    /// <summary>
    /// Searches the customer's support tickets, newest first.
    /// </summary>
    /// <param name="query">Words the ticket's title contains.</param>
    public static IReadOnlyList<Ticket> SearchTickets(
        string query,
        SearchTicketsSettings settings,
        IServiceProvider services) =>
        services.GetRequiredService<ITicketClient>().Search(query, settings.IncludeClosed, settings.Limit);

    /// <param name="number">The ticket's number.</param>
    public static Task<Ticket?> GetTicketAsync(int number, IServiceProvider services, CancellationToken ct) =>
        services.GetRequiredService<ITicketClient>().GetAsync(number, ct);

    /// <summary>
    /// Closes a ticket for good.
    /// </summary>
    /// <param name="number">The ticket's number.</param>
    /// <param name="reason">Why it is closed, as the customer will read it.</param>
    public static Task CloseTicketAsync(int number, string reason, IServiceProvider services, CancellationToken ct) =>
        services.GetRequiredService<ITicketClient>().CloseAsync(number, reason, ct);
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Tickets/TicketToolset.cs#L5-L54' title='Snippet source file'>snippet source</a> | <a href='#snippet-toolset' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- The class is `partial` and derives from `Toolset`.
- `AddTool` takes a static method. `GetTicketAsync` becomes the tool `get_ticket`: snake_case, without `Async`.
  `WithName(...)` picks another name.
- The `<summary>` tells the model when to call the tool, and each `<param>` how to fill an argument.
  `WithDescription(...)` overrides the summary.
- `ReadOnly()` marks a tool that changes nothing, which [plan mode](./tool-approval.md#plan-mode) relies on.
  `RequiresApproval()` makes each call wait for your app ([Approval and modes](./tool-approval.md)).

<a id="names-and-descriptions"></a>

Code elsewhere names tools through generated constants, such as `TicketToolset.ToolNames.CloseTicket`, so a rename
breaks the build instead of a string match.

::: warning Renaming a method renames its tool
Stored settings are keyed by tool name. Pin the old name with `WithName(...)` before you rename a method.
:::

## Parameters and services

Most parameters are arguments the model fills in. Four types are filled by Typeshift instead and never appear in the
schema:

| Parameter type | Receives |
|---|---|
| The tool's settings record | The resolved [tool settings](#tool-settings) |
| `IServiceProvider` | The run's scoped services, such as the current request's |
| `CancellationToken` | The call's token |
| `AIFunctionArguments` | The raw arguments the model sent |

A service as a parameter, such as `ITicketClient tickets`, is not injected: the model would have to fill it, and the
analyzer warns you ([TSH038](./diagnostics.md#tsh038)). Resolve services from `IServiceProvider`, as the toolset
above does. [Dependency injection](./dependency-injection.md) explains which scope that is.

When the model sends arguments that don't fit, such as a missing required value or a string for an `int`, the call
fails before your method runs and the model reads what was wrong, so it can correct itself.

## Return a result

Return a value, `void`, a `Task` or `ValueTask` of either, or an `IAsyncEnumerable<T>`. The model gets the result as
JSON. Return an `AIContent`, such as a `DataContent` with an image, to hand it to the model as is:

<!-- snippet: content-result -->
<a id='snippet-content-result'></a>
```cs
internal partial class TicketScreenshotToolset : Toolset
{
    public TicketScreenshotToolset()
    {
        AddTool(GetScreenshotAsync)
            .ReadOnly();
    }

    /// <summary>
    /// Shows the screenshot the customer attached to a ticket.
    /// </summary>
    /// <param name="number">The ticket's number.</param>
    public static async Task<DataContent> GetScreenshotAsync(
        int number,
        IServiceProvider services,
        CancellationToken ct)
    {
        var png = await services.GetRequiredService<ITicketClient>().GetScreenshotAsync(number, ct);

        return new DataContent(png, "image/png");
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Tickets/TicketScreenshotToolset.cs#L6-L29' title='Snippet source file'>snippet source</a> | <a href='#snippet-content-result' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## When a tool fails

Throw a `ToolException` to tell the model what went wrong. Write the message as a hint, and the model can fix its
call:

<!-- snippet: tool-exception -->
<a id='snippet-tool-exception'></a>
```cs
internal partial class TicketEscalationToolset : Toolset
{
    public TicketEscalationToolset() => AddTool(EscalateTicketAsync);

    /// <summary>
    /// Hands an open ticket to a person of the support team.
    /// </summary>
    /// <param name="number">The ticket's number.</param>
    public static async Task<string> EscalateTicketAsync(int number, IServiceProvider services, CancellationToken ct)
    {
        var ticket = await services.GetRequiredService<ITicketClient>().GetAsync(number, ct)
            ?? throw new ToolException($"No ticket {number} exists. Search for it first.");

        if (ticket.Closed)
            throw new ToolException($"Ticket {number} is closed. Tell the customer to open a new one.");

        return $"Ticket {number} is with the support team now.";
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Tickets/TicketEscalationToolset.cs#L5-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-tool-exception' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Any other exception stays in your app: the model only reads that the call failed, while the exception goes to your
logs and the call's span. After three failing rounds of tool calls in a row, the next failure ends the run
(`WithMaxConsecutiveToolErrors` changes that).

## Tool settings

Tool settings are values you control as the developer, such as how many tickets a search returns. You set them in
code, per customer or for a single run, before the agent runs. The agent can't see or change them, so the tool does
exactly what you configured. Put them in a record and declare it on the tool:

<!-- snippet: settings-record -->
<a id='snippet-settings-record'></a>
```cs
internal record SearchTicketsSettings
{
    public int Limit { get; init; } = 10;

    public bool IncludeClosed { get; init; }

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(5);
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Tickets/SearchTicketsSettings.cs#L3-L12' title='Snippet source file'>snippet source</a> | <a href='#snippet-settings-record' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: settings-picks -->
<a id='snippet-settings-picks'></a>
```cs
AddTool(SearchTickets)
    .ReadOnly()
    .WithSettings<SearchTicketsSettings>()
    .Configurable(s => s.IncludeClosed)
    .Configurable(s => s.Limit);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Tickets/TicketToolset.cs#L12-L18' title='Snippet source file'>snippet source</a> | <a href='#snippet-settings-picks' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- The tool takes the record as a parameter. It isn't part of the tool's schema, so the model can't fill it.
- `Configurable(...)` names the members that stored settings and single runs may change. The others stay as your
  code sets them. `WithConfigurableSettings<T>()` opens every member instead, except those you mark
  `NotConfigurable(...)`.
- An agent sets values for its runs with the generated `Configure{Tool}()`, such as
  `ConfigureSearchTickets().WithLimit(5)`.
- Values resolve in layers: the record's defaults, the agent, stored settings, then the run. The highest layer that
  sets a value wins ([Settings](./settings-and-stores.md#settings-layering)).

The record needs a public parameterless constructor, so write members as properties with initializers rather than a
positional record.

### Storable types

Configurable members need a type that settings can store as JSON:

| Kind | Types |
|---|---|
| Basics | `string`, `bool`, `byte`, `short`, `int`, `long`, `float`, `double`, `decimal`, enums |
| Values | `Guid`, `Uri`, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan`, `ReasoningOptions` |
| Objects | Your own classes, records and record structs with a parameterless constructor and storable members, replaced as a whole |
| Collections | Arrays, `List<T>`, `HashSet<T>` and their interfaces; `Dictionary<TKey, TValue>` keyed by `string` or an enum |

The analyzer reports anything else ([TSH012](./diagnostics.md#tsh012)).

## MCP servers

An agent can offer an MCP server's tools next to its toolsets. Typeshift takes no MCP dependency, so you bring the
client. Name the server in the agent:

<!-- snippet: use-mcp-server -->
<a id='snippet-use-mcp-server'></a>
```cs
UseMcpServer("status_page")
    .ReadOnly();
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/SupportAgent.cs#L35-L38' title='Snippet source file'>snippet source</a> | <a href='#snippet-use-mcp-server' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Then implement `IMcpToolProvider`, which returns the tools for a server name, and register it. This one uses the
`ModelContextProtocol.Core` package:

<!-- snippet: mcp-tool-provider -->
<a id='snippet-mcp-tool-provider'></a>
```cs
internal sealed class McpToolProvider : IMcpToolProvider, IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, McpClient> _clients = [];

    public async ValueTask<IReadOnlyList<AITool>> GetToolsAsync(string server, CancellationToken cancellationToken)
    {
        if (!_clients.TryGetValue(server, out var client))
        {
            var transport = new HttpClientTransport(new() { Endpoint = new Uri($"https://mcp.example.com/{server}") });
            var connected = await McpClient.CreateAsync(transport, cancellationToken: cancellationToken);

            // Two sub-agents may connect a server at the same time: the first connection stays, the other closes
            client = _clients.GetOrAdd(server, connected);

            if (client != connected) await connected.DisposeAsync();
        }

        return [.. await client.ListToolsAsync(cancellationToken: cancellationToken)];
    }

    // The scope that resolved the provider disposes it, and its connections with it
    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients.Values)
        {
            await client.DisposeAsync();
        }
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/McpToolProvider.cs#L7-L37' title='Snippet source file'>snippet source</a> | <a href='#snippet-mcp-tool-provider' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

<!-- snippet: mcp-registration -->
<a id='snippet-mcp-registration'></a>
```cs
services.AddTypeshift()
    .WithMcpToolProvider<McpToolProvider>();
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Registration.cs#L98-L101' title='Snippet source file'>snippet source</a> | <a href='#snippet-mcp-registration' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- The provider is scoped, so each request can connect with its own credentials. Typeshift calls it once per run.
- `ReadOnly()` and `RequiresApproval()` on `UseMcpServer` apply to all of the server's tools.
- A server's tool name that clashes with another tool of the agent fails the run.

::: danger Treat a server's tools as untrusted
The model reads a server's tool descriptions and results, so a server you don't control puts its words into the
model's context.
:::

Some model providers connect MCP servers themselves. Add Microsoft.Extensions.AI's `HostedMcpServerTool` to the chat
options instead; your provider class isn't involved:

<!-- snippet: hosted-mcp -->
<a id='snippet-hosted-mcp'></a>
```cs
WithChatOptions()
    .WithProvider("anthropic")
    .WithModel("claude-sonnet-5-5")
    .WithTools(new HostedMcpServerTool("status_page", new Uri("https://mcp.example.com/status")));
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/StatusAgent.cs#L9-L14' title='Snippet source file'>snippet source</a> | <a href='#snippet-hosted-mcp' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Only some clients send a hosted server to the provider, such as OpenAI's Responses client and Anthropic's beta client.
The others drop it without an error.

## Related

- [Agents](./defining-agents.md#selecting-tools): offering a toolset's tools
- [Settings](./settings-and-stores.md)
- [Dependency injection](./dependency-injection.md)
- [API reference](./reference.md#toolbuilder): every call of a tool's declaration
