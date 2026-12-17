using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Live;

namespace Typeshift.Tools.Performance.Measuring;

// Runs variants and measures each run: wall time around the call, the CPU time and the bytes the process spent
// meanwhile (every thread, the loopback's included, which the HTTP floor bounds), the self time of its spans, and the
// model calls and request bytes its loopback counted, which hold because runs of a sampler go one at a time, and the
// tokens a live provider reported for the run's trace. A pair runs A then B, then the next pair B then A, so drift hits
// both alike; warm-up comes before every scenario
internal sealed class Sampler(TimeProvider time, SpanClock spans, Effort effort, UsageTap? usage = null)
{
    private static readonly ActivitySource Source = new(SpanClock.RunSource);

    public Effort Effort { get; } = effort;

    public async Task<PairResult> PairAsync(Variant a, Variant b, CancellationToken ct)
    {
        var warming = time.GetTimestamp();
        for (var index = 0; index < Effort.Warmup || time.GetElapsedTime(warming) < Effort.WarmupTime; index++)
        {
            await MeasureAsync(a, ct);
            await MeasureAsync(b, ct);
        }

        var samplesA = new List<Sample>();
        var samplesB = new List<Sample>();
        var differences = new List<double>();
        var measuring = time.GetTimestamp();

        while (samplesA.Count < Effort.MaxPairs)
        {
            for (var block = 0; block < Effort.Block && samplesA.Count < Effort.MaxPairs; block++)
            {
                var swapped = samplesA.Count % 2 == 1;
                var first = await MeasureAsync(swapped ? b : a, ct);
                var second = await MeasureAsync(swapped ? a : b, ct);
                var (sampleA, sampleB) = swapped ? (second, first) : (first, second);

                samplesA.Add(sampleA);
                samplesB.Add(sampleB);
                differences.Add(sampleB.WallUs - sampleA.WallUs);
            }

            if (samplesA.Count >= Effort.MinPairs && time.GetElapsedTime(measuring) >= Effort.MeasureTime
                && Narrow(samplesA, differences))
            {
                break;
            }
        }

        var unstable = !Stable(samplesA) || !Stable(samplesB);
        var drift = unstable ? $"A thirds {Thirds(samplesA)}, B thirds {Thirds(samplesB)}" : null;
        var parity = Parity.Of(
            [.. samplesA.Select(sample => sample.Outcome)],
            [.. samplesB.Select(sample => sample.Outcome)]);

        return new PairResult(samplesA, samplesB, differences, unstable, drift, parity);
    }

    // A variant alone: its warm-up, then as many runs as a pair run has pairs
    public async Task<SingleResult> SingleAsync(Variant variant, CancellationToken ct)
    {
        var warming = time.GetTimestamp();
        for (var index = 0; index < Effort.Warmup || time.GetElapsedTime(warming) < Effort.WarmupTime; index++)
            await MeasureAsync(variant, ct);

        var samples = new List<Sample>();
        var measuring = time.GetTimestamp();
        while (samples.Count < Effort.MinPairs || time.GetElapsedTime(measuring) < Effort.MeasureTime)
        {
            samples.Add(await MeasureAsync(variant, ct));
            if (samples.Count >= Effort.MaxPairs) break;
        }

        return new SingleResult(samples, !Stable(samples), Stable(samples) ? null : $"thirds {Thirds(samples)}");
    }

    // The interval of the median difference is at most 3% of A's median or 20 microseconds wide on each side
    private static bool Narrow(List<Sample> samplesA, List<double> differences)
    {
        var (low, high) = Statistics.MedianInterval(differences);
        var median = Statistics.Median([.. samplesA.Select(sample => sample.WallUs)]);
        return (high - low) / 2 <= Math.Max(0.03 * median, 20);
    }

    private static string Thirds(List<Sample> samples) =>
        string.Join(
            "/",
            Statistics.Thirds([.. samples.Select(sample => sample.WallUs)])
                .Select(median => median.ToString("F0", CultureInfo.InvariantCulture)));

    private static bool Stable(List<Sample> samples) =>
        Statistics.Stable([.. samples.Select(sample => sample.WallUs)], 0.10);

    // A failure names the side it came from, so that a pair whose one side fails says which; a cancellation stays
    // what it is
    private async Task<Sample> MeasureAsync(Variant variant, CancellationToken ct)
    {
        try
        {
            return await RunAsync(variant, ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new SideFailedException(variant.Name, exception);
        }
    }

    private async Task<Sample> RunAsync(Variant variant, CancellationToken ct)
    {
        if (variant.Prepare is { } prepare) await prepare();

        var (requestsBefore, sentBefore) = (variant.Traffic?.Requests ?? 0, variant.Traffic?.Bytes ?? 0);
        var bytesBefore = GC.GetTotalAllocatedBytes(precise: true);
        var cpuBefore = Environment.CpuUsage.TotalTime;

        using var run = Source.StartActivity("perf.run", ActivityKind.Internal, parentContext: default);
        var started = time.GetTimestamp();
        var (raw, firstAt) = variant.Stream is { } stream
            ? await ReadAsync(stream(ct))
            : (await variant.Run!(ct), (long?)null);
        var wall = time.GetElapsedTime(started);

        // Read before the span stops, since what a listener allocates for a stopped span is not the variant's
        var cpu = Environment.CpuUsage.TotalTime - cpuBefore;
        var bytes = GC.GetTotalAllocatedBytes(precise: true) - bytesBefore;
        run?.Stop();
        var self = run is null ? double.NaN : spans.TakeSelfTime(run.TraceId);
        var tokens = run is null ? null : usage?.Take(run.TraceId);
        var read = variant.Read(raw);
        var outcome = read with
        {
            First = firstAt is { } at ? time.GetElapsedTime(started, at) : read.First,
            ModelCalls = variant.Traffic is { } traffic ? traffic.Requests - requestsBefore : null,
            RequestBytes = variant.Traffic is { } sent ? sent.Bytes - sentBefore : null
        };

        return new Sample(
            wall.TotalMicroseconds,
            cpu.TotalMicroseconds,
            bytes,
            self,
            outcome.First?.TotalMicroseconds ?? double.NaN,
            outcome.RequestBytes ?? double.NaN,
            tokens?.Input ?? double.NaN,
            tokens?.Cached ?? double.NaN,
            tokens?.Output ?? double.NaN,
            outcome);
    }

    // Reads a stream to its end, as an app that shows it does, and notes when its first text arrived
    private async Task<(object? Updates, long? FirstAt)> ReadAsync(IAsyncEnumerable<ChatResponseUpdate> stream)
    {
        var updates = new List<ChatResponseUpdate>();
        long? firstAt = null;

        await foreach (var update in stream)
        {
            if (firstAt is null && update.Text.Length > 0) firstAt = time.GetTimestamp();
            updates.Add(update);
        }

        return (updates, firstAt);
    }
}

internal sealed record PairResult(
    IReadOnlyList<Sample> A,
    IReadOnlyList<Sample> B,
    IReadOnlyList<double> Differences,
    bool Unstable,
    string? Drift,
    Parity? Parity = null);

internal sealed record SingleResult(IReadOnlyList<Sample> Samples, bool Unstable, string? Drift);
