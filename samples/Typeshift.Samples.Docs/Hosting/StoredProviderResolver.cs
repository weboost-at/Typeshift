namespace Typeshift.Samples.Hosting;

// begin-snippet: default-provider-resolver
// The customer comes from the request's scope, which the app filled, and never from what the request sent
internal sealed class StoredProviderResolver(ICurrentCustomer customer, IStoredProviders providers)
    : IDefaultProviderResolver
{
    public async ValueTask<ChatProvider?> ResolveAsync(
        DefaultProviderRequest request,
        CancellationToken cancellationToken) =>
        customer.Plan == "Business"
            ? await providers.LoadAsync(customer.Id, cancellationToken)
            : null;
}
// end-snippet

// begin-snippet: default-provider-by-settings-id
internal sealed class SettingsProviderResolver(IStoredProviders providers) : IDefaultProviderResolver
{
    public async ValueTask<ChatProvider?> ResolveAsync(
        DefaultProviderRequest request,
        CancellationToken cancellationToken) =>
        request.TryGetSettingsId<int>(out var owner)
            ? await providers.LoadAsync(owner, cancellationToken)
            : null;
}
// end-snippet
