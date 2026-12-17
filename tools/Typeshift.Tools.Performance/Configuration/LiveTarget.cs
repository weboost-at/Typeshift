namespace Typeshift.Tools.Performance.Configuration;

// The real provider a live command calls, read from TYPESHIFT_LIVE_*. Only the guard and the client factory read the
// endpoint and the key: nothing prints either, and Describe names the API shape, the model and where the key comes from
internal sealed record LiveTarget(
    Uri Endpoint,
    string Api,
    string Model,
    string? SecondModel,
    string? SummaryModel,
    string? ApiKey)
{
    public const string OpenAi = "openai";

    // The placeholder the client sends in proxy mode, which the cloud proxy replaces with the saved key
    public const string ProxyKey = "proxy-injected";

    public static IReadOnlyList<(string Name, string Meaning)> Variables { get; } =
    [
        ("TYPESHIFT_LIVE_ENDPOINT", "The API's base URL, https, such as https://api.example.com/v1. Required"),
        ("TYPESHIFT_LIVE_API", "The API shape: openai (Chat Completions), the default and the one this tool builds"),
        ("TYPESHIFT_LIVE_MODEL", "The model every check uses. Required: the tool never guesses one"),
        ("TYPESHIFT_LIVE_MODEL_2", "A second model: the model policy's fallback, and measure live's with --model 2"),
        ("TYPESHIFT_LIVE_SUMMARY_MODEL", "The model of the compaction check. Optional"),
        ("TYPESHIFT_LIVE_KEY_SOURCE", "proxy (the default: the proxy injects the key) or env"),
        ("TYPESHIFT_LIVE_API_KEY", "The key, read only with TYPESHIFT_LIVE_KEY_SOURCE=env"),
        ("TYPESHIFT_LIVE_LEDGER", "The spend ledger's path, tools/Typeshift.Tools.Performance/ledger.json by default"),
        ("TYPESHIFT_LIVE_MAX_OUTPUT_PER_REQUEST", "Output tokens per request, at most 512"),
        ("TYPESHIFT_LIVE_CONCURRENCY", "Requests in flight, at most 4"),
        ("TYPESHIFT_LIVE_MAX_REQUESTS", "Requests per invocation, at most 5,000"),
        ("TYPESHIFT_LIVE_MAX_INPUT_TOKENS", "Input tokens per invocation, at most 40,000,000"),
        ("TYPESHIFT_LIVE_MAX_OUTPUT_TOKENS", "Output tokens per invocation, at most 4,000,000"),
        ("TYPESHIFT_LIVE_LIFETIME_INPUT_TOKENS", "Input tokens in the ledger, at most 200,000,000"),
        ("TYPESHIFT_LIVE_LIFETIME_OUTPUT_TOKENS", "Output tokens in the ledger, at most 20,000,000"),
        ("TYPESHIFT_LIVE_PRICE_INPUT", "EUR per million input tokens of TYPESHIFT_LIVE_MODEL, such as 0.066"),
        ("TYPESHIFT_LIVE_PRICE_OUTPUT", "EUR per million output tokens of TYPESHIFT_LIVE_MODEL"),
        ("TYPESHIFT_LIVE_PRICE_CACHED", "EUR per million cached input tokens of TYPESHIFT_LIVE_MODEL, else input's"),
        ("TYPESHIFT_LIVE_PRICE_INPUT_2", "EUR per million input tokens of TYPESHIFT_LIVE_MODEL_2"),
        ("TYPESHIFT_LIVE_PRICE_OUTPUT_2", "EUR per million output tokens of TYPESHIFT_LIVE_MODEL_2"),
        ("TYPESHIFT_LIVE_PRICE_CACHED_2", "EUR per million cached input tokens of model 2, else input's"),
        ("TYPESHIFT_LIVE_RUN_CAP_EUR", "EUR per invocation, at most 5.00"),
        ("TYPESHIFT_LIVE_BUDGET_EUR", "EUR in the ledger, at most 21.00")
    ];

    public static LiveTarget Read(Func<string, string?> variable)
    {
        var endpoint = Given(variable("TYPESHIFT_LIVE_ENDPOINT"));
        var model = Given(variable("TYPESHIFT_LIVE_MODEL"));

        string[] missing =
        [
            .. endpoint is null ? ["TYPESHIFT_LIVE_ENDPOINT"] : Array.Empty<string>(),
            .. model is null ? ["TYPESHIFT_LIVE_MODEL"] : Array.Empty<string>()
        ];

        if (missing.Length > 0)
            throw new ConfigurationException(
                $"Missing configuration: set {string.Join(" and ", missing)}. dry-run lists every variable.");

        return new LiveTarget(
            Endpoint: Https(endpoint!),
            Api: Shape(Given(variable("TYPESHIFT_LIVE_API"))),
            Model: model!,
            SecondModel: Given(variable("TYPESHIFT_LIVE_MODEL_2")),
            SummaryModel: Given(variable("TYPESHIFT_LIVE_SUMMARY_MODEL")),
            ApiKey: Key(Given(variable("TYPESHIFT_LIVE_KEY_SOURCE")), variable));
    }

    public string Credential => ApiKey ?? ProxyKey;

    // The models an invocation may call, each of which a spending one must have prices for
    public IReadOnlyList<string> Models =>
        [.. new[] { Model, SecondModel }.OfType<string>().Distinct(StringComparer.Ordinal)];

    // The one model an invocation of measure live measures: TYPESHIFT_LIVE_MODEL, or with --model 2 the second
    public LiveTarget Selected(int model) =>
        model switch
        {
            1 => this with { SecondModel = null },
            _ => this with
            {
                Model = SecondModel
                    ?? throw new ConfigurationException("--model 2 needs TYPESHIFT_LIVE_MODEL_2."),
                SecondModel = null
            }
        };

    public string Describe() =>
        $"the {Api} API shape, model {Model}, key: "
        + (ApiKey is null ? "injected by the proxy" : "TYPESHIFT_LIVE_API_KEY (set, hidden)");

    // A record prints its members, the endpoint and the key among them
    public override string ToString() => Describe();

    private static string? Given(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static Uri Https(string endpoint) =>
        Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
            ? uri
            : throw new ConfigurationException(
                "TYPESHIFT_LIVE_ENDPOINT must be an https URL, such as https://api.example.com/v1.");

    private static string Shape(string? api) =>
        api is null || string.Equals(api, OpenAi, StringComparison.OrdinalIgnoreCase)
            ? OpenAi
            : throw new ConfigurationException(
                "TYPESHIFT_LIVE_API must be openai, the one API shape this tool builds.");

    private static string? Key(string? source, Func<string, string?> variable) =>
        source?.ToLowerInvariant() switch
        {
            null or "proxy" => null,
            "env" => Given(variable("TYPESHIFT_LIVE_API_KEY"))
                ?? throw new ConfigurationException(
                    "TYPESHIFT_LIVE_KEY_SOURCE=env needs TYPESHIFT_LIVE_API_KEY, or leave the key to the proxy."),
            _ => throw new ConfigurationException("TYPESHIFT_LIVE_KEY_SOURCE must be proxy or env.")
        };
}
