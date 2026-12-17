using Microsoft.Extensions.AI;

namespace Typeshift.Tools.Performance.Smoke;

internal sealed record OrderSummary(string OrderId, string Status);

// What several checks read of the library's state: the stored entries and the usage of a response or a span
internal static class SmokeSupport
{
    public const string OneWord = "Reply with one word.";

    public static AgentHost<TAgent> Fresh<TAgent>(this SmokeEnvironment env) where TAgent : Agent =>
        env.Host<TAgent>().WithConversationId(Guid.NewGuid());

    public static IEnumerable<AIContent> Contents(this IEnumerable<ConversationEntry> entries) =>
        entries.SelectMany(entry => entry.Messages).SelectMany(message => message.Contents);

    public static bool Called(this IEnumerable<ConversationEntry> entries, string tool) =>
        entries.Contents().OfType<FunctionCallContent>().Any(call => call.Name == tool);

    public static int Results(this IEnumerable<ConversationEntry> entries, string callName)
    {
        var contents = entries.Contents().ToList();
        var ids = contents
            .OfType<FunctionCallContent>()
            .Where(call => call.Name == callName)
            .Select(call => call.CallId);

        return contents.OfType<FunctionResultContent>().Count(result => ids.Contains(result.CallId));
    }

    // The span's usage tags against the response's usage; both missing is reported, not failed
    public static void RequireUsage(this Findings findings, Observed span, UsageDetails? usage, string what)
    {
        if (usage is { InputTokenCount: { } input, OutputTokenCount: { } output })
            findings.Require(
                span.Tokens("gen_ai.usage.input_tokens") == input
                && span.Tokens("gen_ai.usage.output_tokens") == output,
                $"{what} usage equals the response's");
        else
            findings.Note("usage not reported, so the budget charges worst cases");
    }

    public static bool Inside(this Observed span, Observed ancestor, IReadOnlyList<Observed> spans)
    {
        var parents = spans.ToDictionary(each => each.Id);

        for (var each = span; parents.TryGetValue(each.Parent, out var parent); each = parent)
            if (parent.Id == ancestor.Id) return true;

        return false;
    }
}
