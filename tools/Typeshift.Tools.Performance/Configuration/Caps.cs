using System.Globalization;
using Typeshift.Tools.Performance.Smoke;

namespace Typeshift.Tools.Performance.Configuration;

// What an invocation and the ledger may spend. A variable can only lower a default: the stricter one wins. The EUR caps
// bind a spending invocation, which needs the prices of the models it calls; the token caps only stop a runaway
internal sealed record Caps(
    int OutputPerRequest = 512,
    int Concurrency = 4,
    int Requests = 5_000,
    long InputTokens = 40_000_000,
    long OutputTokens = 4_000_000,
    long LifetimeInputTokens = 200_000_000,
    long LifetimeOutputTokens = 20_000_000,
    decimal RunEur = 5.00m,
    decimal BudgetEur = 21.00m,
    PriceBook? Prices = null)
{
    private const decimal MinimumPrice = 0.001m;

    // The variable of each model that prices can name, and the ending of its price variables
    private static readonly (string Model, string Suffix)[] PricedModels =
    [
        ("TYPESHIFT_LIVE_MODEL", ""),
        ("TYPESHIFT_LIVE_MODEL_2", "_2")
    ];

    public static Caps Read(Func<string, string?> variable)
    {
        var defaults = new Caps();

        return new Caps(
            OutputPerRequest: (int)Lower(variable, "TYPESHIFT_LIVE_MAX_OUTPUT_PER_REQUEST", defaults.OutputPerRequest),
            Concurrency: (int)Lower(variable, "TYPESHIFT_LIVE_CONCURRENCY", defaults.Concurrency),
            Requests: (int)Lower(variable, "TYPESHIFT_LIVE_MAX_REQUESTS", defaults.Requests),
            InputTokens: Lower(variable, "TYPESHIFT_LIVE_MAX_INPUT_TOKENS", defaults.InputTokens),
            OutputTokens: Lower(variable, "TYPESHIFT_LIVE_MAX_OUTPUT_TOKENS", defaults.OutputTokens),
            LifetimeInputTokens: Lower(variable, "TYPESHIFT_LIVE_LIFETIME_INPUT_TOKENS", defaults.LifetimeInputTokens),
            LifetimeOutputTokens: Lower(
                variable,
                "TYPESHIFT_LIVE_LIFETIME_OUTPUT_TOKENS",
                defaults.LifetimeOutputTokens),
            RunEur: Math.Min(Eur(variable, "TYPESHIFT_LIVE_RUN_CAP_EUR") ?? defaults.RunEur, defaults.RunEur),
            BudgetEur: Math.Min(Eur(variable, "TYPESHIFT_LIVE_BUDGET_EUR") ?? defaults.BudgetEur, defaults.BudgetEur),
            Prices: ReadPrices(variable));
    }

    // A spending invocation refuses before its first request unless every model it calls has its prices
    public Caps Require(params IEnumerable<string> models)
    {
        var unpriced = models.Where(model => Prices?.For(model) is null).ToList();

        return unpriced.Count == 0
            ? this
            : throw new ConfigurationException(
                $"Spending needs the prices of model {string.Join(" and ", unpriced)}: set "
                + "TYPESHIFT_LIVE_PRICE_INPUT, _OUTPUT and _CACHED for TYPESHIFT_LIVE_MODEL, and the same ending in _2 "
                + "for TYPESHIFT_LIVE_MODEL_2.");
    }

    public string Describe() =>
        FormattableString.Invariant(
            $"{OutputPerRequest:N0} output tokens per request, {Concurrency} in flight, {Requests:N0} requests, ")
        + FormattableString.Invariant(
            $"{InputTokens:N0} input and {OutputTokens:N0} output tokens per run, {LifetimeInputTokens:N0} input and ")
        + FormattableString.Invariant($"{LifetimeOutputTokens:N0} output tokens in the ledger")
        + FormattableString.Invariant($", {RunEur:0.00} EUR per run and {BudgetEur:0.00} EUR in the ledger")
        + (Prices is null ? "; prices unknown, so nothing can be spent" : $"; prices: {Prices.Describe()}");

    private static long Lower(Func<string, string?> variable, string name, long cap) =>
        variable(name) switch
        {
            null or "" => cap,
            var given when long.TryParse(given, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                && value > 0 => Math.Min(value, cap),
            _ => throw new ConfigurationException($"{name} must be a whole number above 0.")
        };

    private static decimal? Eur(Func<string, string?> variable, string name) =>
        variable(name) switch
        {
            null or "" => null,
            var given when decimal.TryParse(
                    given,
                    NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out var value) => value,
            _ => throw new ConfigurationException($"{name} must be a number of EUR with a decimal point, such as 0.40.")
        };

    private static PriceBook? ReadPrices(Func<string, string?> variable)
    {
        var models = new List<(string Model, Prices Prices)>();
        foreach (var (name, suffix) in PricedModels)
        {
            if (ReadPrices(variable, suffix) is not { } prices) continue;

            var model = variable(name)?.Trim();
            if (string.IsNullOrEmpty(model))
            {
                throw new ConfigurationException(
                    $"TYPESHIFT_LIVE_PRICE_INPUT{suffix} prices {name}, which is not set.");
            }

            if (models.Any(each => string.Equals(each.Model, model, StringComparison.Ordinal)))
                throw new ConfigurationException($"{name} and an earlier model variable both name {model}.");

            models.Add((model, prices));
        }

        return models.Count == 0 ? null : new PriceBook(models);
    }

    // A price of 0, or one given per token, would let the EUR caps never bind
    private static decimal Floor(decimal price, string name) =>
        price >= MinimumPrice
            ? price
            : throw new ConfigurationException($"{name} is EUR per million tokens and at least {MinimumPrice}.");

    private static decimal Above(decimal price, string name) =>
        price > 0 ? price : throw new ConfigurationException($"{name} is EUR per million tokens and above 0.");

    private static Prices? ReadPrices(Func<string, string?> variable, string suffix)
    {
        var input = Eur(variable, $"TYPESHIFT_LIVE_PRICE_INPUT{suffix}");
        var output = Eur(variable, $"TYPESHIFT_LIVE_PRICE_OUTPUT{suffix}");

        return (input, output) switch
        {
            (null, null) => null,
            ({ } inPrice, { } outPrice) => new Prices(
                Floor(inPrice, $"TYPESHIFT_LIVE_PRICE_INPUT{suffix}"),
                Floor(outPrice, $"TYPESHIFT_LIVE_PRICE_OUTPUT{suffix}"),
                Eur(variable, $"TYPESHIFT_LIVE_PRICE_CACHED{suffix}") is { } cached
                    ? Above(cached, $"TYPESHIFT_LIVE_PRICE_CACHED{suffix}")
                    : inPrice),
            _ => throw new ConfigurationException(
                $"Set TYPESHIFT_LIVE_PRICE_INPUT{suffix} and TYPESHIFT_LIVE_PRICE_OUTPUT{suffix} together, or neither.")
        };
    }
}

// EUR per million tokens
internal sealed record Prices(decimal Input, decimal Output, decimal Cached)
{
    public decimal Cost(long input, long cached, long output) =>
        ((input - cached) * Input + cached * Cached + output * Output) / 1_000_000m;

    public override string ToString() =>
        FormattableString.Invariant($"{Input} input, {Cached} cached and {Output} output EUR per million");
}

// The prices of each model by its id. A request is priced by the model it names; an amount that names no one model,
// such as a ledger entry written before prices were per model, at the dearest, so that a balance errs high
internal sealed class PriceBook(IReadOnlyList<(string Model, Prices Prices)> models)
{
    // The smoke's check of a model nobody serves has no prices of its own: it is charged at the dearest model's
    public Prices? For(string? model) =>
        string.Equals(model, SmokeEnvironment.UnknownModel, StringComparison.Ordinal)
            ? models.MaxBy(priced => priced.Prices.Cost(1_000_000, 0, 1_000_000)).Prices
            : models.FirstOrDefault(priced => string.Equals(priced.Model, model, StringComparison.Ordinal)).Prices;

    // An entry that names a model the book does not hold is charged at a ceiling of 1 EUR per million input tokens
    // and 4 per million output
    public decimal Dearest(IEnumerable<string> entryModels, long input, long cached, long output) =>
        entryModels.Any(model => models.All(priced => !string.Equals(priced.Model, model, StringComparison.Ordinal)))
            ? new Prices(Input: 1m, Output: 4m, Cached: 1m).Cost(input, cached, output)
            : models.Max(priced => priced.Prices.Cost(input, cached, output));

    public string Describe() => string.Join("; ", models.Select(priced => $"{priced.Model} at {priced.Prices}"));
}
