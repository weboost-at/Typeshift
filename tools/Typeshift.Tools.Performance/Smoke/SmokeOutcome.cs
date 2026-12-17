namespace Typeshift.Tools.Performance.Smoke;

internal enum SmokeStatus
{
    Pass,
    Fail,
    Inconclusive,
    Blocked,
    Skipped
}

// What one check found: a status and the evidence, which names counts, kinds and statuses the library showed and never
// holds a URL, a host, a key or text the model wrote
internal sealed record SmokeOutcome(SmokeStatus Status, string Evidence)
{
    public static SmokeOutcome Pass(string evidence) => new(SmokeStatus.Pass, evidence);

    public static SmokeOutcome Fail(string evidence) => new(SmokeStatus.Fail, evidence);

    public static SmokeOutcome Inconclusive(string evidence) => new(SmokeStatus.Inconclusive, evidence);

    public static SmokeOutcome Blocked(string evidence) => new(SmokeStatus.Blocked, evidence);

    public static SmokeOutcome Skipped(string evidence) => new(SmokeStatus.Skipped, evidence);
}

// The conditions of a check, each with the fact it shows when it holds: a check passes when none failed. A condition
// the model decides, such as how many calls it made, makes the check inconclusive instead of failed
internal sealed class Findings
{
    private readonly List<string> _facts = [];
    private readonly List<string> _failures = [];
    private readonly List<string> _variances = [];

    public bool Any => _failures.Count > 0;

    public void Require(bool condition, string fact)
    {
        if (condition) _facts.Add(fact);
        else _failures.Add($"not so: {fact}");
    }

    public void Expect(bool condition, string fact)
    {
        if (condition) _facts.Add(fact);
        else _variances.Add($"the model did otherwise: {fact}");
    }

    public void Note(string fact) => _facts.Add(fact);

    public SmokeOutcome ToOutcome() =>
        (Any, _variances.Count > 0) switch
        {
            (true, _) => SmokeOutcome.Fail(string.Join("; ", _failures)),
            (_, true) => SmokeOutcome.Inconclusive(string.Join("; ", _variances)),
            _ => SmokeOutcome.Pass(string.Join("; ", _facts))
        };
}
