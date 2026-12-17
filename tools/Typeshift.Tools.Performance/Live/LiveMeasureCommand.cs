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
// Typeshift pairs, each beside the same pair against the loopback, which costs nothing and runs first, and T1 reads the
// input tokens of the first request of each shape. It refuses before its first request unless the plan fits the caps,
// and a row that would pass its planned requests by more than half fails, like a row the provider fails, while the
// next row goes on. With a row's id it runs that id's rows alone, without T1, within that plan. A row's failure names
// the side that failed. It prints neither the endpoint nor the key
internal sealed class LiveMeasureCommand(TimeProvider time, Effort? pairs = null, TextWriter? output = null)
{
    public const string Command = "measure live";

    // Room for a reasoning model to answer, and the run's output cap for every request of the plan
    public const int OutputPerRequest = 512;

    // What the stand-in's tool calls carry, for the order tools and for the sub-agent's tool alike
    public const string StandInArguments = """{"orderId":"A-1001","input":"Where is order A-1001?"}""";

    private static readonly TimeSpan WallTime = TimeSpan.FromMinutes(120);

    private readonly TextWriter _output = output ?? Console.Out;

    // Measures TYPESHIFT_LIVE_MODEL, or with model 2 TYPESHIFT_LIVE_MODEL_2, and refuses before any request
    // without its prices, with a row it does not run, or with a plan that passes a cap
    public async Task<int> RunAsync(Func<string, string?> variable, int model = 1, string? row = null)
    {
        var plan = row is null
            ? Plan.MeasureLive
            : Plan.MeasureLiveRow(row) ?? throw new ConfigurationException($"measure live runs no row {row}.");
        var target = LiveTarget.Read(variable).Selected(model);
        var read = Caps.Read(variable).Require(target.Model);
        var caps = read with { OutputPerRequest = Math.Min(read.OutputPerRequest, OutputPerRequest) };
        var ledger = Ledger.Read(
            variable("TYPESHIFT_LIVE_LEDGER") is { Length: > 0 } path ? path : Ledger.DefaultPath,
            caps.Prices);
        var version = Version();
        if (plan.Refusal(caps, [target.Model], ledger.Before) is { } refusal)
            throw new ConfigurationException($"The plan cannot run: {refusal}.");

        var account = new BudgetAccount(
            caps,
            ledger.Before,
            totals => ledger.Record(LedgerEntries.Of(plan.Command, target, version, totals, time.GetUtcNow())));
        var factory = new ClientFactory(target);

        _output.WriteLine(
            $"Typeshift {version}, {plan.Command} --spend: {plan.Describe(caps.Prices, target.Models)}");
        _output.WriteLine($"Target: {target.Describe()}");

        var completed = await MeasureAsync(
            target,
            target.Model,
            factory,
            factory.CreateLive(),
            account,
            version,
            caps.Prices?.For(target.Model),
            row: row);

        return Reconciled(factory.LiveSent, account) && completed ? 0 : 1;
    }

    // The self-check's run: a second loopback stands in for the provider, within the same budget and without a
    // ledger, so that every row of the command runs offline. The guard counts the stand-in's requests alone, since the
    // comparison's loopback has a factory of its own. An unreachable stand-in is stopped before the first request, and
    // one that calls tools for more rounds than a model would makes the rows with tools pass their plan
    public async Task<int> RunOfflineAsync(bool unreachable = false, int toolRounds = 1, string? row = null)
    {
        var account = new BudgetAccount(new Caps(OutputPerRequest: OutputPerRequest), LedgerTotals.None);
        await using var provider = new LoopbackProvider(time)
        {
            DefaultToolArguments = StandInArguments,
            ToolRounds = toolRounds
        };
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
            standIn: provider,
            row: row);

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
        LoopbackProvider? standIn = null,
        string? row = null)
    {
        var limit = new RowLimit(new BudgetChatClient(client, account));
        var tap = new UsageTap(limit);
        using var spans = new SpanClock();
        using var wall = new CancellationTokenSource(WallTime, time);
        var report = new Report(version, pairs ?? Effort.Quick with { Name = "live" });
        var failed = 0;

        // Written when the row fails, so a later stop keeps it
        void OnFailed(string name, Exception exception)
        {
            failed++;
            _output.WriteLine(Failed(name, exception, target));
        }

        var rows = new LiveRows(
            time,
            spans,
            tap,
            report,
            size => pairs ?? size.Effort,
            limit,
            OnFailed,
            standIn,
            row);
        var stopped = await RowsAsync(model, factory, tap, rows, target, shapes: row is null, wall.Token);

        _output.WriteLine(report.LiveMarkdown(Report.Machine(), prices));
        if (stopped is not null) _output.WriteLine($"Stopped: {stopped}");

        return Finish(account, target) && stopped is null && failed == 0;
    }

    private async Task<string?> RowsAsync(
        string model,
        ClientFactory factory,
        UsageTap tap,
        LiveRows rows,
        LiveTarget? target,
        bool shapes,
        CancellationToken ct)
    {
        try
        {
            await rows.RunAsync(new RigSource("loopback", time, null), ct);

            await using var live = await Rig.CreateAsync(new LoopbackProvider(time), (factory, tap));
            if (shapes)
            {
                await rows.GuardedAsync(
                    "T1",
                    LiveSizes.ShapeRequests,
                    () => new TokenTable(tap, _output).RunAsync(live, ct),
                    ct);
            }

            await rows.RunAsync(new RigSource(model, time, live), ct);

            return null;
        }
        catch (Exception) when (ct.IsCancellationRequested)
        {
            return "the wall time of the invocation ran out";
        }
        catch (Exception exception)
        {
            // The budget refused a request: the spend is still printed
            return Redaction.Describe(exception, target);
        }
    }

    // A row's failure, with the side that failed when one side of a pair did
    public static string Failed(string row, Exception exception, LiveTarget? target) =>
        exception is SideFailedException { InnerException: { } inner } side
            ? $"Failed: {row}: the {side.Side} side: {Redaction.Describe(inner, target)}"
            : $"Failed: {row}: {Redaction.Describe(exception, target)}";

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
