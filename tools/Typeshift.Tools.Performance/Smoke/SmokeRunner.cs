using Typeshift.Tools.Performance.Budget;
using Typeshift.Tools.Performance.Configuration;
using Typeshift.Tools.Performance.Guards;

namespace Typeshift.Tools.Performance.Smoke;

internal sealed record SmokeRow(string Name, SmokeOutcome Outcome, int Attempts);

internal sealed record SmokeReport(IReadOnlyList<SmokeRow> Rows, IReadOnlyList<string> Overruns, bool OutOfTime = false)
{
    public int Count(SmokeStatus status) => Rows.Count(row => row.Outcome.Status == status);

    public bool AllPass => Rows.All(row => row.Outcome.Status == SmokeStatus.Pass);
}

// Runs the checks in order, one row each, on a scope of evidence of its own. A check that ends inconclusive and says
// the model decides it runs once more with the blunter prompt; one the budget refuses is skipped, and so is every one
// after it. Every text printed about an exception passes through the redaction with the target, when there is one
internal sealed class SmokeRunner(SmokeEnvironment env, LiveTarget? target, TextWriter output)
{
    public async Task<SmokeReport> RunAsync(IReadOnlyList<SmokeCheck> checks, CancellationToken ct)
    {
        var rows = new List<SmokeRow>();
        var overruns = new List<string>();

        foreach (var check in checks)
        {
            var (outcome, attempts) = await RunOneAsync(check, overruns, ct);
            rows.Add(new SmokeRow(check.Name, outcome, attempts));
            output.WriteLine(Row(check.Name, outcome, attempts));
        }

        return new SmokeReport(rows, overruns, ct.IsCancellationRequested);
    }

    private async Task<(SmokeOutcome Outcome, int Attempts)> RunOneAsync(
        SmokeCheck check,
        List<string> overruns,
        CancellationToken ct)
    {
        if (env.Account.RecordFailure is not null)
            return (SmokeOutcome.Skipped("the ledger could not be written, so nothing more is spent"), 0);

        var outcome = SmokeOutcome.Skipped("not run");
        var attempts = 0;

        while (attempts < (check.Retries ? 2 : 1))
        {
            attempts++;
            outcome = await AttemptAsync(check, blunt: attempts == 2, overruns, ct);
            if (outcome.Status != SmokeStatus.Inconclusive) break;
        }

        return (outcome, attempts);
    }

    private async Task<SmokeOutcome> AttemptAsync(
        SmokeCheck check,
        bool blunt,
        List<string> overruns,
        CancellationToken ct)
    {
        env.BeginCheck(check.OutputPerRequest);
        using var scope = env.Evidence.Begin();

        try
        {
            return await check.Run(new SmokeRun(env, scope, blunt, ct));
        }
        catch (BudgetExhaustedException)
        {
            return SmokeOutcome.Skipped("the budget stops here");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return SmokeOutcome.Skipped("the wall time of the invocation ran out");
        }
        catch (Exception exception)
        {
            return SmokeOutcome.Fail(Redaction.Describe(exception, target));
        }
        finally
        {
            var (requests, input, outputTokens) = env.EndCheck();
            if (requests > check.Requests || input > check.InputTokens || outputTokens > check.OutputTokens)
                overruns.Add(
                    FormattableString.Invariant(
                        $"{check.Name}: {requests} requests, {input:N0} input and {outputTokens:N0} output tokens ")
                    + FormattableString.Invariant(
                        $"against the plan's {check.Requests}, {check.InputTokens:N0} and {check.OutputTokens:N0}"));
        }
    }

    private static string Row(string name, SmokeOutcome outcome, int attempts) =>
        $"{outcome.Status.ToString().ToLowerInvariant(),-13}{name,-27}{outcome.Evidence}"
        + (attempts > 1 ? " (after a retry with the blunter prompt)" : "");
}
