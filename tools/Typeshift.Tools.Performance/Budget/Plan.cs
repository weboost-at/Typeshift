using System.Globalization;
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Configuration;
using Typeshift.Tools.Performance.Smoke;

namespace Typeshift.Tools.Performance.Budget;

// What a command may spend at worst: its requests, their worst input and their output caps
internal sealed record Plan(string Command, int Requests, long InputTokens, long OutputTokens)
{
    private const int CharactersPerToken = 3;
    private const int Overhead = 100;

    public static Plan Smoke => SmokeCatalog.Plan;

    // The rows of LiveSizes, each with its model calls and its input, and measure live's output cap for each request
    public static Plan MeasureLive { get; } = new(
        Live.LiveMeasureCommand.Command,
        Live.LiveSizes.Requests,
        Live.LiveSizes.InputTokens,
        (long)Live.LiveSizes.Requests * Live.LiveMeasureCommand.OutputPerRequest);

    // The rows of one id alone, which measure live runs without T1, or none for an id it does not run
    public static Plan? MeasureLiveRow(string id) =>
        Live.LiveSizes.Only(id) is { Count: > 0 } rows
            ? new(
                $"{Live.LiveMeasureCommand.Command} {id}",
                rows.Sum(row => row.Requests),
                rows.Sum(row => (long)row.Requests * row.InputPerRequest),
                (long)rows.Sum(row => row.Requests) * Live.LiveMeasureCommand.OutputPerRequest)
            : null;

    // Three characters per token, where English runs near four: the estimate errs toward a higher reservation
    public static long WorstInput(IEnumerable<ChatMessage> messages, ChatOptions? options)
    {
        var characters = messages.Sum(message => message.Contents.Sum(Length)) + Length(options);

        return (characters + CharactersPerToken - 1) / CharactersPerToken + Overhead;
    }

    // The worst case of the plan at the prices of each model it calls, or none without prices
    public decimal? Eur(PriceBook? prices, string model) => prices?.For(model)?.Cost(InputTokens, 0, OutputTokens);

    // The first cap the plan's worst case passes, at the dearest model it calls, or none: dry-run fails on it, and a
    // live command refuses before its first request. The ledger's caps count what earlier invocations spent
    public string? Refusal(Caps caps, IEnumerable<string> models, LedgerTotals ledger)
    {
        var worst = models.Select(model => Eur(caps.Prices, model)).Max();
        var left = caps.BudgetEur - ledger.Eur;
        var inputLeft = caps.LifetimeInputTokens - ledger.InputTokens;
        var outputLeft = caps.LifetimeOutputTokens - ledger.OutputTokens;

        return worst switch
        {
            _ when Requests > caps.Requests =>
                Invariant($"{Requests:N0} requests pass the cap of {caps.Requests:N0}"),
            _ when InputTokens > caps.InputTokens =>
                Invariant($"{InputTokens:N0} input tokens at worst pass the cap of {caps.InputTokens:N0}"),
            _ when OutputTokens > caps.OutputTokens =>
                Invariant($"{OutputTokens:N0} output tokens at worst pass the cap of {caps.OutputTokens:N0}"),
            _ when InputTokens > inputLeft => Invariant(
                $"{InputTokens:N0} input tokens at worst pass the {Math.Max(0, inputLeft):N0} the ledger has left"),
            _ when OutputTokens > outputLeft => Invariant(
                $"{OutputTokens:N0} output tokens at worst pass the {Math.Max(0, outputLeft):N0} the ledger has left"),
            null => null,
            _ when worst > caps.RunEur =>
                Invariant($"{worst:0.0000} EUR at worst passes the run cap of {caps.RunEur:0.00} EUR"),
            _ when worst > left => Invariant(
                $"{worst:0.0000} EUR at worst passes the {Math.Max(0, left):0.0000} EUR the ledger has left"),
            _ => null
        };
    }

    public string Describe(PriceBook? prices, IEnumerable<string> models)
    {
        var eur = string.Concat(models.Select(model => Eur(prices, model) is { } cost
            ? string.Create(CultureInfo.InvariantCulture, $", {cost:0.0000} EUR at the prices of {model}")
            : $", no prices for {model}"));

        return string.Create(
            CultureInfo.InvariantCulture,
            $"This plan calls the provider {Requests:N0} times and may use up to {InputTokens:N0} input and "
            + $"{OutputTokens:N0} output tokens{eur}.");
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static long Length(AIContent content) =>
        content switch
        {
            TextContent text => text.Text.Length,
            TextReasoningContent reasoning => reasoning.Text.Length,
            FunctionCallContent call => call.Name.Length + Length(call.Arguments),
            FunctionResultContent result => result.Result?.ToString()?.Length ?? 0,
            _ => 0
        };

    private static long Length(IDictionary<string, object?>? arguments) =>
        arguments?.Sum(argument => argument.Key.Length + (argument.Value?.ToString()?.Length ?? 0)) ?? 0;

    private static long Length(ChatOptions? options) =>
        options is null
            ? 0
            : (options.Instructions?.Length ?? 0)
                + (options.Tools?.Sum(Length) ?? 0)
                + (options.ResponseFormat is ChatResponseFormatJson { Schema: { } schema }
                    ? schema.GetRawText().Length
                    : 0);

    private static long Length(AITool tool) =>
        tool switch
        {
            AIFunctionDeclaration function => function.Name.Length
                + function.Description.Length
                + function.JsonSchema.GetRawText().Length,
            _ => tool.Name.Length
        };
}
