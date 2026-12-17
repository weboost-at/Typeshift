namespace Typeshift.Tools.Performance.Measuring;

// How many pairs did the same thing: as many model calls, the same tools in the same order and an answer from each.
// Where a loopback answered both and counted their calls, the answers must also be the same, since it answers alike to
// the same conversation; a live model may word the same answer differently, so there only its presence counts
internal sealed record Parity(int Agreeing, int Pairs, string? FirstDifference)
{
    public bool Holds => Agreeing == Pairs;

    // Live, a row where fewer than four in five pairs agree is read with that flag
    public bool Diverged => Agreeing < 0.8 * Pairs;

    // A row with a plain side holds only when its outcomes were read and every pair agreed
    public static bool Holding(Parity? parity) => parity is { Holds: true };

    public static Parity? Of(IReadOnlyList<RunOutcome> a, IReadOnlyList<RunOutcome> b)
    {
        if (!a.Any(outcome => outcome.Read) && !b.Any(outcome => outcome.Read)) return null;

        // A side with runs the other lacks diverged in each of them
        var unmatched = Math.Abs(a.Count - b.Count);
        var differences = a.Zip(b, Difference)
            .Concat(Enumerable.Repeat<string?>($"{a.Count} runs against {b.Count}", unmatched))
            .ToList();
        return new Parity(
            differences.Count(difference => difference is null),
            differences.Count,
            differences.FirstOrDefault(difference => difference is not null));
    }

    public static string? Difference(RunOutcome a, RunOutcome b) =>
        !a.Read || !b.Read ? "a run whose outcome was not read"
        : a.ModelCalls != b.ModelCalls ? $"{a.ModelCalls} model calls against {b.ModelCalls}"
        : a.Tools != b.Tools ? $"tool calls [{a.Tools}] against [{b.Tools}]"
        : a.Answer!.Trim().Length == 0 || b.Answer!.Trim().Length == 0 ? "an empty answer"
        : a.ModelCalls is not null && a.Answer != b.Answer ? $"the answers \"{a.Answer}\" and \"{b.Answer}\""
        : null;
}
