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

// measure live --spend: what only a real provider shows, within the caps and the ledger. The rows of the offline
// measure that a provider can answer (M1, M3, M4, M5, M6, M7 and M12, at the sizes of LiveSizes) run as plain and
// Typeshift pairs, each beside the same pair against the loopback, which costs nothing, and T1 reads the input tokens
// of the first request of each shape. It prints neither the endpoint nor the key
internal sealed class LiveMeasureCommand(TimeProvider time, Effort? pairs = null, TextWriter? output = null)
{
    public const string Command = "measure live";

    // Room for a reasoning model to answer, and the run's output cap for every request of the plan
    public const int OutputPerRequest = 512;

    // What the stand-in's tool calls carry, for the order tools and for the sub-agent's tool alike
    private const string StandInArguments = """{"orderId":"A-1001","input":"Where is order A-1001?"}""";

    private static readonly TimeSpan WallTime = TimeSpan.FromMinutes(120);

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

        var completed = await MeasureAsync(
            target,
            target.Model,
            factory,
            factory.CreateLive(),
            account,
            version,
            caps.Prices?.For(target.Model));

        return Reconciled(factory.LiveSent, account) && completed ? 0 : 1;
    }

    // The self-check's run: a second loopback stands in for the provider, within the same budget and without a
    // ledger, so that every row of the command runs offline. The guard counts the stand-in's requests alone, since the
    // comparison's loopback has a factory of its own. An unreachable stand-in is stopped before the first request
    public async Task<int> RunOfflineAsync(bool unreachable = false)
    {
        var account = new BudgetAccount(new Caps(OutputPerRequest: OutputPerRequest), LedgerTotals.None);
        await using var provider = new LoopbackProvider(time) { DefaultToolArguments = StandInArguments };
        await provider.StartAsync();
        var target = new LiveTarget(provider.Endpoint, LiveTarget.OpenAi, "stand-in", null, null, null);
        var factory = new ClientFactory();
        var client = factory.CreateLoopback(provider.Endpoint, LoopbackProvider.DefaultModel);
        if (unreachable) await provider.DisposeAsync();

        var completed = await MeasureAsync(
            target,
            target.Model,
            factory,
            client,
            account,
            Version(),
            standIn: provider);

        return Reconciled(factory.Sent, account) && completed ? 0 : 1;
    }

    private async Task<bool> MeasureAsync(
        LiveTarget target,
        string model,
        ClientFactory factory,
        IChatClient client,
        BudgetAccount account,
        string version,
        Prices? prices = null,
        LoopbackProvider? standIn = null)
    {
        var tap = new UsageTap(new BudgetChatClient(client, account));
        using var spans = new SpanClock();
        using var wall = new CancellationTokenSource(WallTime, time);
        var report = new Report(version, pairs ?? Effort.Quick with { Name = "live" });

        var stopped = await RowsAsync(model, factory, tap, spans, report, target, standIn, wall.Token);

        _output.WriteLine(report.LiveMarkdown(Report.Machine(), prices));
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
        LoopbackProvider? standIn,
        CancellationToken ct)
    {
        try
        {
            await using var live = await Rig.CreateAsync(new LoopbackProvider(time), (factory, tap));
            var rows = new LiveRows(time, spans, tap, report, size => pairs ?? size.Effort, standIn);

            await new TokenTable(tap, _output).RunAsync(live, ct);
            await rows.RunAsync(new RigSource(model, time, live), ct);
            await rows.RunAsync(new RigSource("loopback", time, null), ct);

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

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
