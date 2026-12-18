---
title: Dependency injection
description: Register Typeshift with AddTypeshift(), inject an agent's host, and give tools the services of the current request or job.
---

# Dependency injection

`AddTypeshift()` registers every toolset and agent in your project and the projects it references. You then inject
an agent's host, `AgentHost<TAgent>`, wherever you run it, and its tools see that scope's services.

## Register Typeshift

<!-- snippet: registration -->
<a id='snippet-registration'></a>
```cs
services.AddTypeshift()
    .WithStore<EfTypeshiftStore>()
    .WithRunMiddleware<BlockedTopics>()
    .WithToolMiddleware<AuditToolCalls>();

services.AddKeyedChatClient("openai", fast);
services.AddKeyedChatClient("anthropic", reasoning);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Registration.cs#L19-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-registration' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- The `With...` calls register what your app supplies: a store, middleware, approval rules and so on. The
  [API reference](./reference.md#the-chain) lists them all.
- The chat clients are plain Microsoft.Extensions.AI registrations ([Providers and models](./models.md)).
- Without a store, settings and conversations live in memory ([Stores](./implementing-a-store.md)).

## Inject an agent

`AddTypeshift()` registers an `AgentHost<TAgent>` for each agent, so you inject it like any other service. In a
minimal API:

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

In a controller or a service of your own:

<!-- snippet: inject-host -->
<a id='snippet-inject-host'></a>
```cs
internal sealed class RefundDesk(AgentHost<SupportAgent> support, ICurrentCustomer customer)
{
    public async Task<string> AnswerAsync(string question, CancellationToken ct)
    {
        var answer = await support.WithSettingsId(customer.Id).RunAsync(question, ct);
        return answer.Text;
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/RefundDesk.cs#L5-L14' title='Snippet source file'>snippet source</a> | <a href='#snippet-inject-host' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

::: warning A host from the root provider throws
Resolving `AgentHost<TAgent>` from `app.Services`, or injecting it into a singleton, throws. Its runs would share
one instance of every scoped service, so one customer's data could reach another customer's run. Use a request's
scope, or the runtime as in [background jobs](#use-agents-in-background-jobs).
:::

## Give tools your services

A tool gets the services of the scope its host came from, through an `IServiceProvider` parameter. In a web request
that's the request's scope, so a tool that resolves `ICurrentCustomer` gets this request's customer:

<!-- snippet: read-settings -->
<a id='snippet-read-settings'></a>
```cs
/// <summary>
/// Searches the customer's support tickets, newest first.
/// </summary>
/// <param name="query">Words the ticket's title contains.</param>
public static IReadOnlyList<Ticket> SearchTickets(
    string query,
    SearchTicketsSettings settings,
    IServiceProvider services) =>
    services.GetRequiredService<ITicketClient>().Search(query, settings.IncludeClosed, settings.Limit);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Tickets/TicketToolset.cs#L30-L40' title='Snippet source file'>snippet source</a> | <a href='#snippet-read-settings' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The agent and toolset classes themselves are singletons created with `new`, so their constructors take no services.

### Tool calls at the same time

With `WithConcurrentToolCalls(true)`, the tool calls of one model response run in parallel and share the run's
scope. EF Core allows one operation at a time on a `DbContext`, so a tool that may run in parallel creates its own
context from the factory:

<!-- snippet: db-context-factory -->
<a id='snippet-db-context-factory'></a>
```cs
internal partial class OrderToolset : Toolset
{
    public OrderToolset() => AddTool(GetOrderAsync);

    /// <summary>
    /// Reads one of the customer's orders by its number.
    /// </summary>
    /// <param name="number">The order's number.</param>
    public static async Task<Order?> GetOrderAsync(int number, IServiceProvider services, CancellationToken ct)
    {
        var contexts = services.GetRequiredService<IDbContextFactory<ShopDb>>();
        await using var db = await contexts.CreateDbContextAsync(ct);

        return await db.Orders.FindAsync([number], ct);
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Orders/OrderToolset.cs#L6-L23' title='Snippet source file'>snippet source</a> | <a href='#snippet-db-context-factory' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Register it with `AddDbContextFactory<T>()`. For another service that isn't thread-safe, create a scope inside the
tool with `IServiceScopeFactory`.

## Use agents in background jobs

A `BackgroundService` is a singleton, so inject `ITypeshiftRuntime` instead and create a host per job. Each host gets
a scope of its own, as a request would:

<!-- snippet: background-host -->
<a id='snippet-background-host'></a>
```cs
internal sealed class TicketDigest(ITypeshiftRuntime runtime, TimeProvider time) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1), time);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await DigestAsync(stoppingToken);
        }
    }

    public async Task<string> DigestAsync(CancellationToken ct)
    {
        // A host for each job, so the run gets scoped services of its own, as a request would
        await using var support = runtime.CreateHost<SupportAgent>();

        var answer = await support.RunAsync("Summarize the tickets opened today.", ct);
        return answer.Text;
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/TicketDigest.cs#L6-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-background-host' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Dispose the host with `await using` once its runs are done, which disposes its scope.

A job has no request to fill scoped services such as the current tenant, so fill them through the host's `Services`
before it runs:

<!-- snippet: job-scoped-state -->
<a id='snippet-job-scoped-state'></a>
```cs
internal sealed class TenantDigest(ITypeshiftRuntime runtime)
{
    public async Task<string> DigestAsync(string tenant, CancellationToken ct)
    {
        await using var support = runtime.CreateHost<SupportAgent>();
        support.Services.GetRequiredService<CurrentTenant>().Id = tenant;

        var answer = await support.RunAsync("Summarize the tickets opened today.", ct);
        return answer.Text;
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/TenantDigest.cs#L6-L18' title='Snippet source file'>snippet source</a> | <a href='#snippet-job-scoped-state' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Use agents without a container

A console app or a script creates the runtime directly, with the client that serves every agent:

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

The second argument takes the rest of the registration, and `Services` is the container's service collection:

<!-- snippet: typeshift-runtime-services -->
<a id='snippet-typeshift-runtime-services'></a>
```cs
await using var runtime = TypeshiftRuntime.Create(client, typeshift =>
{
    typeshift.Services.AddLogging(logging => logging.AddConsole());
    typeshift.Services.AddSingleton<ITicketClient>(new InMemoryTicketClient(TimeProvider.System));
});
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/NoContainer.cs#L32-L38' title='Snippet source file'>snippet source</a> | <a href='#snippet-typeshift-runtime-services' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Without `AddLogging`, the runtime logs nothing, including tool exceptions.

## Pick an agent by name

To serve several agents from one endpoint, or to list them on a page, use the runtime's catalog:

<!-- snippet: catalog-list -->
<a id='snippet-catalog-list'></a>
```cs
foreach (var agent in runtime.Agents)
    Console.WriteLine($"{agent.Kind}: {agent.Description}");

foreach (var toolset in runtime.Toolsets)
{
    var tools = toolset.Tools.Select(tool => tool.RequiresApproval ? $"{tool.Name} (asks first)" : tool.Name);
    Console.WriteLine($"{toolset.DisplayName ?? toolset.Type.Name}: {string.Join(", ", tools)}");
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Catalog.cs#L15-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-catalog-list' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`runtime.CreateHost(kind)` returns an `IAgentHost`, the host without the agent's typed `Settings`. Dispose it like
any host the runtime gives you:

<!-- snippet: catalog-host -->
<a id='snippet-catalog-host'></a>
```cs
await using var host = runtime.CreateHost(kind);
var answer = await host.RunAsync(question);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Catalog.cs#L36-L39' title='Snippet source file'>snippet source</a> | <a href='#snippet-catalog-host' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Inside a request, resolve it as a keyed service instead, with `GetRequiredKeyedService<IAgentHost>(kind)` or
`[FromKeyedServices("SupportAgent")]`, so it uses the request's scope.

## Set up your projects

- Typeshift needs .NET 11 (C# 14).
- Reference the package in every project that declares toolsets or agents, or calls `AddTypeshift()`. It carries the
  source generator.
- The package turns on XML docs (`GenerateDocumentationFile`), because tool descriptions come from them. It hides the
  warning for undocumented members unless your project set the property itself.
- A library that calls `AddTypeshift()` registers only its own agents. Your app calls it too.
- The package also collects the XML docs of your types, so the properties of tool parameters and of `RunAsync<T>`
  answers get descriptions. Set `<TypeshiftSchemaAnnotations>false</TypeshiftSchemaAnnotations>` to turn that off,
  for example when a documented `[Obsolete]` or `[Experimental]` type breaks the build, or when the project already
  has a `[SchemaAnnotations]` class of its own.

## Related

- [Running agents](./running-agents.md)
- [Providers and models](./models.md)
- [API reference](./reference.md#the-chain): every `AddTypeshift()` call and its lifetime
