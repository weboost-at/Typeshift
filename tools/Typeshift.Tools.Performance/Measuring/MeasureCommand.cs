using System.Reflection;
using Typeshift.Tools.Performance.Scenarios;

namespace Typeshift.Tools.Performance.Measuring;

// `measure` and `measure --quick`: every scenario against the loopback, the Markdown table on the console and the JSON
// under artifacts/performance. The full effort fails on an unstable row, the quick one only on an error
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
            Console.Error.WriteLine($"No scenario {only}: the ids are M0 to M11.");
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

        if (!report.AnyUnstable || !effort.Strict) return 0;

        Console.Error.WriteLine("At least one row is unstable: the machine was busy. Run measure again.");
        return 1;
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Typeshift.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? Directory.GetCurrentDirectory();
    }
}
