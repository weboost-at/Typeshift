using Microsoft.Extensions.AI;

namespace Typeshift.Tools.Performance.Clients;

// Turns a provider document into the live client of the configured target, over the guarded HttpClient, on the model
// the document names: the connector a run handed a document uses, so the smoke's connector check reads its own client
internal sealed class LiveConnector(ClientFactory factory) : IChatProviderConnector
{
    public ValueTask<IChatClient> ConnectAsync(ChatProvider provider, CancellationToken cancellationToken) =>
        ValueTask.FromResult(factory.CreateLive(provider.Model));
}
