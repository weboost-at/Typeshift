#pragma warning disable TYPESHIFT001 // the model policy is experimental, and the scenarios of M10 use it
using System.ClientModel;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Typeshift.Tools.Performance.Clients;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;
using Typeshift.Tools.Performance.Toolsets;

namespace Typeshift.Tools.Performance.Scenarios;

// What a scenario runs on: a loopback provider, the OpenAI client over it, and a Typeshift runtime with the in-memory
// store that has the same client as its default. The raw pipeline, A, is built from the same client
internal sealed class Rig : IAsyncDisposable
{
    private readonly ClientFactory _factory;
    private readonly ServiceProvider _services;

    private Rig(LoopbackProvider loopback, ClientFactory factory, IChatClient client, ServiceProvider services)
    {
        Loopback = loopback;
        _factory = factory;
        Client = client;
        _services = services;
    }

    public LoopbackProvider Loopback { get; }

    public IChatClient Client { get; }

    public ITypeshiftRuntime Runtime => _services.GetRequiredService<ITypeshiftRuntime>();

    public ITypeshiftStore<Guid> Store => _services.GetRequiredService<ITypeshiftStore<Guid>>();

    // measure live passes the client of the real provider and the factory that made it, and the loopback idles
    public static async Task<Rig> CreateAsync(
        LoopbackProvider loopback,
        (ClientFactory Factory, IChatClient Client)? live = null)
    {
        await loopback.StartAsync();

        var factory = live?.Factory ?? new ClientFactory();
        var client = live?.Client ?? factory.CreateLoopback(loopback.Endpoint, LoopbackProvider.DefaultModel);

        var services = new ServiceCollection();
        services.AddChatClient(client);
        services.AddTypeshift()
            .WithStore<InMemoryTypeshiftStore<Guid>>()
            .WithOptions(options => options.ClassifyModelFailure = exception => exception switch
            {
                ClientResultException failed => ModelFailure.FromStatus(failed.Status),
                _ => null
            });

        return new Rig(loopback, factory, client, services.BuildServiceProvider());
    }

    public AgentHost<TAgent> Host<TAgent>() where TAgent : Agent => Runtime.CreateHost<TAgent>();

    // A: the same options Typeshift resolves for the agent, the same tools invoked by Microsoft.Extensions.AI's loop
    // over the same static methods, and a span per model call as an app that exports them records
    public async Task<RawPipeline> RawAsync<TAgent>(AgentHost<TAgent> host) where TAgent : Agent
    {
        var options = await host.ResolveOptionsAsync();
        var tools = options.Tools?.Select(tool => tool is AIFunction function ? Raw(function) : tool).ToList();
        var raw = options.Clone();
        raw.Tools = tools;

        var pipeline = new ChatClientBuilder(Client)
            .UseFunctionInvocation()
            .Use(inner => new AuthorNamed(inner, host.Agent.Name))
            .UseOpenTelemetry(sourceName: SpanClock.RawSource)
            .Build();

        return new RawPipeline(pipeline, raw);
    }

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        _factory.Dispose();
        await Loopback.DisposeAsync();
    }

    private static AIFunction Raw(AIFunction declaration) =>
        new OrderTool(declaration, declaration.Name switch
        {
            OrderToolset.ToolNames.GetOrderStatus => OrderToolset.GetOrderStatus,
            OrderToolset.ToolNames.GetOrderTotal => OrderToolset.GetOrderTotal,
            _ => OrderToolset.ListOrderItems
        });

    // The declaration Typeshift made, invoked as the app would call the method
    private sealed class OrderTool(AIFunction declaration, Func<string, string> invoke)
        : DelegatingAIFunction(declaration)
    {
        protected override ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken ct)
        {
            var given = arguments["orderId"];
            var id = given is JsonElement element ? element.GetString() : given?.ToString();

            // As a function of AIFunctionFactory returns its result: as JSON, which the request then carries
            return ValueTask.FromResult<object?>(JsonSerializer.SerializeToElement(invoke(id ?? string.Empty)));
        }
    }
}

// Typeshift names the agent on every message it answers with, and the next request carries the name; the raw pipeline
// does the same so that both send the same bytes
internal sealed class AuthorNamed(IChatClient inner, string name) : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var response = await base.GetResponseAsync(messages, options, cancellationToken);
        foreach (var message in response.Messages) message.AuthorName = name;

        return response;
    }
}

internal sealed record RawPipeline(IChatClient Client, ChatOptions Options)
{
    public Task<ChatResponse> AskAsync(string prompt, CancellationToken ct) =>
        Client.GetResponseAsync([new ChatMessage(ChatRole.User, prompt)], Options, ct);

    public IAsyncEnumerable<ChatResponseUpdate> StreamAsync(string prompt, CancellationToken ct) =>
        Client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, prompt)], Options, ct);
}

#pragma warning restore TYPESHIFT001
