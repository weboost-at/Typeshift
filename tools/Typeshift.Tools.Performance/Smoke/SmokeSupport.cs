using Microsoft.Extensions.AI;

namespace Typeshift.Tools.Performance.Smoke;

internal sealed record OrderSummary(string OrderId, string Status);

// What several checks read of the library's state: the stored entries and the usage of a response or a span
internal static class SmokeSupport
{
    public const string OneWord = "Reply with one word.";

    extension(SmokeEnvironment env)
    {
        public AgentHost<TAgent> Fresh<TAgent>() where TAgent : Agent =>
            env.Host<TAgent>().WithConversationId(Guid.NewGuid());
    }

    extension(IEnumerable<ConversationEntry> entries)
    {
        public IEnumerable<AIContent> Contents() =>
            entries.SelectMany(entry => entry.Messages).SelectMany(message => message.Contents);

        public bool Called(string tool) =>
            entries.Contents().OfType<FunctionCallContent>().Any(call => call.Name == tool);

        public int Results(string callName)
        {
            var contents = entries.Contents().ToList();
            var ids = contents
                .OfType<FunctionCallContent>()
                .Where(call => call.Name == callName)
                .Select(call => call.CallId);

            return contents.OfType<FunctionResultContent>().Count(result => ids.Contains(result.CallId));
        }
    }

    extension(Findings findings)
    {
        // An empty answer is the library's failure unless the model decided it: it reported reasoning tokens, or its
        // output reached the cap of the check
        public void RequireAnswer(string text, UsageDetails? usage, int outputCap, string fact) =>
            findings.RequireUnlessDecided(text.Length > 0, usage, outputCap, fact);

        // A condition the model's output decides: inconclusive when the model reasoned or ran into the output cap,
        // since the text it left is then not what the prompt asked for; else the library's failure
        public void RequireUnlessDecided(bool condition, UsageDetails? usage, int outputCap, string fact)
        {
            if (condition || !(usage?.ReasoningTokenCount > 0 || usage?.OutputTokenCount >= outputCap))
                findings.Require(condition, fact);
            else
                findings.Expect(
                    false,
                    FormattableString.Invariant($"{fact}: {usage.OutputTokenCount} output tokens of a cap of ")
                    + FormattableString.Invariant($"{outputCap}, {usage.ReasoningTokenCount ?? 0} of them reasoning"));
        }

        // The span's usage tags against the response's usage; both missing is reported, not failed
        public void RequireUsage(Observed span, UsageDetails? usage, string what)
        {
            if (usage is { InputTokenCount: { } input, OutputTokenCount: { } output })
                findings.Require(
                    span.Tokens("gen_ai.usage.input_tokens") == input
                    && span.Tokens("gen_ai.usage.output_tokens") == output,
                    $"{what} usage equals the response's");
            else
                findings.Note("usage not reported, so the budget charges worst cases");
        }
    }

    extension(Observed span)
    {
        public bool Inside(Observed ancestor, IReadOnlyList<Observed> spans)
        {
            var parents = spans.ToDictionary(each => each.Id);

            for (var each = span; parents.TryGetValue(each.Parent, out var parent); each = parent)
                if (parent.Id == ancestor.Id) return true;

            return false;
        }
    }
}
