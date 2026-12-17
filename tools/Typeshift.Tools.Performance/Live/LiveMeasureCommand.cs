using System.Globalization;
using System.Reflection;
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Budget;
using Typeshift.Tools.Performance.Clients;
using Typeshift.Tools.Performance.Configuration;
using Typeshift.Tools.Performance.Guards;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;
using Typeshift.Tools.Performance.Scenarios;
using Typeshift.Tools.Performance.Smoke;

namespace Typeshift.Tools.Performance.Live;

// measure live --spend: what only a real provider shows, within the caps and the ledger. L1 reads the input tokens of
// the first request of runs that each offer one more thing; L2 to L4 time a run, a stream and a tool round trip as
// raw and Typeshift pairs, each beside the same pairs against the loopback, which cost nothing; L5 runs a seeded
// conversation with and without compaction. It prints neither the endpoint nor the key
internal sealed class LiveMeasureCommand(TimeProvider time)
{
    public const string Command = "measure live";

    // Room for a reasoning model to answer, and under the run's output cap for every request of the plan
    public const int OutputPerRequest = 384;

    private const string Question = ScenarioContext.Prompt;
    private const string ToolPrompt = "Where is my order A-1001? Look it up first.";
    private const int SeededEntries = 16;

    private static readonly TimeSpan WallTime = TimeSpan.FromMinutes(15);

    // One warm-up pair, then ten pairs, or five for the tool round trip
    private static readonly Effort Pairs = new("live", 1, TimeSpan.Zero, TimeSpan.Zero, 10, 10, 10, Strict: false);

    public async Task<int> RunAsync(Func<string, string?> variable)
    {
        var target = LiveTarget.Read(variable);
        var read = Caps.Read(variable);
        var caps = read with { OutputPerRequest = Math.Min(read.OutputPerRequest, OutputPerRequest) };
        var ledger = Ledger.Read(
            variable("TYPESHIFT_LIVE_LEDGER") is { Length: > 0 } path ? path : Ledger.DefaultPath,
            caps.Prices);
        var version = typeof(ChatProvider).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";

        var account = new BudgetAccount(
            caps,
            ledger.Before,
            totals => ledger.Record(LedgerEntries.Of(Command, target, version, totals, time.GetUtcNow())));
        var factory = new ClientFactory(target);
        var tap = new UsageTap(new BudgetChatClient(factory.CreateLive(), account));
        using var spans = new SpanClock();
        using var wall = new CancellationTokenSource(WallTime, time);
        var report = new Report(version, Pairs);

        Console.WriteLine($"Typeshift {version}, {Command} --spend: {Plan.MeasureLive.Describe(caps.Prices)}");
        Console.WriteLine($"Target: {target.Describe()}");

        var stopped = await MeasureAsync(target, factory, tap, spans, report, wall.Token);

        Console.WriteLine(report.Markdown(Report.Machine()));
        if (stopped is not null) Console.WriteLine($"Stopped: {stopped}");

        return Finish(account, factory.LiveSent, target, stopped is null);
    }

    private async Task<string?> MeasureAsync(
        LiveTarget target,
        ClientFactory factory,
        UsageTap tap,
        SpanClock spans,
        Report report,
        CancellationToken ct)
    {
        try
        {
            await using var live = await Rig.CreateAsync(new LoopbackProvider(time), (factory, tap));
            await using var loopback = await Rig.CreateAsync(
                new LoopbackProvider(time) { DefaultToolArguments = ScenarioContext.OrderArguments });

            await OverheadAsync(live, tap, ct);
            await CompactionAsync(live, tap, ct);

            var sampler = new Sampler(time, spans, Pairs);
            var tools = new Sampler(time, spans, Pairs.Limited(pairs: 5, warmup: 1));
            foreach (var (rig, where) in new[] { (live, target.Model), (loopback, "loopback") })
            {
                report.Add(Report.PairRow(
                    "L2",
                    $"A run, {where}",
                    "raw / Typeshift",
                    await RunAsync(rig, sampler, ct)));
                report.Add(Report.PairRow(
                    "L3",
                    $"Streaming, {where}",
                    "raw / Typeshift",
                    await StreamAsync(rig, sampler, ct)));
                report.Add(Report.PairRow(
                    "L4",
                    $"Tool round trip, {where}",
                    "FICC / toolset",
                    await ToolAsync(rig, tools, ct)));
            }

            return null;
        }
        catch (BudgetExhaustedException exception)
        {
            return Redaction.Describe(exception, target);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return "the wall time of the invocation ran out";
        }
    }

    // L1: the first request of each run, against the request an app would write by hand for the same instructions
    private static async Task OverheadAsync(Rig rig, UsageTap tap, CancellationToken ct)
    {
        await rig.Client.GetResponseAsync(
            [new ChatMessage(ChatRole.System, SmokeAgent.Instruction), new ChatMessage(ChatRole.User, Question)],
            cancellationToken: ct);
        var hand = First(tap);

        var rows = new List<(string What, long? Input)>
        {
            ("The request written by hand: the instructions and the question", hand),
            ("An agent with the same instructions", await FirstAsync<SmokeAgent>(rig, tap, ct)),
            ("The same with a toolset of three tools", await FirstAsync<LiveToolsAgent>(rig, tap, ct)),
            ("The same with `UseQuestions()`", await FirstAsync<LiveQuestionsAgent>(rig, tap, ct)),
            ("The same with a sub-agent", await FirstAsync<LiveCallerAgent>(rig, tap, ct))
        };

        await using (var host = rig.Host<SmokeAgent>())
            await host
                .WithConversationId(Guid.CreateVersion7())
                .RunAsync<OrderSummary>(Question, cancellationToken: ct);
        rows.Add(("An agent without tools, with structured output", First(tap)));

        Console.WriteLine();
        Console.WriteLine("| L1 First request of a run | Input tokens | Added to the request by hand |");
        Console.WriteLine("|---|---|---|");
        foreach (var (what, input) in rows)
            Console.WriteLine(Invariant($"| {what} | {Tokens(input)} | {Tokens(input - hand)} |"));
        Console.WriteLine();
    }

    // L5: the same seeded conversation, once over the compacting agent's maximum and once with an agent that keeps it
    private async Task CompactionAsync(Rig rig, UsageTap tap, CancellationToken ct)
    {
        var compacted = await SeededAsync<SmokeCompactingAgent>(rig, tap, ct);
        var kept = await SeededAsync<SmokeAgent>(rig, tap, ct);

        Console.WriteLine("| L5 Seeded conversation | Requests | Input tokens of each | Output tokens of each |");
        Console.WriteLine("|---|---|---|---|");
        Console.WriteLine(Row("With compaction: the summary call, then the answer", compacted));
        Console.WriteLine(Row("Without compaction", kept));
        Console.WriteLine();
    }

    private async Task<IReadOnlyList<UsageDetails?>> SeededAsync<TAgent>(
        Rig rig,
        UsageTap tap,
        CancellationToken ct)
        where TAgent : Agent
    {
        var id = Guid.CreateVersion7();
        await Seeds.StoreAsync(rig.Store, id, SeededEntries, time, ct);
        await using var host = rig.Host<TAgent>();

        await host.WithConversationId(id).RunAsync(Question, cancellationToken: ct);

        return tap.Take();
    }

    private static async Task<PairResult> RunAsync(Rig rig, Sampler sampler, CancellationToken ct)
    {
        await using var host = rig.Host<SmokeAgent>();
        var raw = await rig.RawAsync(host);

        return await sampler.PairAsync(
            Variant.Of("raw", token => raw.AskAsync(Question, token)),
            Variant.Of("Typeshift", token => host.RunAsync(Question, cancellationToken: token)),
            ct);
    }

    private async Task<PairResult> StreamAsync(Rig rig, Sampler sampler, CancellationToken ct)
    {
        await using var host = rig.Host<SmokeAgent>();
        var raw = await rig.RawAsync(host);

        return await sampler.PairAsync(
            new Variant("raw", token => StreamingScenario.FirstAsync(raw.StreamAsync(Question, token), time)),
            new Variant(
                "Typeshift",
                token => StreamingScenario.FirstAsync(host.RunStreamingAsync(Question, token), time)),
            ct);
    }

    private static async Task<PairResult> ToolAsync(Rig rig, Sampler sampler, CancellationToken ct)
    {
        await using var host = rig.Host<LiveToolsAgent>();
        var raw = await rig.RawAsync(host);

        return await sampler.PairAsync(
            Variant.Of("raw", token => raw.AskAsync(ToolPrompt, token)),
            Variant.Of("Typeshift", token => host.RunAsync(ToolPrompt, cancellationToken: token)),
            ct);
    }

    private static async Task<long?> FirstAsync<TAgent>(Rig rig, UsageTap tap, CancellationToken ct)
        where TAgent : Agent
    {
        // On a conversation, since a run without one is not offered ask_user: it has nowhere to keep the question
        await using var host = rig.Host<TAgent>();
        await host.WithConversationId(Guid.CreateVersion7()).RunAsync(Question, cancellationToken: ct);

        return First(tap);
    }

    private static long? First(UsageTap tap) => tap.Take().FirstOrDefault()?.InputTokenCount;

    // The spend, the guard's count against the budget's, and the ledger write the budget could not make
    private static int Finish(BudgetAccount account, int sent, LiveTarget target, bool completed)
    {
        var spent = account.Spent;
        Console.WriteLine(
            Invariant($"Spent: {spent.Requests} requests, {spent.InputTokens:N0} input ")
            + Invariant($"({spent.CachedInputTokens:N0} cached) and {spent.OutputTokens:N0} output tokens, ")
            + Invariant($"{spent.ChargedAtWorstCase} charged at their worst case")
            + (spent.Eur is { } eur ? Invariant($", {eur:0.0000} EUR") : ", prices unknown"));

        var reconciled = SmokeCommand.Reconciles(sent, account.Sent, account.Cancelled);
        if (!reconciled)
            Console.WriteLine($"the guard let {sent} requests through and the budget counted {account.Sent}");

        if (account.RecordFailure is { } failure)
        {
            Console.Error.WriteLine(
                "The ledger could not be written, so the spend above is not recorded: "
                + Redaction.Describe(failure, target));

            return 1;
        }

        return completed && reconciled ? 0 : 1;
    }

    private static string Row(string what, IReadOnlyList<UsageDetails?> usages) =>
        $"| {what} | {usages.Count} | {string.Join(", ", usages.Select(usage => Tokens(usage?.InputTokenCount)))} "
        + $"| {string.Join(", ", usages.Select(usage => Tokens(usage?.OutputTokenCount)))} |";

    private static string Tokens(long? count) => count is { } known ? Invariant($"{known:N0}") : "-";

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
