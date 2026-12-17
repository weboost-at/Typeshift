namespace Typeshift.Tools.Performance.Measuring;

// What one run of a variant cost, in microseconds, bytes and the tokens a live provider reported, NaN where the
// measure does not apply, and what it did
internal readonly record struct Sample(
    double WallUs,
    double CpuUs,
    double Bytes,
    double SelfUs,
    double FirstUs,
    double RequestBytes,
    double InputTokens,
    double CachedTokens,
    double OutputTokens,
    RunOutcome Outcome);

// The medians of a variant's samples; null where no sample had the measure
internal sealed record Summary(
    int Runs,
    double WallMedianUs,
    double WallP95Us,
    double CpuMedianUs,
    double BytesMedian,
    double? SelfMedianUs,
    double? FirstMedianUs,
    double? RequestBytesMedian,
    double? InputTokensMedian = null,
    double? CachedTokensMedian = null,
    double? OutputTokensMedian = null)
{
    public static Summary Of(IReadOnlyList<Sample> samples) =>
        new(
            samples.Count,
            Statistics.Median([.. samples.Select(sample => sample.WallUs)]),
            Statistics.Percentile([.. samples.Select(sample => sample.WallUs)], 95),
            Statistics.Median([.. samples.Select(sample => sample.CpuUs)]),
            Statistics.Median([.. samples.Select(sample => sample.Bytes)]),
            MedianOrNull(samples.Select(sample => sample.SelfUs)),
            MedianOrNull(samples.Select(sample => sample.FirstUs)),
            MedianOrNull(samples.Select(sample => sample.RequestBytes)),
            MedianOrNull(samples.Select(sample => sample.InputTokens)),
            MedianOrNull(samples.Select(sample => sample.CachedTokens)),
            MedianOrNull(samples.Select(sample => sample.OutputTokens)));

    private static double? MedianOrNull(IEnumerable<double> values) =>
        values.Where(value => !double.IsNaN(value)).ToList() is { Count: > 0 } known ? Statistics.Median(known) : null;
}

// The median of the paired differences B minus A and the interval around it
internal sealed record Difference(double MedianUs, double LowUs, double HighUs);

// One line of the table: a scenario's pair of variants, or a single one in A
internal sealed record MeasureRow(
    string Id,
    string Name,
    string Variants,
    int Pairs,
    Summary A,
    Summary? B,
    Difference? Difference,
    bool Unstable,
    string? Note,
    Parity? Parity = null);

// One level of the concurrency scenario for one variant
internal sealed record ConcurrencyRow(
    string Variant,
    int Concurrency,
    int Runs,
    double ThroughputPerSecond,
    double IdealPerSecond,
    double P50Ms,
    double P95Ms,
    double CpuUtilisation,
    int PeakThreads,
    double LockContentionPerRun,
    double WorkItemsPerRun,
    double BytesPerRun,
    double Gen0Per1000,
    double Gen1Per1000,
    double Gen2Per1000,
    double? SelfMedianUs,
    int ServerMostInFlight,
    bool Unstable,
    string? Note);

internal sealed record MeasureReport(
    string Version,
    string GeneratedAt,
    string Machine,
    string Effort,
    IReadOnlyList<MeasureRow> Rows,
    IReadOnlyList<ConcurrencyRow> Concurrency);
