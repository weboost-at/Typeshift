using System.Text.Json;
using Typeshift.Tools.Performance.Configuration;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Budget;

// The spend of every live invocation, committed with the repository, so the lifetime caps hold across sessions. The
// entry of the running invocation is written again after each settle, through a temporary file moved over the old
// one, so a crash keeps the count. It holds no endpoint, host or key
internal sealed class Ledger
{
    private readonly string _path;
    private readonly List<LedgerEntry> _entries;
    private bool _recording;

    private Ledger(string path, List<LedgerEntry> entries)
    {
        _path = path;
        _entries = entries;
    }

    public IReadOnlyList<LedgerEntry> Entries => _entries;

    // What the ledger held before this invocation's entry
    public LedgerTotals Before { get; private set; } = LedgerTotals.None;

    public static string DefaultPath =>
        Path.Combine(
            Repository() ?? Directory.GetCurrentDirectory(),
            "tools",
            "Typeshift.Tools.Performance",
            "ledger.json");

    // A missing file is an empty ledger; one that does not parse refuses every live command
    public static Ledger Read(string path)
    {
        if (!File.Exists(path)) return new Ledger(path, []);

        try
        {
            var document = JsonSerializer.Deserialize(File.ReadAllText(path), ResultJsonContext.Default.LedgerDocument)
                ?? throw new JsonException("The ledger is null.");

            return new Ledger(path, [.. document.Entries]) { Before = LedgerTotals.Of(document.Entries) };
        }
        catch (JsonException)
        {
            throw new ConfigurationException(
                $"The ledger at {path} cannot be read. Restore it from git before spending more.");
        }
    }

    // The first call adds the invocation's entry, each later one replaces it
    public void Record(LedgerEntry entry)
    {
        if (_recording) _entries[^1] = entry;
        else _entries.Add(entry);
        _recording = true;

        var json = JsonSerializer.Serialize(new LedgerDocument(_entries), ResultJsonContext.Default.LedgerDocument);
        var temporary = _path + ".tmp";
        File.WriteAllText(temporary, json + Environment.NewLine);
        File.Move(temporary, _path, overwrite: true);
    }

    private static string? Repository()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (; directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Typeshift.slnx")))
                return directory.FullName;

        return null;
    }
}

internal sealed record LedgerDocument(IReadOnlyList<LedgerEntry> Entries);

internal sealed record LedgerEntry(
    DateTimeOffset At,
    string Command,
    string Typeshift,
    string Api,
    IReadOnlyList<string> Models,
    int Requests,
    long InputTokens,
    long CachedInputTokens,
    long OutputTokens,
    int ChargedAtWorstCase,
    decimal? Eur);

internal sealed record LedgerTotals(
    int Requests,
    long InputTokens,
    long CachedInputTokens,
    long OutputTokens,
    decimal Eur)
{
    public static LedgerTotals None { get; } = new(0, 0, 0, 0, 0m);

    public static LedgerTotals Of(IEnumerable<LedgerEntry> entries) =>
        entries.Aggregate(
            None,
            (totals, entry) => new LedgerTotals(
                totals.Requests + entry.Requests,
                totals.InputTokens + entry.InputTokens,
                totals.CachedInputTokens + entry.CachedInputTokens,
                totals.OutputTokens + entry.OutputTokens,
                totals.Eur + (entry.Eur ?? 0m)));
}
