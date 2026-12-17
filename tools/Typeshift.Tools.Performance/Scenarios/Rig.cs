#pragma warning disable TYPESHIFT001 // the model policy is experimental, and the scenarios of M10 use it
using System.ClientModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Typeshift.Tools.Performance.Clients;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Plain;

namespace Typeshift.Tools.Performance.Scenarios;

// What a scenario runs on: a loopback provider, the OpenAI client over it, and a Typeshift runtime with the in-memory
// store that has the same client as its default. The plain pipeline, A, is built by each scenario over the same client
internal sealed class Rig : IAsyncDisposable
{
    private readonly ClientFactory _factory;
    private readonly ServiceProvider _services;

    private Rig(
        LoopbackProvider loopback,
        ClientFactory factory,
        IChatClient client,
        ServiceProvider services,
        bool live)
    {
        Loopback = loopback;
        Traffic = live ? null : loopback;
        _factory = factory;
        Client = client;
        _services = services;
    }

    public LoopbackProvider Loopback { get; }

    // The loopback that answers the rig's runs and counts their calls and bytes; none when a live provider answers
    public LoopbackProvider? Traffic { get; }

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

        return new Rig(loopback, factory, client, services.BuildServiceProvider(), live is not null);
    }

    public AgentHost<TAgent> Host<TAgent>() where TAgent : Agent => Runtime.CreateHost<TAgent>();

    // A over the same client, with the model the offline agents name; live, the client's own model, as the agents use
    public PlainPipeline Plain(
        string instructions,
        IEnumerable<AITool>? tools = null,
        Func<IChatClient, IChatReducer>? reducer = null) =>
        new(Client, instructions, Traffic is null ? null : LoopbackProvider.DefaultModel, tools, reducer);

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        _factory.Dispose();
        await Loopback.DisposeAsync();
    }
}

#pragma warning restore TYPESHIFT001
