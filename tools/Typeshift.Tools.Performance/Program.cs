using System.Reflection;
using Typeshift;
using Typeshift.Tools.Performance.Budget;
using Typeshift.Tools.Performance.Checks;
using Typeshift.Tools.Performance.Configuration;
using Typeshift.Tools.Performance.Live;
using Typeshift.Tools.Performance.Measuring;
using Typeshift.Tools.Performance.Smoke;

// The tool's one clock: it paces the loopback, bounds a live invocation and dates the ledger, which a fake clock
// cannot do, and every type takes it from here
#pragma warning disable RS0030
var time = TimeProvider.System;
#pragma warning restore RS0030

return args switch
{
    ["check"] => await new SelfCheck(time).RunAsync(),
    ["measure"] => await new MeasureCommand(time).RunAsync(Effort.Full),
    ["measure", "--quick"] => await new MeasureCommand(time).RunAsync(Effort.Quick),
    ["measure", ['M', ..] id] => await new MeasureCommand(time).RunAsync(Effort.Full, id),
    ["smoke", "--offline"] => await new SmokeCommand(time).RunOfflineAsync(),
    ["smoke", "--spend"] => await Spend(() => new SmokeCommand(time).RunSpendAsync(Environment.GetEnvironmentVariable)),
    ["smoke", "--spend", "--check", var check] =>
        await Spend(() => new SmokeCommand(time).RunSpendAsync(Environment.GetEnvironmentVariable, check)),
    ["measure", "live", "--spend"] =>
        await Spend(() => new LiveMeasureCommand(time).RunAsync(Environment.GetEnvironmentVariable)),
    ["measure", "live", "--spend", "--model", "2"] =>
        await Spend(() => new LiveMeasureCommand(time).RunAsync(Environment.GetEnvironmentVariable, model: 2)),
    ["measure", "live", "--spend", "--row", var row] =>
        await Spend(() => new LiveMeasureCommand(time).RunAsync(Environment.GetEnvironmentVariable, row: row)),
    ["measure", "live", "--spend", "--model", "2", "--row", var row] =>
        await Spend(() => new LiveMeasureCommand(time).RunAsync(Environment.GetEnvironmentVariable, 2, row)),
    ["dry-run", "smoke"] => DryRun(Plan.Smoke),
    ["dry-run", "smoke", "--check", var check] => DryRunCheck(check),
    ["dry-run", "measure", "live"] => DryRun(Plan.MeasureLive),
    ["dry-run", "measure", "live", "--model", "2"] => DryRun(Plan.MeasureLive, model: 2),
    ["dry-run", "measure", "live", "--row", var row] => DryRunRow(row),
    ["dry-run", "measure", "live", "--model", "2", "--row", var row] => DryRunRow(row, model: 2),
    _ => Usage()
};

static int DryRun(Plan plan, int model = 1)
{
    try
    {
        return DryRunCommand.Run(
            plan,
            model,
            Environment.GetEnvironmentVariable,
            Console.Out,
            Console.Error);
    }
    catch (ConfigurationException exception)
    {
        return Refused(exception);
    }
}

static int DryRunRow(string row, int model = 1) =>
    Plan.MeasureLiveRow(row) is { } plan
        ? DryRun(plan, model)
        : Refused(new ConfigurationException($"measure live runs no row {row}."));

static int DryRunCheck(string check) =>
    SmokeCatalog.Only(check) is { } checks
        ? DryRun(SmokeCatalog.PlanOf(checks, $"smoke {check}"))
        : Refused(new ConfigurationException($"The smoke holds no check {check}."));

// Spends within the caps, so a configuration that is missing or wrong refuses before any request
static async Task<int> Spend(Func<Task<int>> command)
{
    try
    {
        return await command();
    }
    catch (ConfigurationException exception)
    {
        return Refused(exception);
    }
}

static int Refused(ConfigurationException exception)
{
    Console.Error.WriteLine(exception.Message);
    Console.Error.WriteLine();
    Console.Error.WriteLine("Variables:");
    foreach (var (name, meaning) in LiveTarget.Variables)
        Console.Error.WriteLine($"  {name}: {meaning}");

    return 2;
}

static int Usage()
{
    Console.Error.WriteLine(
        """
        Usage: dotnet run --project tools/Typeshift.Tools.Performance -c Release -- <command>

          check
              The tool's own guards, budget, ledger and loopback provider, offline
          measure [--quick | <id>]
              M0 to M12 against the loopback provider: the table on the console and the JSON under
              artifacts/performance. --quick takes fewer runs and fails only on an error; an id such as M1 runs that
              scenario alone and writes no file (M2 is part of M1); an unknown id exits 2
          smoke --offline
              The smoke's checks against the scripted loopback provider: every row must pass
          smoke --spend [--check <name>]
              The same checks against the provider of TYPESHIFT_LIVE_*, within the caps and the ledger: it spends,
              and needs the prices of both models. --check with a name such as cancellation runs that check alone,
              within its own plan
          measure live --spend [--model 2] [--row <id>]
              Against the provider of TYPESHIFT_LIVE_*, within the caps and the ledger: the tokens a run adds to its
              first request, a run, a stream and a tool round trip as plain and Typeshift pairs beside the same pairs
              against the loopback, and a seeded conversation with and without compaction: it spends, on
              TYPESHIFT_LIVE_MODEL or with --model 2 on TYPESHIFT_LIVE_MODEL_2, and needs that model's prices.
              --row with an id such as M12 runs that id's rows alone, without the tokens of the first requests,
              within the plan of those rows
          dry-run smoke [--check <name>] | measure live [--model 2] [--row <id>]
              The plan of a live command from TYPESHIFT_LIVE_*: its requests, worst-case tokens and EUR per model, the
              caps and the ledger's balance; exits 1 when the worst case passes a EUR cap; spends nothing and prints
              neither the endpoint nor the key
        """);

    return 2;
}
