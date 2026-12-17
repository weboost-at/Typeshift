using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Scenarios;

namespace Typeshift.Tools.Performance.Smoke;

// resume and compaction: what a conversation keeps between runs
internal static class ConversationChecks
{
    // Enough stored history to pass the compacting agent's maximum of 400 estimated tokens
    private const int SeededEntries = 16;

    public static IReadOnlyList<SmokeCheck> All { get; } =
    [
        new("resume", 2, 600, SmokeCheck.OneWordOutput, true, ResumeAsync),
        new("compaction", 2, 1_700, 160, false, CompactionAsync)
    ];

    private static async Task<SmokeOutcome> ResumeAsync(SmokeRun run)
    {
        run.Env.Script(
            LoopbackReply.Answer("Noted."),
            LoopbackReply.Answer("Your order number is A-1001."));

        var host = run.Env.Fresh<SmokeAgent>();
        await host.RunAsync("My order number is A-1001. Just say noted.", run.Ct);
        var second = await host.RunAsync(
            run.Prompt("What order number did I give you? Answer with the number.",
                "Repeat the order number I gave you in my first message, and nothing else."),
            run.Ct);

        var entries = await host.LoadConversationAsync(run.Ct);
        var findings = new Findings();
        findings.Require(entries.Count(entry => entry.EndsRun) == 2, "the entries count two runs");

        var chats = run.Scope.Of("chat");
        if (chats.Count == 2 && chats[0].Tokens("gen_ai.usage.input_tokens") is { } one
            && chats[1].Tokens("gen_ai.usage.input_tokens") is { } two)
            findings.Require(two > one, "the second request carried the first run's history");
        else
            findings.Note($"{chats.Count} chat spans with usage, so the history's tokens were not compared");

        if (findings.Any) return findings.ToOutcome();

        return second.Text.Contains("1001", StringComparison.Ordinal)
            ? SmokeOutcome.Pass("the number of turn 1 appears in turn 2; the entries count two runs")
            : SmokeOutcome.Inconclusive("the answer of turn 2 did not repeat the number");
    }

    private static async Task<SmokeOutcome> CompactionAsync(SmokeRun run)
    {
        run.Env.Script(
            LoopbackReply.Answer("The customer asked about orders."),
            LoopbackReply.Answer("You asked where order A-0 is."));

        var id = Guid.NewGuid();
        var host = run.Env.Host<SmokeCompactingAgent>().WithConversationId(id);
        await Seeds.StoreAsync(run.Env.Store, id, SeededEntries, run.Env.Time, run.Ct);

        await host.RunAsync("What did I ask first? One sentence.", run.Ct);

        var entries = await host.LoadConversationAsync(run.Ct);
        var chats = run.Scope.Of("chat");

        var findings = new Findings();
        findings.Require(entries.Any(entry => entry.IsSummary), "an IsSummary entry exists");
        findings.Require(chats.Count == 2, "a chat span for the summary call and one for the answer");
        if (chats.Count == 2 && chats[^1].Tokens("gen_ai.usage.input_tokens") is { } input)
            findings.Require(
                input < SmokeCompactingAgent.MaxInputTokens,
                $"the answering call's {input} input tokens are below the maximum");
        else
            findings.Note("usage not reported for the answering call");

        findings.Require(run.Scope.Lines.Any(line => line.Name == "Compacted"), "the Compacted log line");

        return findings.ToOutcome();
    }
}
