using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Loopback;

namespace Typeshift.Tools.Performance.Measuring;

// One way of doing the same work: Run makes the call and returns what it returned, or Stream hands the sampler the
// updates to read; Read, untimed, turns that into the outcome a pair compares. Prepare, untimed, sets up what each run
// needs fresh, such as a seeded conversation; Traffic, the loopback that answers the run, counts its model calls and
// request bytes, which no live provider does
internal sealed record Variant(
    string Name,
    Func<CancellationToken, Task<object?>>? Run,
    Func<object?, RunOutcome> Read,
    Func<Task>? Prepare = null,
    LoopbackProvider? Traffic = null,
    Func<CancellationToken, IAsyncEnumerable<ChatResponseUpdate>>? Stream = null)
{
    // A run whose outcome no pair compares
    public static Variant Of(string name, Func<CancellationToken, Task> run, Func<Task>? prepare = null) =>
        new(name, async ct =>
        {
            await run(ct);
            return null;
        }, _ => RunOutcome.Unread, prepare);

    public static Variant Answering(
        string name,
        Func<CancellationToken, Task<ChatResponse>> run,
        LoopbackProvider? traffic,
        Func<Task>? prepare = null) =>
        Reading(name, run, RunOutcome.Of, traffic, prepare);

    public static Variant Reading<T>(
        string name,
        Func<CancellationToken, Task<T>> run,
        Func<T, RunOutcome> read,
        LoopbackProvider? traffic,
        Func<Task>? prepare = null) =>
        new(name, async ct => await run(ct), raw => read((T)raw!), prepare, traffic);

    public static Variant Streaming(
        string name,
        Func<CancellationToken, IAsyncEnumerable<ChatResponseUpdate>> stream,
        LoopbackProvider? traffic) =>
        new(name, Run: null, raw => RunOutcome.Of((IReadOnlyList<ChatResponseUpdate>)raw!), Traffic: traffic,
            Stream: stream);
}

// How hard a measurement tries: the warm-up runs of each variant, the pairs it takes in blocks and until the interval
// of the difference is narrow, and whether an unstable row fails the command
internal sealed record Effort(
    string Name,
    int Warmup,
    TimeSpan WarmupTime,
    TimeSpan MeasureTime,
    int MinPairs,
    int MaxPairs,
    int Block,
    bool Strict)
{
    // A row also lasts three seconds, or its thousand pairs, so that each third of its samples spans about a second
    // and a passing slow-down of the machine does not decide them. Warm-up is 100 runs of each variant and at least
    // five seconds, since tiered compilation promotes methods on a background thread some time after their calls
    public static Effort Full { get; } = new(
        "full",
        100,
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(3),
        200,
        1000,
        50,
        Strict: true);

    public static Effort Quick { get; } = new("quick", 10, TimeSpan.Zero, TimeSpan.Zero, 20, 20, 10, Strict: false);

    // Three runs of each scenario without warm-up, for the self-check
    public static Effort Smoke { get; } = new("smoke", 0, TimeSpan.Zero, TimeSpan.Zero, 3, 3, 3, Strict: false);

    // A scenario whose runs take long, or seed a conversation that the store keeps, takes fewer pairs and fewer
    // warm-up runs, and warms for as long as any other row
    public Effort Limited(int pairs, int warmup) =>
        this with
        {
            Warmup = Math.Min(Warmup, warmup),
            MeasureTime = TimeSpan.Zero,
            MinPairs = Math.Min(MinPairs, pairs),
            MaxPairs = Math.Min(MaxPairs, pairs),
            Block = Math.Min(Block, pairs)
        };
}
