using System.Globalization;
using System.Reflection;
using Typeshift.Tools.Performance.Configuration;
using Typeshift.Tools.Performance.Smoke;

namespace Typeshift.Tools.Performance.Budget;

// The plan of a live command from the environment, with the caps, the prices and the ledger's balance. It sends
// nothing and prints neither the endpoint nor the key. A plan whose worst case passes the run's EUR cap, or what the
// ledger has left, fails, so that the invocation it plans is never started
internal static class DryRunCommand
{
    public static int Run(Plan plan, int model, Func<string, string?> variable, TextWriter output, TextWriter error)
    {
        var read = LiveTarget.Read(variable);
        var target = plan.Command == Plan.Smoke.Command ? read : read.Selected(model);
        var caps = Caps.Read(variable).Require(target.Models);
        var ledger = Ledger.Read(
            variable("TYPESHIFT_LIVE_LEDGER") is { Length: > 0 } path ? path : Ledger.DefaultPath,
            caps.Prices);
        var before = ledger.Before;
        var version = typeof(ChatProvider).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        output.WriteLine($"Typeshift {version}, dry-run {plan.Command}: spends nothing");
        output.WriteLine($"Target: {target.Describe()}");
        output.WriteLine(plan.Describe(caps.Prices, target.Models));
        if (plan.Command == Plan.Smoke.Command)
        {
            output.WriteLine(
                $"A check that ends inconclusive runs once more: up to {SmokeCatalog.RetryRequests} more requests.");
        }

        output.WriteLine($"Caps: {caps.Describe()}");
        output.WriteLine(Invariant(
            $"Ledger: {ledger.Entries.Count} entries, {before.Requests:N0} requests, {before.InputTokens:N0} input ")
            + Invariant($"and {before.OutputTokens:N0} output tokens, {before.Eur:0.0000} EUR at known prices"));

        var worstPlan = plan.Command == Plan.Smoke.Command ? SmokeCatalog.WorstCase : plan;
        var worst = target.Models.Select(each => worstPlan.Eur(caps.Prices, each)).Max();
        var left = caps.BudgetEur - before.Eur;
        var refusal = worst switch
        {
            null => null,
            _ when worst > caps.RunEur =>
                Invariant($"{worst:0.0000} EUR at worst passes the run cap of {caps.RunEur:0.00} EUR"),
            _ when worst > left =>
                Invariant($"{worst:0.0000} EUR at worst passes the {Math.Max(0, left):0.0000} EUR the ledger has left"),
            _ => null
        };

        if (refusal is null) return 0;

        error.WriteLine($"The plan cannot run: {refusal}.");
        return 1;
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
