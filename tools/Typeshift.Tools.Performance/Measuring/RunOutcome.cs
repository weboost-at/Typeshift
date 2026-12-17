using Microsoft.Extensions.AI;

namespace Typeshift.Tools.Performance.Measuring;

// What a run did, read after it was measured: the time to its first text update when it streams, and for a run a pair
// compares, its answer and the tools it called in order. The sampler adds the time to the first update, and the model
// calls and request bytes when a loopback answered the run
internal sealed record RunOutcome(
    TimeSpan? First = null,
    string? Answer = null,
    string? Tools = null,
    int? ModelCalls = null,
    long? RequestBytes = null)
{
    public static RunOutcome Unread { get; } = new();

    public bool Read => Answer is not null;

    public static RunOutcome Of(ChatResponse response) =>
        new(
            Answer: response.Text,
            Tools: ToolsOf(response.Messages.SelectMany(message => message.Contents)));

    // The updates of a stream the sampler read to its end, as an app that shows it does
    public static RunOutcome Of(IReadOnlyList<ChatResponseUpdate> updates) =>
        new(
            Answer: string.Concat(updates.Select(update => update.Text)),
            Tools: ToolsOf(updates.SelectMany(update => update.Contents)));

    private static string ToolsOf(IEnumerable<AIContent> contents) =>
        string.Join(", ", contents.OfType<FunctionCallContent>().Select(call => call.Name));
}
