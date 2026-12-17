using System.Text;
using System.Text.Json;
using Typeshift.Tools.Performance.Configuration;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Budget;

// The spend of every live invocation, committed with the repository, so the lifetime caps hold across sessions. The
// entry of the running invocation is written again after each settle, through a uniquely named temporary file,
// flushed to disk and moved over the old one, so a crash keeps the count. It holds no endpoint, host or key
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

    // A ledger of no entries, for a first invocation that chose its own path; the repository's one is committed
    public static Ledger Empty(string path) => new(path, []);

    // A missing file reads as nothing spent, which would lift the lifetime caps, so it refuses like one that does not
    // parse. An entry without a EUR amount, written before prices were known, is priced from its tokens at the dearest
    // of the current prices, when there are any
    public static Ledger Read(string path, PriceBook? prices = null)
    {
        if (!File.Exists(path))
            throw new ConfigurationException(
                $"The ledger at {path} is missing. Restore it from git before spending more.");

        try
        {
            var document = JsonSerializer.Deserialize(File.ReadAllText(path), ResultJsonContext.Default.LedgerDocument)
                ?? throw new JsonException("The ledger is null.");

            return new Ledger(path, [.. document.Entries]) { Before = LedgerTotals.Of(document.Entries, prices) };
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
        var temporary = $"{_path}.{Guid.NewGuid():N}.tmp";
        using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
        {
            stream.Write(Encoding.UTF8.GetBytes(json + Environment.NewLine));
            stream.Flush(flushToDisk: true);
        }

        try
        {
            File.Move(temporary, _path, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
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

// An invocation's entry names the models it may call: measure live measures one, the smoke calls both
internal static class LedgerEntries
{
    public static LedgerEntry Of(
        string command,
        LiveTarget target,
        string version,
        BudgetTotals totals,
        DateTimeOffset at) =>
        new(
            At: at,
            Command: command,
            Typeshift: version,
            Api: target.Api,
            Models: target.Models,
            Requests: totals.Requests,
            InputTokens: totals.InputTokens,
            CachedInputTokens: totals.CachedInputTokens,
            OutputTokens: totals.OutputTokens,
            ChargedAtWorstCase: totals.ChargedAtWorstCase,
            Eur: totals.Eur);
}

internal sealed record LedgerTotals(
    int Requests,
    long InputTokens,
    long CachedInputTokens,
    long OutputTokens,
    decimal Eur)
{
    public static LedgerTotals None { get; } = new(0, 0, 0, 0, 0m);

    public static LedgerTotals Of(IEnumerable<LedgerEntry> entries, PriceBook? prices = null) =>
        entries.Aggregate(
            None,
            (totals, entry) => new LedgerTotals(
                totals.Requests + entry.Requests,
                totals.InputTokens + entry.InputTokens,
                totals.CachedInputTokens + entry.CachedInputTokens,
                totals.OutputTokens + entry.OutputTokens,
                totals.Eur
                + (entry.Eur
                    ?? prices?.Dearest(entry.Models, entry.InputTokens, entry.CachedInputTokens, entry.OutputTokens)
                    ?? 0m)));
}
