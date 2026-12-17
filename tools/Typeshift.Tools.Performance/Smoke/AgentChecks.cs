using Typeshift.Tools.Performance.Agents;

namespace Typeshift.Tools.Performance.Smoke;

// sub-agent and handoff: what a run that reaches a second agent shows in its spans and entries
internal static class AgentChecks
{
    public static IReadOnlyList<SmokeCheck> All { get; } =
    [
        new("sub-agent", 3, 1_000, SmokeCheck.OneWordOutput, true, SubAgentAsync),
        new("handoff", 2, 600, SmokeCheck.OneWordOutput, true, HandoffAsync)
    ];

    private static async Task<SmokeOutcome> SubAgentAsync(SmokeRun run)
    {
        run.Env.ToolArguments("""{"input":"Where is order A-1001?"}""");

        var response = await run.Env.Fresh<SmokeCallerAgent>().RunAsync(
            run.Prompt(
                "Ask the order agent where order A-1001 is, then tell me.",
                "Use your order agent tool now to ask where order A-1001 is. Do not answer before it replied."),
            run.Ct);

        var spans = run.Scope.Spans;
        var agents = run.Scope.Of("invoke_agent");
        if (agents.Count < 2) return SmokeOutcome.Inconclusive("the model did not call the sub-agent");

        var findings = new Findings();
        findings.Expect(agents.Count == 2, "two invoke_agent spans");

        var (caller, sub) = Nested(agents, spans);
        findings.Require(sub is not null, "the sub-agent's span is under the caller's");
        if (sub is null) return findings.ToOutcome();
        findings.Require(
            spans.Any(span => span.Operation == "chat" && span.Parent == sub!.Id && span.Name.Length > "chat ".Length),
            "the sub-agent's chat span names its model");

        var chatInput = run.Scope.Of("chat").Select(span => span.Tokens("gen_ai.usage.input_tokens")).ToList();
        if (caller.Tokens("gen_ai.usage.input_tokens") is { } total && chatInput.All(count => count is not null))
            findings.Require(total == chatInput.Sum(), "the caller's usage includes the sub-agent's");
        else
            findings.Note("usage not reported");

        findings.Require(response.Text.Length > 0, "the caller answered");

        return findings.ToOutcome();
    }

    private static async Task<SmokeOutcome> HandoffAsync(SmokeRun run)
    {
        run.Env.ToolArguments("{}");

        var host = run.Env.Fresh<SmokeTriageAgent>();
        await host.RunAsync(
            run.Prompt(
                "I have a question about my invoice.",
                "Hand this conversation to billing with your handoff tool now: I have a question about my invoice."),
            run.Ct);

        var agents = run.Scope.Of("invoke_agent");
        if (agents.Count < 2) return SmokeOutcome.Inconclusive("the model did not hand off");

        var entries = await host.LoadConversationAsync(run.Ct);
        var billing = run.Env.Host<SmokeBillingAgent>().Agent.Name;

        var findings = new Findings();
        findings.Require(
            entries.LastOrDefault(entry => entry.EndsRun)?.Agent == billing,
            "the last answer names billing");
        findings.Require(
            Nested(agents, run.Scope.Spans).Inner is not null,
            "a second invoke_agent span inside the first");

        return findings.ToOutcome();
    }

    // The invoke_agent span that holds another, and that other one, null when none holds another
    private static (Observed Outer, Observed? Inner) Nested(
        IReadOnlyList<Observed> agents,
        IReadOnlyList<Observed> spans)
    {
        foreach (var outer in agents)
            foreach (var inner in agents)
                if (inner.Id != outer.Id && inner.Inside(outer, spans)) return (outer, inner);

        return (agents[0], null);
    }
}
