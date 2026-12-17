using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace Typeshift.Tools.Performance.Live;

// Keeps a row of measure live near its plan: once the row's requests would pass its planned count by more than half,
// every further request of the row throws before it reaches the budget, so retries, extra tool rounds and summaries
// a model asks for beyond the plan stop the row rather than spend on
internal sealed class RowLimit(IChatClient inner) : DelegatingChatClient(inner)
{
    private int _sent;
    private int _limit = int.MaxValue;
    private int _planned;

    public int Sent => Volatile.Read(ref _sent);

    public void Begin(int planned)
    {
        Volatile.Write(ref _planned, planned);
        Volatile.Write(ref _limit, planned + planned / 2);
        Volatile.Write(ref _sent, 0);
    }

    public override Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Count();

        return base.GetResponseAsync(messages, options, cancellationToken);
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        Count();

        await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken))
            yield return update;
    }

    private void Count()
    {
        var sent = Interlocked.Increment(ref _sent);
        var limit = Volatile.Read(ref _limit);
        if (sent <= limit) return;

        throw new RowLimitExceededException(string.Create(
            CultureInfo.InvariantCulture,
            $"the row asked for request {sent} of {Volatile.Read(ref _planned)} planned, past the limit of {limit}"));
    }
}
