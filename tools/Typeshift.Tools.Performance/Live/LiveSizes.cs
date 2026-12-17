using Typeshift.Tools.Performance.Measuring;
using Typeshift.Tools.Performance.Scenarios;

namespace Typeshift.Tools.Performance.Live;

// What measure live runs, in one place: the rows with their warm-up and measured pairs and the model calls of a run,
// and the plan's worst case read from them, so that what dry-run prices is what a run may spend. A pair is two runs.
// The longest history of M5 is 1,600 entries, about 72k input tokens: a model with a smaller context needs a lower
// number here, and the plan follows
internal static class LiveSizes
{
    public static readonly Row Run = new("M1", 3, 60, 1, 500);
    public static readonly Row Stream = new("M3", 3, 60, 1, 500);
    public static readonly Row OneRound = new("M4", 2, 40, 2, 900);
    public static readonly Row EightRounds = new("M4", 2, 20, 9, 1_300);
    public static readonly Row Structured = new("M12", 3, 40, 1, 1_000);
    public static readonly Row SubAgent = new("M7", 2, 30, 3, 800);

    public static readonly IReadOnlyList<int> HistoryEntries = [100, 400, 1_600];
    public const int CompactedEntries = 400;

    // The input of one request of a run on a history, at the plan's three characters per token
    private const int CharactersPerToken = 3;
    private const int Room = 600;

    // T1: five shapes of a first request, one run of each side, and up to three more calls where a model uses a tool
    public const int ShapeRequests = 12;
    public const int ShapeInputPerRequest = 800;

    // One summary call over the whole history, then the answer over what it was brought down to
    public static readonly Row Compaction = new("M6", 2, 15, 2, (EntryTokens * CompactedEntries + 4_000) / 2);

    public static IReadOnlyList<Row> Rows { get; } =
    [
        Run,
        Stream,
        OneRound,
        EightRounds,
        .. HistoryEntries.Select(History),
        Compaction,
        SubAgent,
        Structured
    ];

    public static int Requests => Rows.Sum(row => row.Requests) + ShapeRequests;

    public static long InputTokens =>
        Rows.Sum(row => (long)row.Requests * row.InputPerRequest) + (long)ShapeRequests * ShapeInputPerRequest;

    public static Row History(int entries) => new("M5", 2, 20, 1, EntryTokens * entries + Room);

    private static int EntryTokens =>
        (Seeds.Messages(1).Sum(message => message.Text.Length) + CharactersPerToken - 1) / CharactersPerToken;

    // The pairs of a row as an effort, which a check's smaller one replaces
    public sealed record Row(string Id, int Warmup, int Pairs, int CallsPerRun, int InputPerRequest)
    {
        public int Requests => 2 * (Warmup + Pairs) * CallsPerRun;

        public Effort Effort => new("live", Warmup, TimeSpan.Zero, TimeSpan.Zero, Pairs, Pairs, Pairs, Strict: false);
    }
}
