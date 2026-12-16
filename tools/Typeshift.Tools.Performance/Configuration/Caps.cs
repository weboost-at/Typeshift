using System.Globalization;

namespace Typeshift.Tools.Performance.Configuration;

// What an invocation and the ledger may spend. A variable can only lower a default: the stricter one wins
internal sealed record Caps(
    int OutputPerRequest = 512,
    int Concurrency = 4,
    int Requests = 300,
    long InputTokens = 150_000,
    long OutputTokens = 40_000,
    long LifetimeInputTokens = 800_000,
    long LifetimeOutputTokens = 200_000,
    decimal RunEur = 1.00m,
    decimal BudgetEur = 4.00m,
    Prices? Prices = null)
{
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

    public string Describe() =>
        FormattableString.Invariant(
            $"{OutputPerRequest:N0} output tokens per request, {Concurrency} in flight, {Requests:N0} requests, ")
        + FormattableString.Invariant(
            $"{InputTokens:N0} input and {OutputTokens:N0} output tokens per run, {LifetimeInputTokens:N0} input and ")
        + FormattableString.Invariant($"{LifetimeOutputTokens:N0} output tokens in the ledger")
        + (Prices is null
            ? "; prices unknown"
            : FormattableString.Invariant($", {RunEur:0.00} EUR per run and {BudgetEur:0.00} EUR in the ledger"));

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

    private static Prices? ReadPrices(Func<string, string?> variable)
    {
        var input = Eur(variable, "TYPESHIFT_LIVE_PRICE_INPUT");
        var output = Eur(variable, "TYPESHIFT_LIVE_PRICE_OUTPUT");

        return (input, output) switch
        {
            (null, null) => null,
            ({ } inPrice, { } outPrice) => new Prices(
                inPrice,
                outPrice,
                Eur(variable, "TYPESHIFT_LIVE_PRICE_CACHED") ?? inPrice),
            _ => throw new ConfigurationException(
                "Set TYPESHIFT_LIVE_PRICE_INPUT and TYPESHIFT_LIVE_PRICE_OUTPUT together, or neither.")
        };
    }
}

// EUR per million tokens
internal sealed record Prices(decimal Input, decimal Output, decimal Cached)
{
    public decimal Cost(long input, long cached, long output) =>
        ((input - cached) * Input + cached * Cached + output * Output) / 1_000_000m;
}
