using Microsoft.Extensions.DependencyInjection;

namespace Typeshift.Tests.Hosting.Support;

// D92: registers a resolver with the connector that serves its documents, and what a test reads of both
public static class ResolverRegistration
{
    extension(IServiceCollection services)
    {
        public void AddResolver<TResolver>(ResolvedProviders provided, Connections connections)
            where TResolver : class, IDefaultProviderResolver
        {
            services.AddSingleton(provided);
            services.AddSingleton(connections);
            services.AddTypeshift()
                .WithDefaultProviderResolver<TResolver>()
                .WithProviderConnector<CountingConnector>();
        }
    }
}

// D92: what a test hands the resolvers and what each ask saw, one for the app
public sealed class ResolvedProviders
{
    private int _asks;

    public ChatProvider? Document { get; set; }

    // Closed until a test answers it with the document the gated resolver names
    public TaskCompletionSource<ChatProvider?> Gate { get; set; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public int Asks => _asks;

    // A document of the scripted kind, told apart from another by its key
    public static ChatProvider DocumentOf(string key) => new() { Kind = "scripted", ApiKey = key };

    public List<string> Agents { get; } = [];

    public List<int?> IntIds { get; } = [];

    public List<Guid?> GuidIds { get; } = [];

    public void Ask(DefaultProviderRequest request)
    {
        Interlocked.Increment(ref _asks);

        lock (Agents)
        {
            Agents.Add(request.Agent.Name);
            IntIds.Add(request.TryGetSettingsId<int>(out var number) ? number : null);
            GuidIds.Add(request.TryGetSettingsId<Guid>(out var guid) ? guid : null);
        }
    }
}

// Names the document the test set, and records each ask
public sealed class DocumentResolver(ResolvedProviders provided) : IDefaultProviderResolver
{
    public ValueTask<ChatProvider?> ResolveAsync(DefaultProviderRequest request, CancellationToken cancellationToken)
    {
        provided.Ask(request);
        return ValueTask.FromResult(provided.Document);
    }
}

// Names no document, so the run takes the default provider
public sealed class NoneResolver(ResolvedProviders provided) : IDefaultProviderResolver
{
    public ValueTask<ChatProvider?> ResolveAsync(DefaultProviderRequest request, CancellationToken cancellationToken)
    {
        provided.Ask(request);
        return ValueTask.FromResult<ChatProvider?>(null);
    }
}

// A resolver that cannot name a document, as one whose database is down
public sealed class FailingResolver : IDefaultProviderResolver
{
    public const string Reason = "The accounts database is down.";

    public ValueTask<ChatProvider?> ResolveAsync(DefaultProviderRequest request, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Reason);
}

// Names what the test's gate answers, once it opens
public sealed class GatedResolver(ResolvedProviders provided) : IDefaultProviderResolver
{
    public async ValueTask<ChatProvider?> ResolveAsync(
        DefaultProviderRequest request,
        CancellationToken cancellationToken)
    {
        provided.Ask(request);
        return await provided.Gate.Task.WaitAsync(cancellationToken);
    }
}

// What the request's scope knows, such as the customer the request is for, which a test fills through the host's
// services
public sealed class Tenant
{
    public ChatProvider? Account { get; set; }
}

// Names the account of the scope's tenant
public sealed class TenantResolver(Tenant tenant) : IDefaultProviderResolver
{
    public ValueTask<ChatProvider?> ResolveAsync(DefaultProviderRequest request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(tenant.Account);
}
