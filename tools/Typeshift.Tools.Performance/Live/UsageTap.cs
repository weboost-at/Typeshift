using System.Collections.Concurrent;
using Microsoft.Extensions.AI;

namespace Typeshift.Tools.Performance.Live;

// Keeps the usage of every answered request in order, so a token row reads the first request of a run, which is
// the one that carries what the agent offers before any tool result or sub-agent adds to it
internal sealed class UsageTap(IChatClient inner) : DelegatingChatClient(inner)
{
    private readonly ConcurrentQueue<UsageDetails?> _seen = new();

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var response = await base.GetResponseAsync(messages, options, cancellationToken);
        _seen.Enqueue(response.Usage);

        return response;
    }

    public IReadOnlyList<UsageDetails?> Take()
    {
        var taken = new List<UsageDetails?>();
        while (_seen.TryDequeue(out var usage)) taken.Add(usage);

        return taken;
    }
}
