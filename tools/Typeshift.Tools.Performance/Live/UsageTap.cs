using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace Typeshift.Tools.Performance.Live;

// Keeps the usage of every answered request, a stream's from its last usage update, in two ways: in order, so a token
// row reads the first request of a run, which carries what the agent offers before any tool result or sub-agent adds
// to it; and summed by the trace of the measured run that made it, so each sample holds its own tokens while runs
// overlap. A request outside a traced run is kept in order only
internal sealed class UsageTap(IChatClient inner) : DelegatingChatClient(inner)
{
    private readonly ConcurrentQueue<UsageDetails?> _seen = new();
    private readonly ConcurrentDictionary<ActivityTraceId, RunUsage> _byRun = new();

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var trace = Activity.Current?.TraceId;
        var response = await base.GetResponseAsync(messages, options, cancellationToken);
        Seen(trace, response.Usage);

        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var trace = Activity.Current?.TraceId;
        UsageDetails? usage = null;

        try
        {
            await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken))
            {
                foreach (var content in update.Contents)
                    if (content is UsageContent reported) usage = reported.Details;

                yield return update;
            }
        }
        finally
        {
            Seen(trace, usage);
        }
    }

    public IReadOnlyList<UsageDetails?> Take()
    {
        var taken = new List<UsageDetails?>();
        while (_seen.TryDequeue(out var usage)) taken.Add(usage);

        return taken;
    }

    // The tokens of every request the run of this trace made, or null when it made none that reported usage
    public RunUsage? Take(ActivityTraceId trace) => _byRun.TryRemove(trace, out var usage) ? usage : null;

    // At the end of a row: the usage of requests no measured run took, such as a run's that failed, goes with it
    public void Clear()
    {
        _seen.Clear();
        _byRun.Clear();
    }

    private void Seen(ActivityTraceId? trace, UsageDetails? usage)
    {
        _seen.Enqueue(usage);
        if (trace is not { } run || usage is null) return;

        var added = RunUsage.Of(usage);
        _byRun.AddOrUpdate(run, added, (_, before) => before + added);
    }
}

// The input, cached input and output tokens of a run's requests
internal sealed record RunUsage(long Input, long Cached, long Output)
{
    public static RunUsage Of(UsageDetails usage) =>
        new(usage.InputTokenCount ?? 0, usage.CachedInputTokenCount ?? 0, usage.OutputTokenCount ?? 0);

    public static RunUsage operator +(RunUsage left, RunUsage right) =>
        new(left.Input + right.Input, left.Cached + right.Cached, left.Output + right.Output);
}
