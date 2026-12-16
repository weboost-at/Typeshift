using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Scenarios;

// M6: compaction that clears long tool results alone, against compaction that has to summarize, which is one more
// model call: the difference is the summary call's client-side cost. Each run reads a conversation seeded for it, since
// compaction leaves a summary entry that later runs would start from
internal static class CompactionScenario
{
    // 15 results of 2,000 characters clear to under the target; 200 questions and answers need a summary
    public const int ClearedEntries = 15;
    public const int SummarizedEntries = 200;

    public static async Task RunAsync(ScenarioContext context, CancellationToken ct)
    {
        var sampler = new Sampler(context.Time, context.Spans, context.Effort.Limited(pairs: 100, warmup: 20));
        await using var rig = await context.RigAsync();
        await using var host = rig.Host<CompactingAgent>();

        var cleared = Guid.Empty;
        var summarized = Guid.Empty;

        var a = Variant.Of(
            "cleared",
            token => host.WithConversationId(cleared).RunAsync(ScenarioContext.Prompt, cancellationToken: token),
            async () =>
            {
                cleared = Guid.CreateVersion7();
                await Seeds.StoreToolResultsAsync(rig.Store, cleared, ClearedEntries, context.Time, ct);
            });

        var b = Variant.Of(
            "summarized",
            token => host.WithConversationId(summarized).RunAsync(ScenarioContext.Prompt, cancellationToken: token),
            async () =>
            {
                summarized = Guid.CreateVersion7();
                await Seeds.StoreAsync(rig.Store, summarized, SummarizedEntries, context.Time, ct);
            });

        context.Report.Pair(
            "M6",
            "Compaction",
            "clearing only / with a summary call",
            await sampler.PairAsync(a, b, ct),
            note: "the histories differ; B - A is the summary call");
    }
}
