using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Guards;

namespace Typeshift.Tools.Performance.Checks;

// A client that cancels its caller's token and throws, as a timeout does: before it sends anything, as one that fires
// between the budget's slot and the guard, or, given a client over a guard, after the guard let its request through
internal sealed class CancellingClient(CancellationTokenSource timeout, HttpClient? guarded = null) : IChatClient
{
    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        if (guarded is not null) await guarded.GetAsync($"http://{HostGuard.Loopback}/v1/models", cancellationToken);

        await timeout.CancelAsync();
        cancellationToken.ThrowIfCancellationRequested();

        return new ChatResponse();
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("This client answers only GetResponseAsync.");

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}

// The network under a guard in a check: it answers every request at once
internal sealed class AnsweringHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
        Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK));
}
