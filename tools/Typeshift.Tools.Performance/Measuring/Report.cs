using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Typeshift.Tools.Performance.Configuration;

namespace Typeshift.Tools.Performance.Measuring;

// Collects the rows of a measurement, prints them as Markdown and writes the JSON file. Every number is formatted
// with the invariant culture, so the table reads the same on any machine
internal sealed class Report(string version, Effort effort)
{
    private readonly List<MeasureRow> _rows = [];
    private readonly List<ConcurrencyRow> _concurrency = [];

    public IReadOnlyList<MeasureRow> Rows => _rows;

    public IReadOnlyList<ConcurrencyRow> Concurrency => _concurrency;

    public bool AnyUnstable => _rows.Any(row => row.Unstable) || _concurrency.Any(row => row.Unstable);

    // A pair whose variants did different things, which offline, where the loopback answers alike, is a fault
    public IReadOnlyList<MeasureRow> Diverging => [.. _rows.Where(row => row.Parity is { Holds: false })];

    public void Add(MeasureRow row) => _rows.Add(row);

    public void Replace(MeasureRow row, MeasureRow with) => _rows[_rows.IndexOf(row)] = with;

    public void Add(ConcurrencyRow row) => _concurrency.Add(row);

    public void Pair(string id, string name, string variants, PairResult result, string? note = null) =>
        Add(PairRow(id, name, variants, result, note));

    public static MeasureRow PairRow(string id, string name, string variants, PairResult result, string? note = null) =>
        new(
            id,
            name,
            variants,
            result.A.Count,
            Summary.Of(result.A),
            Summary.Of(result.B),
            Interval(result.Differences),
            result.Unstable,
            Joined(Joined(note, result.Drift), Differed(result.Parity)),
            result.Parity);

    public void Single(string id, string name, string variants, SingleResult result, string? note = null) =>
        Add(new MeasureRow(
            id,
            name,
            variants,
            result.Samples.Count,
            Summary.Of(result.Samples),
            B: null,
            Difference: null,
            result.Unstable,
            Joined(note, result.Drift)));

    public string Markdown(string machine)
    {
        var text = new StringBuilder();
        text.AppendLine(Invariant($"Typeshift {version}, measure ({effort.Name}), {machine}"));
        text.AppendLine();
        text.AppendLine("| Row | Variants | Pairs | A median | A p95 | B median | B p95 | B - A median [95% CI] "
            + "| CPU A / B | Bytes A / B | Self A / B | First A / B | Request bytes A / B | Parity | Note |");
        text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");

        foreach (var row in _rows)
        {
            text.AppendLine(Row(
                $"| {row.Id} {row.Name} | {row.Variants} | {row.Pairs} | {Us(row.A.WallMedianUs)} ",
                $"| {Us(row.A.WallP95Us)} | {Us(row.B?.WallMedianUs)} | {Us(row.B?.WallP95Us)} ",
                $"| {Diff(row.Difference)} | {Two(row.A.CpuMedianUs, row.B?.CpuMedianUs, Us)} ",
                $"| {Two(row.A.BytesMedian, row.B?.BytesMedian, Count)} ",
                $"| {Two(row.A.SelfMedianUs, row.B?.SelfMedianUs, Us)} ",
                $"| {Two(row.A.FirstMedianUs, row.B?.FirstMedianUs, Us)} ",
                $"| {Two(row.A.RequestBytesMedian, row.B?.RequestBytesMedian, Count)} | {Agreement(row.Parity)} ",
                $"| {Note(row)} |"));
        }

        if (_concurrency.Count > 0) AppendConcurrency(text);
        return text.ToString();
    }

    // The table of measure live: the times, then the tokens a provider reported for each side, what a thousand runs
    // cost at the prices of the model, and what Typeshift's input adds to that, which a row without tokens leaves out
    public string LiveMarkdown(string machine, Prices? prices)
    {
        var text = new StringBuilder();
        text.AppendLine(Invariant($"Typeshift {version}, measure live ({effort.Name}), {machine}"));
        text.AppendLine();
        text.AppendLine("| Row | Variants | Pairs | A median | A p95 | B median | B p95 | B - A median [95% CI] "
            + "| Self A / B | First A / B | Input A / B | Cached A / B | Output A / B | EUR per 1,000 runs A / B "
            + "| Typeshift's input per 1,000 runs | Parity | Note |");
        text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");

        foreach (var row in _rows)
        {
            var (a, b) = (row.A, row.B);
            text.AppendLine(Row(
                $"| {row.Id} {row.Name} | {row.Variants} | {row.Pairs} | {Us(a.WallMedianUs)} | {Us(a.WallP95Us)} ",
                $"| {Us(b?.WallMedianUs)} | {Us(b?.WallP95Us)} | {Diff(row.Difference)} ",
                $"| {Two(a.SelfMedianUs, b?.SelfMedianUs, Us)} | {Two(a.FirstMedianUs, b?.FirstMedianUs, Us)} ",
                $"| {Two(a.InputTokensMedian, b?.InputTokensMedian, Count)} ",
                $"| {Two(a.CachedTokensMedian, b?.CachedTokensMedian, Count)} ",
                $"| {Two(a.OutputTokensMedian, b?.OutputTokensMedian, Count)} ",
                $"| {Two(Eur(prices, a), b is null ? null : Eur(prices, b), Money)} ",
                $"| {Money(Added(prices, a, b))} | {Agreement(row.Parity)} | {Note(row)} |"));
        }

        return text.ToString();
    }

    public void Write(string path, string machine, TimeProvider time)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var report = new MeasureReport(
            version,
            time.GetUtcNow().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            machine,
            effort.Name,
            _rows,
            _concurrency);

        File.WriteAllText(path, JsonSerializer.Serialize(report, ResultJsonContext.Default.MeasureReport));
    }

    public static string Machine() =>
        Invariant($"{Environment.ProcessorCount} cores, {RuntimeInformation.OSDescription}, ")
        + RuntimeInformation.FrameworkDescription;

    private void AppendConcurrency(StringBuilder text)
    {
        text.AppendLine();
        text.AppendLine("| Variant | c | Runs | Runs/s | Ideal | p50 ms | p95 ms | CPU use "
            + "| Peak threads since the first level | Locks/run "
            + "| Items/run | Bytes/run | Gen0/1/2 per 1,000 | Self p50 | Note |");
        text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");

        foreach (var row in _concurrency)
        {
            text.AppendLine(Row(
                $"| {row.Variant} | {row.Concurrency} | {row.Runs} | {row.ThroughputPerSecond:F1} ",
                $"| {row.IdealPerSecond:F1} | {row.P50Ms:F1} | {row.P95Ms:F1} | {row.CpuUtilisation:P0} ",
                $"| {row.PeakThreads} | {row.LockContentionPerRun:F2} | {row.WorkItemsPerRun:F1} ",
                $"| {Count(row.BytesPerRun)} | {row.Gen0Per1000:F0} / {row.Gen1Per1000:F0} / {row.Gen2Per1000:F0} ",
                $"| {Us(row.SelfMedianUs)} | {Note(row)} |"));
        }
    }

    private static string? Joined(string? note, string? drift) =>
        note is null ? drift : drift is null ? note : $"{note}; {drift}";

    private static string? Differed(Parity? parity) =>
        parity is { Holds: false, FirstDifference: { } difference } ? $"pairs differ, first by {difference}" : null;

    private static string Agreement(Parity? parity) =>
        parity is null ? "-" : Invariant($"{parity.Agreeing} of {parity.Pairs}") + (parity.Diverged ? " diverged" : "");

    private static Difference? Interval(IReadOnlyList<double> differences)
    {
        var (low, high) = Statistics.MedianInterval(differences);
        return new Difference(Statistics.Median(differences), low, high);
    }

    private static string Note(ConcurrencyRow row) =>
        string.Join(" ", new[] { row.Unstable ? "unstable" : null, row.Note }.Where(part => part is not null));

    private static string Note(MeasureRow row) =>
        string.Join(" ", new[] { row.Unstable ? "unstable" : null, row.Note }.Where(part => part is not null));

    private static string Diff(Difference? difference) =>
        difference is null
            ? "-"
            : Invariant($"{Us(difference.MedianUs)} [{Us(difference.LowUs)}, {Us(difference.HighUs)}]");

    private static string Two(double? a, double? b, Func<double?, string> format) =>
        b is null ? format(a) : $"{format(a)} / {format(b)}";

    private static string Us(double? value) =>
        value is { } number && !double.IsNaN(number) ? number.ToString("F1", CultureInfo.InvariantCulture) : "-";

    private static string Count(double? value) =>
        value is { } number && !double.IsNaN(number) ? number.ToString("N0", CultureInfo.InvariantCulture) : "-";

    // The cost of a thousand runs at their median tokens, and none where the provider reported nothing
    private static double? Eur(Prices? prices, Summary summary) =>
        prices is not null && summary is { InputTokensMedian: { } input, OutputTokensMedian: { } output }
            ? (double)prices.Cost((long)input, (long)(summary.CachedTokensMedian ?? 0), (long)output) * 1000
            : null;

    // What Typeshift's side pays for its input beyond the plain side's, a thousand runs at the median tokens, each
    // side's cached tokens at the cached price
    public static double? Added(Prices? prices, Summary a, Summary? b) =>
        prices is not null && b is not null && Input(prices, a) is { } before && Input(prices, b) is { } after
            ? after - before
            : null;

    private static double? Input(Prices prices, Summary summary) =>
        summary.InputTokensMedian is { } input
            ? (double)prices.Cost((long)input, (long)(summary.CachedTokensMedian ?? 0), 0) * 1000
            : null;

    private static string Money(double? value) =>
        value is { } number ? number.ToString("0.0000", CultureInfo.InvariantCulture) : "-";

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static string Row(params FormattableString[] parts) => string.Concat(parts.Select(Invariant));
}
