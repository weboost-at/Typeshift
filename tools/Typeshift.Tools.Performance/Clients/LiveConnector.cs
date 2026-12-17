using Microsoft.Extensions.AI;

namespace Typeshift.Tools.Performance.Clients;

// Turns a provider document into the client of the configured target, on the model the document names: the connector a
// run handed a document uses, so the smoke's connector check reads its own client. How the client is built, over the
// guarded HttpClient and below the budget, is the caller's: the connector only asks for it
internal sealed class LiveConnector(Func<string?, IChatClient> create) : IChatProviderConnector
{
    public ValueTask<IChatClient> ConnectAsync(ChatProvider provider, CancellationToken cancellationToken) =>
        ValueTask.FromResult(create(provider.Model));
}
