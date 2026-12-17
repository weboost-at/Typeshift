using System.Globalization;
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Scenarios;

// M5: a run on a stored conversation of 0, 100, 400 and 1,600 entries against an app that keeps the same history in a
// list of its own and sends it with the question, and the slope of the stored run's time over the entries. Each run
// reads a history seeded for it, since a run appends to the one it reads
internal static class HistoryScenario
{
    private static readonly int[] Lengths = [0, 100, 400, 1_600];

    public static async Task RunAsync(ScenarioContext context, CancellationToken ct)
    {
        var sampler = new Sampler(context.Time, context.Spans, context.Effort.Limited(pairs: 100, warmup: 20));
        var lengths = new List<double>();
        var medians = new List<double>();

        foreach (var length in Lengths)
        {
            // A rig of its own, so the conversations seeded for one length are gone before the next
            await using var rig = await context.RigAsync();
            await using var host = rig.Host<PlainAgent>();
            var plain = rig.Plain(PlainAgent.Instruction);

            var history = Seeds.Messages(length);
            List<ChatMessage> messages = [];
            var conversation = Guid.Empty;

            var a = Variant.Answering(
                "plain",
                token => plain.ConverseAsync(messages, ScenarioContext.Prompt, token),
                rig.Traffic,
                () =>
                {
                    messages = [.. history];
                    return Task.CompletedTask;
                });

            var b = Variant.Answering(
                "Typeshift",
                token => host
                    .WithConversationId(conversation)
                    .RunAsync(ScenarioContext.Prompt, cancellationToken: token),
                rig.Traffic,
                async () =>
                {
                    conversation = Guid.CreateVersion7();
                    await Seeds.StoreAsync(rig.Store, conversation, length, context.Time, ct);
                });

            var result = await sampler.PairAsync(a, b, ct);
            context.Report.Pair("M5", $"Stored history of {length} entries", "plain / Typeshift", result);
            lengths.Add(length);
            medians.Add(Statistics.Median([.. result.B.Select(sample => sample.WallUs)]));
            GC.Collect();
        }

        var slope = Statistics.Slope(lengths, medians);
        var last = context.Report.Rows[^1];
        context.Report.Replace(last, last with
        {
            Note = string.Create(
                CultureInfo.InvariantCulture,
                $"slope of the stored run over the four lengths: {slope:F2} us per entry")
        });
    }
}
