using System.Globalization;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;
using Typeshift.Tools.Performance.Plain;

namespace Typeshift.Tools.Performance.Scenarios;

// M4: a run that calls a tool in one, four and eight rounds, Microsoft.Extensions.AI's loop over the tools an app
// declares for the static methods against the toolset's tools. A further round costs the slope of B - A over the rounds
internal static class ToolScenario
{
    private static readonly int[] Rounds = [1, 4, 8];

    public static async Task RunAsync(ScenarioContext context, CancellationToken ct)
    {
        var added = new List<double>();
        foreach (var rounds in Rounds)
        {
            var row = await RoundsAsync(context, rounds, ct);
            context.Report.Add(row);
            added.Add(row.Difference!.MedianUs);
        }

        var further = Statistics.Slope([.. Rounds.Select(rounds => (double)rounds)], added);
        var last = context.Report.Rows[^1];
        var slope = Invariant($"each further round adds {further:F1} us to B - A");
        context.Report.Replace(last, last with { Note = last.Note is null ? slope : $"{slope}; {last.Note}" });
    }

    private static async Task<MeasureRow> RoundsAsync(ScenarioContext context, int rounds, CancellationToken ct)
    {
        var loopback = new LoopbackProvider(context.Time)
        {
            ToolRounds = rounds,
            DefaultToolArguments = ScenarioContext.OrderArguments
        };
        await using var rig = await context.RigAsync(loopback);
        await using var host = rig.Host<ToolAgent>();
        var plain = rig.Plain(PlainAgent.Instruction, PlainTools.Orders);

        var a = Variant.Answering("plain", token => plain.AskAsync(ScenarioContext.Prompt, token), rig.Traffic);
        var b = Variant.Answering(
            "Typeshift",
            token => host.RunAsync(ScenarioContext.Prompt, cancellationToken: token),
            rig.Traffic);
        var result = await context.Sampler.PairAsync(a, b, ct);

        var name = rounds == 1 ? "Tool round trip, 1 round" : Invariant($"Tool round trip, {rounds} rounds");
        return Report.PairRow("M4", name, "FICC / toolset", result);
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
