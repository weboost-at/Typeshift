namespace Typeshift.Tools.Performance.Measuring;

// The arithmetic of the report: nearest rank for the median and p95, and the distribution-free interval of a
// median of paired differences from their order statistics
internal static class Statistics
{
    public static double Median(IReadOnlyList<double> samples) => Percentile(samples, 50);

    // Nearest rank on the sorted samples: sorted[ceil(p n / 100) - 1], in whole numbers so no rounding decides it
    public static double Percentile(IReadOnlyList<double> samples, int percent)
    {
        if (samples.Count == 0) return double.NaN;

        var sorted = Sorted(samples);
        var rank = (percent * sorted.Length + 99) / 100;
        return sorted[Math.Clamp(rank - 1, 0, sorted.Length - 1)];
    }

    // [d[k], d[n - 1 - k]] with k = floor((n - 1.96 sqrt(n)) / 2), 0-based, on the sorted differences
    public static (double Low, double High) MedianInterval(IReadOnlyList<double> differences)
    {
        var sorted = Sorted(differences);
        var k = Math.Max(0, (int)Math.Floor((sorted.Length - 1.96 * Math.Sqrt(sorted.Length)) / 2));
        return (sorted[k], sorted[sorted.Length - 1 - k]);
    }

    // Whether the medians of the three consecutive thirds of the samples, in the order they were taken, agree within
    // the tolerance of their overall median; fewer than nine samples have no thirds to compare
    public static bool Stable(IReadOnlyList<double> samples, double tolerance)
    {
        if (samples.Count < 9) return true;

        var third = samples.Count / 3;
        var medians = new[]
        {
            Median([.. samples.Take(third)]),
            Median([.. samples.Skip(third).Take(third)]),
            Median([.. samples.Skip(2 * third)])
        };

        var overall = Median(samples);
        return overall <= 0 || (medians.Max() - medians.Min()) / overall <= tolerance;
    }

    // The medians of the three consecutive thirds, for a row to show why it is unstable
    public static double[] Thirds(IReadOnlyList<double> samples)
    {
        var third = Math.Max(1, samples.Count / 3);
        return
        [
            Median([.. samples.Take(third)]),
            Median([.. samples.Skip(third).Take(third)]),
            Median([.. samples.Skip(2 * third)])
        ];
    }

    // The least squares slope of y over x
    public static double Slope(IReadOnlyList<double> x, IReadOnlyList<double> y)
    {
        var meanX = x.Average();
        var meanY = y.Average();
        var covariance = x.Zip(y, (a, b) => (a - meanX) * (b - meanY)).Sum();
        var variance = x.Sum(a => (a - meanX) * (a - meanX));
        return variance == 0 ? 0 : covariance / variance;
    }

    private static double[] Sorted(IReadOnlyList<double> samples)
    {
        var sorted = samples.ToArray();
        Array.Sort(sorted);
        return sorted;
    }
}
