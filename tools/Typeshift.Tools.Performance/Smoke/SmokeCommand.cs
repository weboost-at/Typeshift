using System.Globalization;
using System.Reflection;
using Typeshift.Tools.Performance.Budget;
using Typeshift.Tools.Performance.Configuration;
using Typeshift.Tools.Performance.Guards;

namespace Typeshift.Tools.Performance.Smoke;

// smoke --offline: every check against the scripted loopback, which must pass them all. smoke --spend: the same checks
// against the configured provider, within the caps and the ledger, which the budget enforces on every request. Neither
// prints the endpoint or the key, and a ledger write that failed is reported at the end and fails the command
internal sealed class SmokeCommand(TimeProvider time)
{
    private static readonly TimeSpan WallTime = TimeSpan.FromMinutes(15);

    public async Task<int> RunOfflineAsync(
        IReadOnlyList<SmokeCheck>? checks = null,
        TextWriter? output = null,
        Caps? caps = null)
    {
        output ??= Console.Out;
        var account = new BudgetAccount(caps ?? new Caps(), LedgerTotals.None);
        await using var env = await SmokeEnvironment.CreateAsync(time, target: null, account);

        var report = await new SmokeRunner(env, target: null, output).RunAsync(checks ?? SmokeCatalog.All, default);

        return Finish(report, env, target: null, spend: false, output, Console.Error);
    }

    // With a check's name, that check alone, within its own plan
    public async Task<int> RunSpendAsync(Func<string, string?> variable, string? only = null)
    {
        var (checks, command) = only is null
            ? (SmokeCatalog.All, "smoke")
            : (SmokeCatalog.Only(only) ?? throw new ConfigurationException($"The smoke holds no check {only}."),
                $"smoke {only}");
        var target = LiveTarget.Read(variable);
        var caps = Caps.Read(variable).Require(target.Models);
        var ledger = Ledger.Read(
            variable("TYPESHIFT_LIVE_LEDGER") is { Length: > 0 } path ? path : Ledger.DefaultPath,
            caps.Prices);
        if (SmokeCatalog.WorstCaseOf(checks, command).Refusal(caps, target.Models, ledger.Before) is { } refusal)
            throw new ConfigurationException($"The plan cannot run: {refusal}.");

        var version = typeof(ChatProvider).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";

        var account = new BudgetAccount(
            caps,
            ledger.Before,
            totals => ledger.Record(LedgerEntries.Of(command, target, version, totals, time.GetUtcNow())));
        await using var env = await SmokeEnvironment.CreateAsync(time, target, account);
        using var wall = new CancellationTokenSource(WallTime, time);

        var plan = SmokeCatalog.PlanOf(checks, command);
        Console.WriteLine($"Typeshift {version}, {command} --spend: {plan.Describe(caps.Prices, target.Models)}");
        Console.WriteLine($"Target: {target.Describe()}");

        var report = await new SmokeRunner(env, target, Console.Out).RunAsync(checks, wall.Token);

        return Finish(report, env, target, spend: true, Console.Out, Console.Error);
    }

    // The end of a run: what the plan did not cover, the guard's count against the budget's, the spend, and the ledger
    // write the budget could not make. Offline every row must pass; spending, a failed check, no check passed, the wall
    // time ran out, a mismatch of the counts or a ledger that could not be written fail the command
    public static int Finish(
        SmokeReport report,
        SmokeEnvironment env,
        LiveTarget? target,
        bool spend,
        TextWriter output,
        TextWriter error)
    {
        var mismatch = Reconcile(env, output);
        foreach (var overrun in report.Overruns) output.WriteLine($"over the plan: {overrun}");

        var spent = env.Account.Spent;
        if (spend)
            output.WriteLine(
                FormattableString.Invariant(
                    $"Spent: {spent.Requests} requests, {spent.InputTokens:N0} input and {spent.OutputTokens:N0} ")
                + FormattableString.Invariant($"output tokens, {spent.ChargedAtWorstCase} charged at their worst case")
                + (spent.Eur is { } eur
                    ? string.Create(CultureInfo.InvariantCulture, $", {eur:0.0000} EUR")
                    : ", prices unknown"));

        output.WriteLine($"smoke {(spend ? "--spend" : "--offline")}: {Summary(report)}");

        if (env.Account.RecordFailure is { } failure)
        {
            error.WriteLine(
                "The ledger could not be written, so the spend above is not recorded: "
                + Redaction.Describe(failure, target));

            return 1;
        }

        // Spending, a run where nothing passed or the wall time cut checks short shows nothing about the library
        var passed = spend
            ? report.Count(SmokeStatus.Fail) == 0 && report.Count(SmokeStatus.Pass) > 0 && !report.OutOfTime
            : report.AllPass && report.Overruns.Count == 0;

        return passed && !mismatch ? 0 : 1;
    }

    // The requests the guard let through to the target against the ones the budget counted: a client that bypassed the
    // budget would show here. A request cancelled after its slot and before the guard, as a short timeout can, is
    // counted by the budget alone
    public static bool Reconciles(int sent, int counted, int cancelled) => sent == counted - cancelled;

    private static bool Reconcile(SmokeEnvironment env, TextWriter output)
    {
        var sent = env.LiveSent;
        var counted = env.Account.Sent;
        if (Reconciles(sent, counted, env.Account.Cancelled)) return false;

        output.WriteLine($"the guard let {sent} requests through and the budget counted {counted}");

        return true;
    }

    private static string Summary(SmokeReport report) =>
        string.Join(
            ", ",
            Enum.GetValues<SmokeStatus>()
                .Where(status => report.Count(status) > 0)
                .Select(status => $"{report.Count(status)} {status.ToString().ToLowerInvariant()}"));
}
