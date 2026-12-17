using System.Globalization;
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Agents.Live;
using Typeshift.Tools.Performance.Budget;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;
using Typeshift.Tools.Performance.Plain;
using Typeshift.Tools.Performance.Scenarios;
using Typeshift.Tools.Performance.Smoke;
using Typeshift.Tools.Performance.Toolsets;
using CallerAgent = Typeshift.Tools.Performance.Agents.Live.CallerAgent;

namespace Typeshift.Tools.Performance.Live;

// The rows of measure live that time a run, as plain and Typeshift pairs: M1, M3, M4 at one and eight rounds, M5 at
// three lengths, M6, M7 and M12, each for the source that answers, with the sizes of LiveSizes. A pair's questions end
// with one tag, so that both variants' prefixes stay cacheable. A row that fails is reported and the next one goes on,
// unless the budget or the wall time stopped it, which stops the command. With an id, only that id's rows run
internal sealed class LiveRows(
    TimeProvider time,
    SpanClock spans,
    UsageTap tap,
    Report report,
    Func<LiveSizes.Row, Effort> effort,
    RowLimit limit,
    Action<string, Exception> onFailed,
    LoopbackProvider? standIn = null,
    string? only = null)
{
    private const string Question = ScenarioContext.Prompt;
    private const string ToolPrompt = "Where is my order A-1001? Look it up first.";
    private const string ChainPrompt =
        "Where is my order A-1001? Look it up, then look up each order the result names next, until none is left.";

    public async Task RunAsync(RigSource source, CancellationToken ct)
    {
        await RowAsync(source, LiveSizes.Run, "a run", () => RunAsync(source, LiveSizes.Run, ct), ct);
        await RowAsync(source, LiveSizes.Stream, "streaming", () => StreamAsync(source, ct), ct);
        await RowAsync(
            source,
            LiveSizes.OneRound,
            "1 tool round",
            () => ToolAsync(source, LiveSizes.OneRound, rounds: 1, ct),
            ct);
        await RowAsync(
            source,
            LiveSizes.EightRounds,
            $"{ChainToolset.Rounds} tool rounds",
            () => ToolAsync(source, LiveSizes.EightRounds, rounds: ChainToolset.Rounds, ct),
            ct);

        foreach (var entries in LiveSizes.HistoryEntries)
        {
            await RowAsync(
                source,
                LiveSizes.History(entries),
                $"{entries.ToString(CultureInfo.InvariantCulture)} entries",
                () => HistoryAsync(source, entries, ct),
                ct);
        }

        await RowAsync(source, LiveSizes.Compaction, "compaction", () => CompactionAsync(source, ct), ct);
        await RowAsync(source, LiveSizes.SubAgent, "sub-agent", () => SubAgentAsync(source, ct), ct);
        await RowAsync(source, LiveSizes.Structured, "structured output", () => StructuredAsync(source, ct), ct);
    }

    // One row within its planned requests: a failure, M12's answer that is no valid JSON among them, is the row's
    // alone. The usage of runs the row left behind is dropped with it
    public async Task GuardedAsync(string row, int planned, Func<Task> run, CancellationToken ct)
    {
        limit.Begin(planned);
        try
        {
            await run();
        }
        catch (Exception exception) when (!ct.IsCancellationRequested && !Exhausted(exception))
        {
            onFailed(row, exception);
        }
        finally
        {
            tap.Clear();
        }
    }

    // The budget refused a request, which a run may wrap, alone or among others: no later row could run either
    private static bool Exhausted(Exception exception) =>
        exception switch
        {
            BudgetExhaustedException => true,
            AggregateException aggregate => aggregate.InnerExceptions.Any(Exhausted),
            { InnerException: { } inner } => Exhausted(inner),
            _ => false
        };

    private Task RowAsync(RigSource source, LiveSizes.Row size, string name, Func<Task> run, CancellationToken ct) =>
        only is { } id && size.Id != id
            ? Task.CompletedTask
            : GuardedAsync($"{size.Id} {name}, {source.Name}", size.RequestsAt(effort(size)), run, ct);

    private async Task RunAsync(RigSource source, LiveSizes.Row size, CancellationToken ct)
    {
        await using var lease = await source.LeaseAsync();
        var rig = lease.Rig;
        await using var host = rig.Host<SmokeAgent>();
        var plain = rig.Plain(SmokeAgent.Instruction);
        var nonce = new PairNonce();

        var a = nonce.Counting(Variant.Answering(
            "plain",
            token => plain.AskAsync(nonce.Tag(Question), token),
            rig.Traffic));
        var b = nonce.Counting(Variant.Answering(
            "Typeshift",
            token => host.RunAsync(nonce.Tag(Question), cancellationToken: token),
            rig.Traffic));

        report.Add(Report.PairRow(
            size.Id,
            $"A run, {source.Name}",
            "plain / Typeshift",
            await Sampler(size).PairAsync(a, b, ct)));
    }

    private async Task StreamAsync(RigSource source, CancellationToken ct)
    {
        await using var lease = await source.LeaseAsync();
        var rig = lease.Rig;
        await using var host = rig.Host<SmokeAgent>();
        var plain = rig.Plain(SmokeAgent.Instruction);
        var nonce = new PairNonce();

        var a = nonce.Counting(Variant.Streaming(
            "plain",
            token => plain.StreamAsync(nonce.Tag(Question), token),
            rig.Traffic));
        var b = nonce.Counting(Variant.Streaming(
            "Typeshift",
            token => host.RunStreamingAsync(nonce.Tag(Question), token),
            rig.Traffic));

        report.Add(Report.PairRow(
            LiveSizes.Stream.Id,
            $"Streaming, {source.Name}",
            "plain / Typeshift",
            await Sampler(LiveSizes.Stream).PairAsync(a, b, ct)));
    }

    // One round asks the three order tools, eight make a model follow a chain of orders, one call after the other
    private async Task ToolAsync(RigSource source, LiveSizes.Row size, int rounds, CancellationToken ct)
    {
        await using var lease = await source.LeaseAsync(rounds);
        var rig = lease.Rig;

        if (rounds == 1)
        {
            await using var tools = rig.Host<LiveToolsAgent>();
            await ToolPairAsync(source, size, rig, PlainTools.Orders, ToolPrompt,
                (text, token) => tools.RunAsync(text, cancellationToken: token), ct);
            return;
        }

        await using var chain = rig.Host<LiveChainAgent>();
        await ToolPairAsync(source, size, rig, PlainTools.Chain, ChainPrompt,
            (text, token) => chain.RunAsync(text, cancellationToken: token), ct);
    }

    private async Task ToolPairAsync(
        RigSource source,
        LiveSizes.Row size,
        Rig rig,
        IReadOnlyList<AITool> tools,
        string prompt,
        Func<string, CancellationToken, Task<ChatResponse>> run,
        CancellationToken ct)
    {
        var plain = rig.Plain(SmokeAgent.Instruction, tools);
        var nonce = new PairNonce();
        var calls = new ToolCalls();

        var a = nonce.Counting(Variant.Answering(
            "plain",
            async token => calls.Read(await plain.AskAsync(nonce.Tag(prompt), token)),
            rig.Traffic));
        var b = nonce.Counting(Variant.Answering(
            "Typeshift",
            async token => calls.Read(await run(nonce.Tag(prompt), token)),
            rig.Traffic));

        var name = size == LiveSizes.OneRound
            ? "Tool round trip, 1 round"
            : $"Tool round trips, {ChainToolset.Rounds} rounds";
        report.Add(Report.PairRow(
            size.Id,
            $"{name}, {source.Name}",
            "FICC / toolset",
            await Sampler(size).PairAsync(a, b, ct),
            calls.Note));
    }

    // The stored conversation against the same history the app keeps, seeded afresh for each run
    private async Task HistoryAsync(RigSource source, int entries, CancellationToken ct)
    {
        await using var lease = await source.LeaseAsync();
        var rig = lease.Rig;
        await using var host = rig.Host<SmokeAgent>();
        var plain = rig.Plain(SmokeAgent.Instruction);
        var history = Seeds.Messages(entries);
        var nonce = new PairNonce();
        List<ChatMessage> messages = [];
        var conversation = Guid.Empty;

        var a = nonce.Counting(Variant.Answering(
            "plain",
            token => plain.ConverseAsync(messages, nonce.Tag(Question), token),
            rig.Traffic,
            () =>
            {
                messages = [.. history];
                return Task.CompletedTask;
            }));
        var b = nonce.Counting(Variant.Answering(
            "Typeshift",
            token => host
                .WithConversationId(conversation)
                .RunAsync(nonce.Tag(Question), cancellationToken: token),
            rig.Traffic,
            async () =>
            {
                conversation = Guid.CreateVersion7();
                await Seeds.StoreAsync(rig.Store, conversation, entries, time, ct);
            }));

        var size = LiveSizes.History(entries);
        report.Add(Report.PairRow(
            size.Id,
            $"Stored history of {entries.ToString(CultureInfo.InvariantCulture)} entries, {source.Name}",
            "plain / Typeshift",
            await Sampler(size).PairAsync(a, b, ct)));
    }

    // The summarizing reducer against the compacting agent over the same long history, each run seeded afresh
    private async Task CompactionAsync(RigSource source, CancellationToken ct)
    {
        await using var lease = await source.LeaseAsync();
        var rig = lease.Rig;
        await using var host = rig.Host<LiveCompactingAgent>();
        var plain = rig.Plain(SmokeAgent.Instruction, reducer: PlainReducer.Summarizing);
        var history = Seeds.Messages(LiveSizes.CompactedEntries);
        var nonce = new PairNonce();
        List<ChatMessage> messages = [];
        var conversation = Guid.Empty;

        var a = nonce.Counting(Variant.Answering(
            "plain",
            token => plain.ConverseAsync(messages, nonce.Tag(Question), token),
            rig.Traffic,
            () =>
            {
                messages = [.. history.Select(message => message.Clone())];
                return Task.CompletedTask;
            }));
        var b = nonce.Counting(Variant.Answering(
            "Typeshift",
            token => host
                .WithConversationId(conversation)
                .RunAsync(nonce.Tag(Question), cancellationToken: token),
            rig.Traffic,
            async () =>
            {
                conversation = Guid.CreateVersion7();
                await Seeds.StoreAsync(rig.Store, conversation, LiveSizes.CompactedEntries, time, ct);
            }));

        report.Add(Report.PairRow(
            LiveSizes.Compaction.Id,
            $"Compaction by summary, {source.Name}",
            "SummarizingChatReducer / compacting agent",
            await Sampler(LiveSizes.Compaction).PairAsync(a, b, ct),
            "different algorithms, same job: each summarizes the history in one model call"));
    }

    private async Task SubAgentAsync(RigSource source, CancellationToken ct)
    {
        await using var lease = await source.LeaseAsync(toolArguments: """{"input":"Where is order A-1001?"}""");
        var rig = lease.Rig;
        await using var host = rig.Host<CallerAgent>();
        var plain = rig.Plain(
            Agents.CallerAgent.Instruction,
            [PlainSubAgent.Order(rig.Plain(SmokeAgent.Instruction))]);
        var nonce = new PairNonce();

        var a = nonce.Counting(Variant.Answering(
            "plain",
            token => plain.AskAsync(nonce.Tag(Question), token),
            rig.Traffic));
        var b = nonce.Counting(Variant.Answering(
            "Typeshift",
            token => host.RunAsync(nonce.Tag(Question), cancellationToken: token),
            rig.Traffic));

        report.Add(Report.PairRow(
            LiveSizes.SubAgent.Id,
            $"Sub-agent, {source.Name}",
            "FICC and a second pipeline / UseAgent",
            await Sampler(LiveSizes.SubAgent).PairAsync(a, b, ct)));
    }

    private async Task StructuredAsync(RigSource source, CancellationToken ct)
    {
        await using var lease = await source.LeaseAsync();
        var rig = lease.Rig;
        await using var host = rig.Host<SmokeAgent>();
        var plain = rig.Plain(SmokeAgent.Instruction);
        var nonce = new PairNonce();

        // A loopback answers with the summary it was given, the stand-in of the self-check too; a provider's model
        // writes its own
        var answering = rig.Traffic ?? standIn;

        Task Prepare()
        {
            answering?.Enqueue(LoopbackReply.Answer("""{"orderId":"A-1001","status":"shipped"}"""));
            return Task.CompletedTask;
        }

        var a = nonce.Counting(Variant.Reading(
            "plain",
            async token => (await plain.AskAsync<OrderSummary>(nonce.Tag(Question), token)).Result,
            Outcome,
            rig.Traffic,
            answering is null ? null : Prepare));
        var b = nonce.Counting(Variant.Reading(
            "Typeshift",
            async token => (await host.RunAsync<OrderSummary>(nonce.Tag(Question), token)).Result,
            Outcome,
            rig.Traffic,
            answering is null ? null : Prepare));

        report.Add(Report.PairRow(
            LiveSizes.Structured.Id,
            $"Structured output, {source.Name}",
            "GetResponseAsync<T> / RunAsync<T>",
            await Sampler(LiveSizes.Structured).PairAsync(a, b, ct),
            StructuredScenario.ReflectionNote));
    }

    private static RunOutcome Outcome(OrderSummary result) => new(Answer: $"{result.OrderId}: {result.Status}");

    private Sampler Sampler(LiveSizes.Row size) => new(time, spans, effort(size), tap);
}
