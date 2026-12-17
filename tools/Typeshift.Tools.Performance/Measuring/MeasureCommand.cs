using System.Reflection;
using Typeshift.Tools.Performance.Scenarios;

namespace Typeshift.Tools.Performance.Measuring;

// `measure` and `measure --quick`: every scenario against the loopback, the Markdown table on the console and the JSON
// under artifacts/performance. Any effort fails on a pair whose variants did different things, the full one also on an
// unstable row
internal sealed class MeasureCommand(TimeProvider time)
{
    public async Task<int> RunAsync(Effort effort, string? only = null)
    {
        var version = typeof(ChatProvider).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

        using var spans = new SpanClock();
        var report = new Report(version, effort);
        var context = new ScenarioContext(time, new Sampler(time, spans, effort), report, spans);

        var chosen = only is null ? ScenarioList.All : ScenarioList.Select(only);
        if (chosen.Count == 0)
        {
            Console.Error.WriteLine($"No scenario {only}: the ids are M0 to M12.");
            return 2;
        }

        foreach (var (id, run) in chosen)
        {
            var started = time.GetTimestamp();
            await run(context, CancellationToken.None);
            Console.Error.WriteLine(string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"{id} done in {time.GetElapsedTime(started).TotalSeconds:F1} s"));
        }

        var machine = Report.Machine();
        Console.WriteLine(report.Markdown(machine));

        if (only is null)
        {
            var path = Path.Combine(RepositoryRoot(), "artifacts", "performance", $"measure-{effort.Name}.json");
            report.Write(path, machine, time);
            Console.WriteLine($"Written: {Path.GetRelativePath(RepositoryRoot(), path)}");
        }

        return Verdict(report, effort, Console.Error);
    }

    // A pair whose variants did different things fails any effort; an unstable row fails the full one
    public static int Verdict(Report report, Effort effort, TextWriter error)
    {
        if (report.Diverging.Count > 0)
        {
            error.WriteLine(
                "Plain and Typeshift did different things in "
                + string.Join(", ", report.Diverging.Select(row => $"{row.Id} {row.Name}"))
                + ": the comparison does not hold.");
            return 1;
        }

        if (!report.AnyUnstable || !effort.Strict) return 0;

        error.WriteLine("At least one row is unstable: the machine was busy. Run measure again.");
        return 1;
    }

    public static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Typeshift.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? Directory.GetCurrentDirectory();
    }
}
