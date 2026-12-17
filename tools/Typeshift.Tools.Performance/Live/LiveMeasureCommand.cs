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
using Typeshift.Tools.Performance.Plain;
using Typeshift.Tools.Performance.Scenarios;
using Typeshift.Tools.Performance.Smoke;

namespace Typeshift.Tools.Performance.Live;

// measure live --spend: what only a real provider shows, within the caps and the ledger. L1 reads the input tokens of
// the first request of runs that each offer one more thing; L2 to L4 time a run, a stream and a tool round trip as
// plain and Typeshift pairs, each beside the same pairs against the loopback, which cost nothing; L5 runs a seeded
// conversation with and without compaction. It prints neither the endpoint nor the key
internal sealed class LiveMeasureCommand(TimeProvider time, Effort? pairs = null, TextWriter? output = null)
{
    public const string Command = "measure live";

    // Room for a reasoning model to answer, and under the run's output cap for every request of the plan
    public const int OutputPerRequest = 384;

    private const string Question = ScenarioContext.Prompt;
    private const string ToolPrompt = "Where is my order A-1001? Look it up first.";
    private const int SeededEntries = 16;

    private static readonly TimeSpan WallTime = TimeSpan.FromMinutes(120);

    // One warm-up pair, then ten pairs, or five for the tool round trip
    private static readonly Effort LivePairs = new("live", 1, TimeSpan.Zero, TimeSpan.Zero, 10, 10, 10, Strict: false);

    private readonly Effort _pairs = pairs ?? LivePairs;
    private readonly TextWriter _output = output ?? Console.Out;

    // Measures TYPESHIFT_LIVE_MODEL, or with model 2 TYPESHIFT_LIVE_MODEL_2, and refuses before any request
    // without its prices
    public async Task<int> RunAsync(Func<string, string?> variable, int model = 1)
    {
        var target = LiveTarget.Read(variable).Selected(model);
        var read = Caps.Read(variable).Require(target.Model);
        var caps = read with { OutputPerRequest = Math.Min(read.OutputPerRequest, OutputPerRequest) };
        var ledger = Ledger.Read(
            variable("TYPESHIFT_LIVE_LEDGER") is { Length: > 0 } path ? path : Ledger.DefaultPath,
            caps.Prices);
        var version = Version();

        var account = new BudgetAccount(
            caps,
            ledger.Before,
            totals => ledger.Record(LedgerEntries.Of(Command, target, version, totals, time.GetUtcNow())));
        var factory = new ClientFactory(target);

        _output.WriteLine(
            $"Typeshift {version}, {Command} --spend: {Plan.MeasureLive.Describe(caps.Prices, target.Models)}");
        _output.WriteLine($"Target: {target.Describe()}");

        var completed = await MeasureAsync(target, target.Model, factory, factory.CreateLive(), account, version);

        return Reconciled(factory.LiveSent, account) && completed ? 0 : 1;
    }

    // The self-check's run: a second loopback stands in for the provider, within the same budget and without a
    // ledger, so that every row of the command runs offline. The guard counts the stand-in's requests alone, since the
    // comparison's loopback has a factory of its own. An unreachable stand-in is stopped before the first request
    public async Task<int> RunOfflineAsync(bool unreachable = false)
    {
        var account = new BudgetAccount(new Caps(OutputPerRequest: OutputPerRequest), LedgerTotals.None);
        await using var provider = new LoopbackProvider(time) { DefaultToolArguments = ScenarioContext.OrderArguments };
        await provider.StartAsync();
        var target = new LiveTarget(provider.Endpoint, LiveTarget.OpenAi, "stand-in", null, null, null);
        var factory = new ClientFactory();
        var client = factory.CreateLoopback(provider.Endpoint, LoopbackProvider.DefaultModel);
        if (unreachable) await provider.DisposeAsync();

        var completed = await MeasureAsync(target, target.Model, factory, client, account, Version());

        return Reconciled(factory.Sent, account) && completed ? 0 : 1;
    }

    private async Task<bool> MeasureAsync(
        LiveTarget target,
        string model,
        ClientFactory factory,
        IChatClient client,
        BudgetAccount account,
        string version)
    {
        var tap = new UsageTap(new BudgetChatClient(client, account));
        using var spans = new SpanClock();
        using var wall = new CancellationTokenSource(WallTime, time);
        var report = new Report(version, _pairs);

        var stopped = await RowsAsync(model, factory, tap, spans, report, target, wall.Token);

        _output.WriteLine(report.Markdown(Report.Machine()));
        if (stopped is not null) _output.WriteLine($"Stopped: {stopped}");

        return Finish(account, target) && stopped is null;
    }

    private async Task<string?> RowsAsync(
        string model,
        ClientFactory factory,
        UsageTap tap,
        SpanClock spans,
        Report report,
        LiveTarget? target,
        CancellationToken ct)
    {
        try
        {
            await using var live = await Rig.CreateAsync(new LoopbackProvider(time), (factory, tap));
            await using var loopback = await Rig.CreateAsync(
                new LoopbackProvider(time) { DefaultToolArguments = ScenarioContext.OrderArguments });

            await OverheadAsync(live, tap, ct);
            await CompactionAsync(live, tap, ct);

            var sampler = new Sampler(time, spans, _pairs, tap);
            var tools = new Sampler(time, spans, _pairs.Limited(pairs: 5, warmup: 1), tap);
            foreach (var (rig, where) in new[] { (live, model), (loopback, "loopback") })
            {
                report.Add(Report.PairRow(
                    "L2",
                    $"A run, {where}",
                    "plain / Typeshift",
                    await RunAsync(rig, sampler, ct)));
                report.Add(Report.PairRow(
                    "L3",
                    $"Streaming, {where}",
                    "plain / Typeshift",
                    await StreamAsync(rig, sampler, ct)));
                var calls = new ToolCalls();
                report.Add(Report.PairRow(
                    "L4",
                    $"Tool round trip, {where}",
                    "FICC / toolset",
                    await ToolAsync(rig, tools, calls, ct),
                    calls.Note));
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
        catch (Exception exception)
        {
            // A provider that fails, or a host that cannot be reached, stops the rows; the spend is still printed
            return Redaction.Describe(exception, target);
        }
    }

    // L1: the first request of each run, against the request an app would write by hand for the same instructions
    private async Task OverheadAsync(Rig rig, UsageTap tap, CancellationToken ct)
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

        _output.WriteLine();
        _output.WriteLine("| L1 First request of a run | Input tokens | Added to the request by hand |");
        _output.WriteLine("|---|---|---|");
        foreach (var (what, input) in rows)
            _output.WriteLine(Invariant($"| {what} | {Tokens(input)} | {Tokens(input - hand)} |"));
        _output.WriteLine();
    }

    // L5: the same seeded conversation, once over the compacting agent's maximum and once with an agent that keeps it
    private async Task CompactionAsync(Rig rig, UsageTap tap, CancellationToken ct)
    {
        var compacted = await SeededAsync<SmokeCompactingAgent>(rig, tap, ct);
        var kept = await SeededAsync<SmokeAgent>(rig, tap, ct);

        _output.WriteLine("| L5 Seeded conversation | Requests | Input tokens of each | Output tokens of each |");
        _output.WriteLine("|---|---|---|---|");
        _output.WriteLine(Row("With compaction: the summary call, then the answer", compacted));
        _output.WriteLine(Row("Without compaction", kept));
        _output.WriteLine();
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
        var plain = rig.Plain(SmokeAgent.Instruction);

        return await sampler.PairAsync(
            Variant.Answering("plain", token => plain.AskAsync(Question, token), rig.Traffic),
            Variant.Answering("Typeshift", token => host.RunAsync(Question, cancellationToken: token), rig.Traffic),
            ct);
    }

    private async Task<PairResult> StreamAsync(Rig rig, Sampler sampler, CancellationToken ct)
    {
        await using var host = rig.Host<SmokeAgent>();
        var plain = rig.Plain(SmokeAgent.Instruction);

        return await sampler.PairAsync(
            Variant.Streaming("plain", token => plain.StreamAsync(Question, token), rig.Traffic),
            Variant.Streaming("Typeshift", token => host.RunStreamingAsync(Question, token), rig.Traffic),
            ct);
    }

    private static async Task<PairResult> ToolAsync(Rig rig, Sampler sampler, ToolCalls calls, CancellationToken ct)
    {
        await using var host = rig.Host<LiveToolsAgent>();
        var plain = rig.Plain(SmokeAgent.Instruction, PlainTools.Orders);

        return await sampler.PairAsync(
            Variant.Answering("plain", async token => calls.Read(await plain.AskAsync(ToolPrompt, token)), rig.Traffic),
            Variant.Answering(
                "Typeshift",
                async token => calls.Read(await host.RunAsync(ToolPrompt, cancellationToken: token)),
                rig.Traffic),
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

    // The spend, and the ledger write the budget could not make
    private bool Finish(BudgetAccount account, LiveTarget? target)
    {
        var spent = account.Spent;
        _output.WriteLine(
            Invariant($"Spent: {spent.Requests} requests, {spent.InputTokens:N0} input ")
            + Invariant($"({spent.CachedInputTokens:N0} cached) and {spent.OutputTokens:N0} output tokens, ")
            + Invariant($"{spent.ChargedAtWorstCase} charged at their worst case")
            + (spent.Eur is { } eur ? Invariant($", {eur:0.0000} EUR") : ", prices unknown"));

        if (account.RecordFailure is not { } failure) return true;

        Console.Error.WriteLine(
            "The ledger could not be written, so the spend above is not recorded: "
            + Redaction.Describe(failure, target));

        return false;
    }

    // The requests the guard let through against the ones the budget counted: a client that bypassed the budget
    // would show here
    private bool Reconciled(int sent, BudgetAccount account)
    {
        if (SmokeCommand.Reconciles(sent, account.Sent, account.Cancelled)) return true;

        _output.WriteLine($"the guard let {sent} requests through and the budget counted {account.Sent}");

        return false;
    }

    private static string Version() =>
        typeof(ChatProvider).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";

    private static string Row(string what, IReadOnlyList<UsageDetails?> usages) =>
        $"| {what} | {usages.Count} | {string.Join(", ", usages.Select(usage => Tokens(usage?.InputTokenCount)))} "
        + $"| {string.Join(", ", usages.Select(usage => Tokens(usage?.OutputTokenCount)))} |";

    private static string Tokens(long? count) => count is { } known ? Invariant($"{known:N0}") : "-";

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}

// The runs of L4 whose answer holds a call of a tool: a run the model answered without one timed no round trip, and
// its row says how many did
internal sealed class ToolCalls
{
    private int _runs;
    private int _called;

    public string Note => string.Create(CultureInfo.InvariantCulture, $"{_called} of {_runs} runs called the tool");

    public ChatResponse Read(ChatResponse response)
    {
        Interlocked.Increment(ref _runs);
        if (response.Messages.SelectMany(message => message.Contents).OfType<FunctionCallContent>().Any())
            Interlocked.Increment(ref _called);

        return response;
    }
}
