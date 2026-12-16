using System.Diagnostics;
using System.Globalization;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Scenarios;

// M9: many runs at once against a loopback that holds each answer for 200 ms, raw against Typeshift at each level.
// Each of c workers makes its runs one after the other, so c runs are always in flight. A level reports its
// throughput against the ideal c / 200 ms and the CPU it used of the machine's cores, so a level the four cores or
// the server's own limits hold back says so instead of looking like Typeshift's cost
internal static class ConcurrencyScenario
{
    private static readonly TimeSpan Hold = TimeSpan.FromMilliseconds(200);
    private static readonly ActivitySource Source = new(SpanClock.RunSource);

    public static async Task RunAsync(ScenarioContext context, CancellationToken ct)
    {
        var (levels, waves) = context.Effort.Name switch
        {
            "full" => ([1, 4, 16, 64, 256], 10),
            "quick" => ([1, 4, 16], 3),
            _ => (new[] { 1, 4 }, 2)
        };

        var loopback = new LoopbackProvider(context.Time) { Delay = Hold };
        await using var rig = await context.RigAsync(loopback);
        await using var host = rig.Host<PlainAgent>();
        var raw = await rig.RawAsync(host);

        (string Name, Func<CancellationToken, Task> Run)[] variants =
        [
            ("raw", token => raw.AskAsync(ScenarioContext.Prompt, token)),
            ("Typeshift", token => host.RunAsync(ScenarioContext.Prompt, cancellationToken: token))
        ];

        foreach (var (name, run) in variants)
        {
            if (context.Effort.Warmup > 0) await LevelAsync(context, loopback, name, run, 16, waves: 2, ct);

            foreach (var level in levels)
            {
                context.Report.Add(await LevelAsync(context, loopback, name, run, level, waves, ct));
            }
        }
    }

    private static async Task<ConcurrencyRow> LevelAsync(
        ScenarioContext context,
        LoopbackProvider loopback,
        string variant,
        Func<CancellationToken, Task> run,
        int level,
        int waves,
        CancellationToken ct)
    {
        var latencies = new double[level * waves];
        var peakThreads = ThreadPool.ThreadCount;
        var mostInFlight = loopback.MostInFlight;
        context.Spans.TakeSelfTimes();

        var gen = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
        var items = ThreadPool.CompletedWorkItemCount;
        var locks = Monitor.LockContentionCount;
        var bytes = GC.GetTotalAllocatedBytes(precise: true);
        var cpu = Environment.CpuUsage.TotalTime;
        var started = context.Time.GetTimestamp();

        await Task.WhenAll(Enumerable.Range(0, level).Select(worker => Task.Run(async () =>
        {
            for (var wave = 0; wave < waves; wave++)
            {
                using var activity = Source.StartActivity("perf.run", ActivityKind.Internal, parentContext: default);
                var begun = context.Time.GetTimestamp();
                await run(ct);
                latencies[worker * waves + wave] = context.Time.GetElapsedTime(begun).TotalMilliseconds;
                Raise(ref peakThreads, ThreadPool.ThreadCount);
            }
        }, ct)));

        var wall = context.Time.GetElapsedTime(started);
        var cpuUsed = Environment.CpuUsage.TotalTime - cpu;
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - bytes;
        var runs = level * waves;
        var self = context.Spans.TakeSelfTimes().Where(time => !double.IsNaN(time)).ToList();

        var utilisation = cpuUsed / (wall * Environment.ProcessorCount);
        var throughput = runs / wall.TotalSeconds;
        var ideal = level / Hold.TotalSeconds;

        return new ConcurrencyRow(
            variant,
            level,
            runs,
            throughput,
            ideal,
            Statistics.Median(latencies),
            Statistics.Percentile(latencies, 95),
            utilisation,
            peakThreads,
            (Monitor.LockContentionCount - locks) / (double)runs,
            (ThreadPool.CompletedWorkItemCount - items) / (double)runs,
            allocated / (double)runs,
            (GC.CollectionCount(0) - gen.Item1) * 1000.0 / runs,
            (GC.CollectionCount(1) - gen.Item2) * 1000.0 / runs,
            (GC.CollectionCount(2) - gen.Item3) * 1000.0 / runs,
            self.Count > 0 ? Statistics.Median(self) : null,
            Verdict(utilisation, throughput, ideal, level, loopback.MostInFlight));
    }

    // Says what held the level back, when something did, so a number is never read as Typeshift's alone
    private static string? Verdict(double utilisation, double throughput, double ideal, int level, int inFlight)
    {
        if (utilisation >= 0.8)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"CPU-bound: {utilisation:P0} of {Environment.ProcessorCount} cores");
        }

        if (inFlight < level)
            return string.Create(CultureInfo.InvariantCulture, $"the server saw {inFlight} in flight");

        return throughput < 0.8 * ideal ? "below 80% of ideal, CPU not the limit: ramp-up or connections" : null;
    }

    private static void Raise(ref int most, int value)
    {
        var seen = Volatile.Read(ref most);
        while (value > seen)
        {
            var previous = Interlocked.CompareExchange(ref most, value, seen);
            if (previous == seen) return;
            seen = previous;
        }
    }
}
