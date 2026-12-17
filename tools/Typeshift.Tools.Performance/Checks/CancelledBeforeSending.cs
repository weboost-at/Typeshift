using Microsoft.Extensions.AI;

namespace Typeshift.Tools.Performance.Checks;

// A client that cancels its caller's token and throws before it sends anything, as a timeout that fires between the
// budget's slot and the guard does
internal sealed class CancelledBeforeSending(CancellationTokenSource timeout) : IChatClient
{
    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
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
