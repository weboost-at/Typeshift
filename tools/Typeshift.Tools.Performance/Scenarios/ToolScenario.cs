using System.Globalization;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Scenarios;

// M4: a run that calls a tool once and one that calls it in four rounds, Microsoft.Extensions.AI's loop over the
// static methods against the toolset's tools. A further round costs the difference between the two, over three
internal static class ToolScenario
{
    public static async Task RunAsync(ScenarioContext context, CancellationToken ct)
    {
        var one = await RoundsAsync(context, rounds: 1, ct);
        var four = await RoundsAsync(context, rounds: 4, ct);

        var further = (Added(four) - Added(one)) / 3;
        context.Report.Add(one with { Id = "M4", Name = "Tool round trip, 1 round" });
        context.Report.Add(four with
        {
            Id = "M4",
            Name = "Tool round trip, 4 rounds",
            Note = Invariant($"each further round adds {further:F1} us to B - A")
        });
    }

    internal static async Task<MeasureRow> RoundsAsync(ScenarioContext context, int rounds, CancellationToken ct)
    {
        var loopback = new LoopbackProvider(context.Time)
        {
            ToolRounds = rounds,
            DefaultToolArguments = ScenarioContext.OrderArguments
        };
        await using var rig = await context.RigAsync(loopback);
        await using var host = rig.Host<ToolAgent>();
        var raw = await rig.RawAsync(host);

        var a = Variant.Of("raw", token => raw.AskAsync(ScenarioContext.Prompt, token));
        var b = Variant.Of("Typeshift", token => host.RunAsync(ScenarioContext.Prompt, cancellationToken: token));
        var result = await context.Sampler.PairAsync(a, b, ct);

        return Report.PairRow("M4", "Tool round trip", "FICC / toolset", result);
    }

    private static double Added(MeasureRow row) => row.Difference!.MedianUs;

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
