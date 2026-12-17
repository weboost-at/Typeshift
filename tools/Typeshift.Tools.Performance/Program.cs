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
    ["measure", "live", "--spend"] =>
        await Spend(() => new LiveMeasureCommand(time).RunAsync(Environment.GetEnvironmentVariable)),
    ["dry-run", "smoke"] => DryRun(Plan.Smoke),
    ["dry-run", "measure", "live"] => DryRun(Plan.MeasureLive),
    _ => Usage()
};

// The plan of a live command from the environment, with the caps and the ledger's balance; it sends nothing, and
// prints neither the endpoint nor the key
static int DryRun(Plan plan)
{
    try
    {
        var target = LiveTarget.Read(Environment.GetEnvironmentVariable);
        var caps = Caps.Read(Environment.GetEnvironmentVariable);
        var ledger = Ledger.Read(
            Environment.GetEnvironmentVariable("TYPESHIFT_LIVE_LEDGER") is { Length: > 0 } path
                ? path
                : Ledger.DefaultPath,
            caps.Prices);
        var before = ledger.Before;
        var version = typeof(ChatProvider).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        Console.WriteLine($"Typeshift {version}, dry-run {plan.Command}: spends nothing");
        Console.WriteLine($"Target: {target.Describe()}");
        Console.WriteLine(plan.Describe(caps.Prices));
        if (plan.Command == "smoke")
            Console.WriteLine(
                $"A check that ends inconclusive runs once more: up to {SmokeCatalog.RetryRequests} more requests.");

        Console.WriteLine($"Caps: {caps.Describe()}");
        Console.WriteLine(FormattableString.Invariant(
            $"Ledger: {ledger.Entries.Count} entries, {before.Requests:N0} requests, {before.InputTokens:N0} input ")
            + FormattableString.Invariant(
                $"and {before.OutputTokens:N0} output tokens, {before.Eur:0.0000} EUR at known prices"));

        return 0;
    }
    catch (ConfigurationException exception)
    {
        return Refused(exception);
    }
}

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
          smoke --spend
              The same checks against the provider of TYPESHIFT_LIVE_*, within the caps and the ledger: it spends
          measure live --spend
              Against the provider of TYPESHIFT_LIVE_*, within the caps and the ledger: the tokens a run adds to its
              first request, a run, a stream and a tool round trip as raw and Typeshift pairs beside the same pairs
              against the loopback, and a seeded conversation with and without compaction: it spends
          dry-run smoke|measure live
              The plan of a live command from TYPESHIFT_LIVE_*: its requests, worst-case tokens and EUR, the caps and
              the ledger's balance; spends nothing and prints neither the endpoint nor the key
        """);

    return 2;
}
