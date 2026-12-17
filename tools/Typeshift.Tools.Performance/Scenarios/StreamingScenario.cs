using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Scenarios;

// M3: the time to the first text update and the whole stream, raw against Typeshift. The loopback paces its chunks, so
// a stream takes tens of milliseconds and the scenario takes fewer pairs
internal static class StreamingScenario
{
    public static async Task RunAsync(ScenarioContext context, CancellationToken ct)
    {
        var sampler = new Sampler(context.Time, context.Spans, context.Effort.Limited(pairs: 100, warmup: 30));
        await using var rig = await context.RigAsync();
        await using var host = rig.Host<PlainAgent>();
        var raw = await rig.RawAsync(host);

        var a = new Variant("raw", token => FirstAsync(raw.StreamAsync(ScenarioContext.Prompt, token), context.Time));
        var b = new Variant(
            "Typeshift",
            token => FirstAsync(host.RunStreamingAsync(ScenarioContext.Prompt, token), context.Time));

        context.Report.Pair("M3", "Streaming", "raw / Typeshift", await sampler.PairAsync(a, b, ct));
    }

    // Reads the stream to its end and returns the time to the first update that holds text
    internal static async Task<TimeSpan?> FirstAsync(IAsyncEnumerable<ChatResponseUpdate> updates, TimeProvider time)
    {
        var started = time.GetTimestamp();
        TimeSpan? first = null;

        await foreach (var update in updates)
        {
            if (first is null && update.Text.Length > 0) first = time.GetElapsedTime(started);
        }

        return first;
    }
}
