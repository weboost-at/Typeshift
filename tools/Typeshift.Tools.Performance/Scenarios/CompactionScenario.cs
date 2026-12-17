using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Measuring;
using Typeshift.Tools.Performance.Plain;

namespace Typeshift.Tools.Performance.Scenarios;

// M6: compaction that summarizes a long history in one extra model call, Microsoft.Extensions.AI's summarizing reducer
// against the compacting agent: different algorithms, same job. A second row keeps the compaction that clears long tool
// results alone, which has no plain counterpart. Each run reads a conversation seeded for it, since compaction leaves
// a summary entry that later runs would start from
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

        var plain = rig.Plain(PlainAgent.Instruction, reducer: PlainReducer.Summarizing);
        var history = Seeds.Messages(SummarizedEntries);
        List<ChatMessage> messages = [];
        var summarized = Guid.Empty;

        var reduced = Variant.Answering(
            "plain",
            token => plain.ConverseAsync(messages, ScenarioContext.Prompt, token),
            rig.Traffic,
            () =>
            {
                // The reducer marks the messages it summarized, so each run gets copies
                messages = [.. history.Select(message => message.Clone())];
                return Task.CompletedTask;
            });

        var compacted = Variant.Answering(
            "Typeshift",
            token => host.WithConversationId(summarized).RunAsync(ScenarioContext.Prompt, cancellationToken: token),
            rig.Traffic,
            async () =>
            {
                summarized = Guid.CreateVersion7();
                await Seeds.StoreAsync(rig.Store, summarized, SummarizedEntries, context.Time, ct);
            });

        var sizes = await FinalRequestsAsync(rig, host, plain, history, context.Time, ct);

        context.Report.Pair(
            "M6",
            "Compaction by summary",
            "SummarizingChatReducer / compacting agent",
            await sampler.PairAsync(reduced, compacted, ct),
            note: "different algorithms, same job: each summarizes the history in one model call"
                + (sizes is null ? "" : $"; the final request is {sizes}"));

        var cleared = Guid.Empty;
        var clearing = Variant.Of(
            "cleared",
            token => host.WithConversationId(cleared).RunAsync(ScenarioContext.Prompt, cancellationToken: token),
            async () =>
            {
                cleared = Guid.CreateVersion7();
                await Seeds.StoreToolResultsAsync(rig.Store, cleared, ClearedEntries, context.Time, ct);
            });

        context.Report.Single(
            "M6",
            "Compaction by clearing",
            "Typeshift only: clearing long tool results, no summary call",
            await sampler.SingleAsync(clearing, ct));
    }

    // The size of the request that follows the summary on either side, which the settings of the reducer bring to
    // about the target of the compacting agent. Only a loopback shows it, so a live provider has no such note
    private static async Task<string?> FinalRequestsAsync(
        Rig rig,
        AgentHost<CompactingAgent> host,
        PlainPipeline plain,
        IReadOnlyList<ChatMessage> history,
        TimeProvider time,
        CancellationToken ct)
    {
        if (rig.Traffic is not { } loopback) return null;

        loopback.CaptureBodies = true;
        loopback.TakeBodies();
        await plain.ConverseAsync([.. history.Select(message => message.Clone())], ScenarioContext.Prompt, ct);
        var sentByPlain = loopback.TakeBodies();

        var conversation = Guid.CreateVersion7();
        await Seeds.StoreAsync(rig.Store, conversation, SummarizedEntries, time, ct);
        await host.WithConversationId(conversation).RunAsync(ScenarioContext.Prompt, cancellationToken: ct);
        var sentByTypeshift = loopback.TakeBodies();
        loopback.CaptureBodies = false;

        return $"{Size(sentByPlain[^1])} for plain, {Size(sentByTypeshift[^1])} for Typeshift";
    }

    private static string Size(byte[] body) => $"{body.Length:N0} bytes, about {body.Length / 4:N0} tokens";
}
