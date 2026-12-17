using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Scenarios;

// M3: the time to the first text update and the whole stream, plain against Typeshift. The loopback paces its chunks,
// so a stream takes tens of milliseconds and the scenario takes fewer pairs
internal static class StreamingScenario
{
    public static async Task RunAsync(ScenarioContext context, CancellationToken ct)
    {
        var sampler = new Sampler(context.Time, context.Spans, context.Effort.Limited(pairs: 100, warmup: 30));
        await using var rig = await context.RigAsync();
        await using var host = rig.Host<PlainAgent>();
        var plain = rig.Plain(PlainAgent.Instruction);

        var a = Variant.Streaming(
            "plain",
            token => plain.StreamAsync(ScenarioContext.Prompt, token),
            context.Time,
            rig.Traffic);
        var b = Variant.Streaming(
            "Typeshift",
            token => host.RunStreamingAsync(ScenarioContext.Prompt, token),
            context.Time,
            rig.Traffic);

        context.Report.Pair("M3", "Streaming", "plain / Typeshift", await sampler.PairAsync(a, b, ct));
    }
}
