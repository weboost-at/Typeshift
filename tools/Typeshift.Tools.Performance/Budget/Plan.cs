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

    // L1 6 requests and up to 4 more for a tool or a sub-agent, L5 3, L2 and L3 22 each, L4 24: 81, each with
    // measure live's output cap, and the input of the plan's 2.7 rounded up
    public static Plan MeasureLive { get; } = new(
        Live.LiveMeasureCommand.Command,
        81,
        41_000,
        81 * Live.LiveMeasureCommand.OutputPerRequest);

    // Three characters per token, where English runs near four: the estimate errs toward a higher reservation
    public static long WorstInput(IEnumerable<ChatMessage> messages, ChatOptions? options)
    {
        var characters = messages.Sum(message => message.Contents.Sum(Length)) + Length(options);

        return (characters + CharactersPerToken - 1) / CharactersPerToken + Overhead;
    }

    // The worst case of the plan at the prices of each model it calls, or none without prices
    public decimal? Eur(PriceBook? prices, string model) => prices?.For(model)?.Cost(InputTokens, 0, OutputTokens);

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
