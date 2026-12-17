using System.Text;
using Microsoft.Extensions.AI;

namespace Typeshift.Tools.Performance.Measuring;

// What a run did: the time to its first text update when it streams, and for a run a pair compares, its answer and the
// tools it called in order. The sampler adds the model calls and request bytes when a loopback answered the run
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

    // Reads the stream to its end, as an app that shows it does
    public static async Task<RunOutcome> OfStreamAsync(IAsyncEnumerable<ChatResponseUpdate> updates, TimeProvider time)
    {
        var started = time.GetTimestamp();
        var answer = new StringBuilder();
        var contents = new List<AIContent>();
        TimeSpan? first = null;

        await foreach (var update in updates)
        {
            if (first is null && update.Text.Length > 0) first = time.GetElapsedTime(started);
            answer.Append(update.Text);
            contents.AddRange(update.Contents.OfType<FunctionCallContent>());
        }

        return new RunOutcome(first, answer.ToString(), ToolsOf(contents));
    }

    private static string ToolsOf(IEnumerable<AIContent> contents) =>
        string.Join(", ", contents.OfType<FunctionCallContent>().Select(call => call.Name));
}
