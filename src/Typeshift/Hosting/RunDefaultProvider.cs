using Microsoft.Extensions.DependencyInjection;

namespace Typeshift;

// D92: the default provider of one run: the document the app's resolver names for it, else the default provider
// (D63). Asked at most once for the run, when an agent of it first takes the default; its sub-agents and the agents it
// hands off to share it through their handover. A resolution that failed or was cancelled is not kept
internal sealed class RunDefaultProvider(Agent agent, StoreId? settingsId)
{
    private readonly Lock _lock = new();
    private Task<ProviderId?>? _resolving;

    public ValueTask<ProviderId?> GetAsync(IServiceProvider services, CancellationToken ct)
    {
        if (services.GetService<IDefaultProviderResolver>() is not { } resolver)
            return ValueTask.FromResult(ChatClients.DefaultProvider(services));

        Task<Task<ProviderId?>>? start = null;
        Task<ProviderId?> resolving;

        lock (_lock)
        {
            if (_resolving is null or { IsFaulted: true } or { IsCanceled: true })
            {
                start = new Task<Task<ProviderId?>>(() => ResolveAsync(resolver, services, ct));
                _resolving = start.Unwrap();
            }

            resolving = _resolving;
        }

        // The resolver runs outside the lock, cancelled by the token of the run that started it; another run waits
        // for it under its own
        if (start is null) return new(WaitAsync(resolving, services, ct));

        start.RunSynchronously();
        return new(resolving);
    }

    // A run whose own token is live asks again when the run that started the resolution was cancelled
    private async Task<ProviderId?> WaitAsync(
        Task<ProviderId?> resolving,
        IServiceProvider services,
        CancellationToken ct)
    {
        try
        {
            return await resolving.WaitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (resolving.IsCanceled && !ct.IsCancellationRequested)
        {
            return await GetAsync(services, ct).ConfigureAwait(false);
        }
    }

    private async Task<ProviderId?> ResolveAsync(
        IDefaultProviderResolver resolver,
        IServiceProvider services,
        CancellationToken ct)
    {
        var document = await resolver.ResolveAsync(new DefaultProviderRequest(agent, settingsId), ct)
            .ConfigureAwait(false);

        if (document is null) return ChatClients.DefaultProvider(services);

        if (string.IsNullOrWhiteSpace(document.Kind))
        {
            throw new InvalidOperationException(
                $"The default provider resolver {TypeNames.Of(resolver.GetType())} named a provider document without "
                + $"a Kind for the agent '{agent.Name}': set the document's Kind, which your IChatProviderConnector "
                + "switches on.");
        }

        return new ProviderDocument(document);
    }
}
