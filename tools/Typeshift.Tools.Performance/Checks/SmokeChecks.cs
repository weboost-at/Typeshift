using Typeshift.Tools.Performance.Budget;
using Typeshift.Tools.Performance.Configuration;
using Typeshift.Tools.Performance.Smoke;

namespace Typeshift.Tools.Performance.Checks;

// The checks of `smoke`: every check of the smoke against the scripted loopback, the runner's retry and its skips, and
// that nothing a row or a failure prints holds a secret or an address
internal sealed partial class SelfCheck
{
    private (string Name, Func<Task> Check)[] SmokeSelfChecks() =>
    [
        (nameof(Given_The_Scripted_Loopback_Every_Smoke_Check_Passes),
            Given_The_Scripted_Loopback_Every_Smoke_Check_Passes),
        (nameof(Given_An_Inconclusive_Check_It_Runs_Once_More_With_The_Blunter_Prompt),
            Given_An_Inconclusive_Check_It_Runs_Once_More_With_The_Blunter_Prompt),
        (nameof(Given_A_Check_That_Does_Not_Retry_An_Inconclusive_Result_Stands),
            Given_A_Check_That_Does_Not_Retry_An_Inconclusive_Result_Stands),
        (nameof(Given_A_Budget_That_Stops_The_Check_Is_Skipped_And_So_Are_The_Next),
            Given_A_Budget_That_Stops_The_Check_Is_Skipped_And_So_Are_The_Next),
        (nameof(Given_A_Check_That_Throws_The_Row_Holds_No_Key_And_No_Host),
            Given_A_Check_That_Throws_The_Row_Holds_No_Key_And_No_Host),
        (nameof(Given_A_Ledger_Write_That_Failed_The_Smoke_Reports_It_And_Exits_Non_Zero),
            Given_A_Ledger_Write_That_Failed_The_Smoke_Reports_It_And_Exits_Non_Zero),
        (nameof(Given_A_Check_Over_Its_Plan_The_Offline_Smoke_Exits_Non_Zero),
            Given_A_Check_Over_Its_Plan_The_Offline_Smoke_Exits_Non_Zero)
    ];

    private async Task Given_The_Scripted_Loopback_Every_Smoke_Check_Passes()
    {
        using var output = new StringWriter();

        var exit = await new SmokeCommand(time).RunOfflineAsync(output: output);

        var printed = output.ToString();
        Expect(exit == 0, $"smoke --offline exited {exit}: {printed}");
        Expect(
            printed.Split('\n').Count(line => line.StartsWith("pass", StringComparison.Ordinal))
                == SmokeCatalog.All.Count,
            $"not every row passed: {printed}");
        Expect(!printed.Contains("://", StringComparison.Ordinal), "the output holds a URL");
        Expect(!printed.Contains("127.0.0.1", StringComparison.Ordinal), "the output holds an address");
    }

    private async Task Given_An_Inconclusive_Check_It_Runs_Once_More_With_The_Blunter_Prompt()
    {
        var blunt = new List<bool>();
        var check = new SmokeCheck("model-dependent", 1, 100, 16, Retries: true, run =>
        {
            blunt.Add(run.Blunt);
            return Task.FromResult(run.Blunt ? SmokeOutcome.Pass("done") : SmokeOutcome.Inconclusive("did not"));
        });

        var (report, _) = await RunSmokeAsync([check]);

        Expect(blunt.SequenceEqual([false, true]), $"the attempts were {string.Join(", ", blunt)}");
        Expect(report.Rows[0].Outcome.Status == SmokeStatus.Pass, "the retry did not decide the row");
        Expect(report.Rows[0].Attempts == 2, $"{report.Rows[0].Attempts} attempts");
    }

    private async Task Given_A_Check_That_Does_Not_Retry_An_Inconclusive_Result_Stands()
    {
        var attempts = 0;
        var check = new SmokeCheck("library-state", 1, 100, 16, Retries: false, _ =>
        {
            attempts++;
            return Task.FromResult(SmokeOutcome.Inconclusive("not for the model to decide"));
        });

        var (report, _) = await RunSmokeAsync([check]);

        Expect(attempts == 1, $"{attempts} attempts");
        Expect(report.Rows[0].Outcome.Status == SmokeStatus.Inconclusive, "the row is not inconclusive");
    }

    private async Task Given_A_Budget_That_Stops_The_Check_Is_Skipped_And_So_Are_The_Next()
    {
        var ask = new Func<SmokeRun, Task<SmokeOutcome>>(async run =>
        {
            await run.Env.Fresh<Agents.SmokeAgent>().RunAsync(SmokeSupport.OneWord, run.Ct);
            return SmokeOutcome.Pass("answered");
        });
        SmokeCheck[] checks = [new("first", 1, 300, 16, false, ask), new("second", 1, 300, 16, false, ask),
            new("third", 1, 300, 16, false, ask)];

        var (report, _) = await RunSmokeAsync(checks, new Caps(Requests: 1));

        Expect(
            report.Rows.Select(row => row.Outcome.Status)
                .SequenceEqual([SmokeStatus.Pass, SmokeStatus.Skipped, SmokeStatus.Skipped]),
            string.Join(", ", report.Rows.Select(row => row.Outcome.Status)));
    }

    private async Task Given_A_Check_That_Throws_The_Row_Holds_No_Key_And_No_Host()
    {
        var target = Target(key: PlantedKey);
        var check = new SmokeCheck("throws", 1, 100, 16, false, _ => throw new InvalidOperationException(
            $"POST {Configured}/chat/completions failed: Authorization: Bearer {PlantedKey} ({Configured.Authority})"));

        var (report, output) = await RunSmokeAsync([check], target: target);

        Expect(report.Rows[0].Outcome.Status == SmokeStatus.Fail, "the row did not fail");
        Expect(!output.Contains(PlantedKey, StringComparison.Ordinal), $"the row holds the key: {output}");
        Expect(!output.Contains(Configured.Host, StringComparison.Ordinal), $"the row holds the host: {output}");
    }

    private async Task Given_A_Ledger_Write_That_Failed_The_Smoke_Reports_It_And_Exits_Non_Zero()
    {
        var account = new BudgetAccount(
            new Caps(),
            LedgerTotals.None,
            _ => throw new IOException($"disk full at {Configured.Authority}"));
        var ask = new Func<SmokeRun, Task<SmokeOutcome>>(async run =>
        {
            await run.Env.Fresh<Agents.SmokeAgent>().RunAsync(SmokeSupport.OneWord, run.Ct);
            return SmokeOutcome.Pass("answered");
        });
        SmokeCheck[] checks = [new("first", 1, 300, 16, false, ask), new("second", 1, 300, 16, false, ask)];
        using var output = new StringWriter();
        using var error = new StringWriter();
        await using var env = await SmokeEnvironment.CreateAsync(time, target: null, account);

        var report = await new SmokeRunner(env, target: null, output).RunAsync(checks, default);
        var exit = SmokeCommand.Finish(report, env, Target(), spend: true, output, error);

        Expect(exit == 1, $"the command exited {exit}");
        Expect(error.ToString().Contains("ledger could not be written", StringComparison.Ordinal), "no report");
        Expect(!error.ToString().Contains(Configured.Host, StringComparison.Ordinal), "the report holds the host");
        Expect(report.Rows[1].Outcome.Status == SmokeStatus.Skipped, "a request went on after the failed write");
    }

    private async Task Given_A_Check_Over_Its_Plan_The_Offline_Smoke_Exits_Non_Zero()
    {
        var check = new SmokeCheck("too-small", 1, 10, 16, false, async run =>
        {
            await run.Env.Fresh<Agents.SmokeAgent>().RunAsync(SmokeSupport.OneWord, run.Ct);
            return SmokeOutcome.Pass("answered");
        });
        using var output = new StringWriter();

        var exit = await new SmokeCommand(time).RunOfflineAsync([check], output);

        Expect(exit == 1, $"the command exited {exit}");
        Expect(output.ToString().Contains("over the plan: too-small", StringComparison.Ordinal), output.ToString());
    }

    // The checks on an environment of the scripted loopback, with the output they print
    private async Task<(SmokeReport Report, string Output)> RunSmokeAsync(
        IReadOnlyList<SmokeCheck> checks,
        Caps? caps = null,
        LiveTarget? target = null)
    {
        using var output = new StringWriter();
        await using var env = await SmokeEnvironment.CreateAsync(
            time,
            target: null,
            new BudgetAccount(caps ?? new Caps(), LedgerTotals.None));

        var report = await new SmokeRunner(env, target, output).RunAsync(checks, default);

        return (report, output.ToString());
    }
}
