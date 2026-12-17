using System.Diagnostics;
using System.Globalization;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Scenarios;

// M9: many runs at once against a loopback that holds each answer for 200 ms, plain against Typeshift at each level.
// Each of c workers makes its runs one after the other, so c runs are always in flight. A level is warmed for each
// variant, then measured in three repetitions in which plain and Typeshift take turns going first, and its row is the
// repetition of median throughput; a repetition more than 10% from that median marks the row unstable. A level
// reports its throughput against the ideal c / 200 ms, the CPU it used of the machine's cores and the most requests
// the server saw at once during it, so a level the four cores or the server's own limits hold back says so instead of
// looking like Typeshift's cost
internal static class ConcurrencyScenario
{
    public const int Repetitions = 3;

    private const double Spread = 0.10;

    private static readonly TimeSpan Hold = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan ThreadSampling = TimeSpan.FromMilliseconds(10);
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
        var plain = rig.Plain(PlainAgent.Instruction);

        (string Name, Func<CancellationToken, Task> Run)[] variants =
        [
            ("plain", token => plain.AskAsync(ScenarioContext.Prompt, token)),
            ("Typeshift", token => host.RunAsync(ScenarioContext.Prompt, cancellationToken: token))
        ];

        foreach (var level in levels)
        {
            if (context.Effort.Warmup > 0)
            {
                foreach (var (name, run) in variants) await LevelAsync(context, loopback, name, run, level, 2, ct);
            }

            var repetitions = variants.ToDictionary(variant => variant.Name, _ => new List<ConcurrencyRow>());
            for (var repetition = 0; repetition < Repetitions; repetition++)
            {
                foreach (var (name, run) in Interleaved(variants, repetition))
                    repetitions[name].Add(await LevelAsync(context, loopback, name, run, level, waves, ct));
            }

            foreach (var (name, _) in variants) context.Report.Add(Median(repetitions[name]));
        }
    }

    // Each repetition starts with the other variant, so a drift of the machine over a level favours neither
    internal static T[] Interleaved<T>(IReadOnlyList<T> variants, int repetition) =>
        repetition % 2 == 0 ? [.. variants] : [.. variants.Reverse()];

    // The repetition of median throughput, unstable when another repetition lies more than 10% from it
    internal static ConcurrencyRow Median(IReadOnlyList<ConcurrencyRow> repetitions)
    {
        var ordered = repetitions.OrderBy(row => row.ThroughputPerSecond).ToList();
        var median = ordered[ordered.Count / 2];
        var unstable = ordered.Any(row => Math.Abs(row.ThroughputPerSecond - median.ThroughputPerSecond)
            > Spread * median.ThroughputPerSecond);

        return median with
        {
            Unstable = unstable,
            Note = median.Note is null
                ? $"median of {ordered.Count}"
                : $"{median.Note}; median of {ordered.Count}"
        };
    }

    internal static async Task<ConcurrencyRow> LevelAsync(
        ScenarioContext context,
        LoopbackProvider loopback,
        string variant,
        Func<CancellationToken, Task> run,
        int level,
        int waves,
        CancellationToken ct)
    {
        var latencies = new double[level * waves];
        context.Spans.TakeSelfTimes();
        loopback.ResetMostInFlight();

        var gen = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
        var items = ThreadPool.CompletedWorkItemCount;
        var locks = Monitor.LockContentionCount;
        var bytes = GC.GetTotalAllocatedBytes(precise: true);
        var cpu = Environment.CpuUsage.TotalTime;
        var started = context.Time.GetTimestamp();

        int peakThreads;
        using (var threads = new PeakGauge(context.Time, () => ThreadPool.ThreadCount, ThreadSampling))
        {
            await Task.WhenAll(Enumerable.Range(0, level).Select(worker => Task.Run(async () =>
            {
                for (var wave = 0; wave < waves; wave++)
                {
                    using var activity = Source.StartActivity(
                        "perf.run",
                        ActivityKind.Internal,
                        parentContext: default);
                    var begun = context.Time.GetTimestamp();
                    await run(ct);
                    latencies[worker * waves + wave] = context.Time.GetElapsedTime(begun).TotalMilliseconds;
                }
            }, ct)));

            peakThreads = threads.Peak;
        }

        var wall = context.Time.GetElapsedTime(started);
        var cpuUsed = Environment.CpuUsage.TotalTime - cpu;
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - bytes;
        var runs = level * waves;
        var self = context.Spans.TakeSelfTimes().Where(time => !double.IsNaN(time)).ToList();
        var inFlight = loopback.MostInFlight;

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
            inFlight,
            Unstable: false,
            Verdict(utilisation, throughput, ideal, level, inFlight));
    }

    // Says what held the level back, when something did, so a number is never read as Typeshift's alone
    internal static string? Verdict(double utilisation, double throughput, double ideal, int level, int inFlight)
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
}
