using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Scenarios;

// M7: a caller that asks a sub-agent, three model calls; M8: a triage agent that hands off to billing, two. Self time
// per run is the figure: what Typeshift spends beside the model calls it makes
internal static class AgentScenarios
{
    public static async Task SubAgentAsync(ScenarioContext context, CancellationToken ct)
    {
        var loopback = new LoopbackProvider(context.Time)
        {
            DefaultToolArguments = """{"input":"Where is order A-1001?"}"""
        };
        await using var rig = await context.RigAsync(loopback);
        await using var host = rig.Host<CallerAgent>();

        var run = Variant.Of("Typeshift", token => host.RunAsync(ScenarioContext.Prompt, cancellationToken: token));
        var result = await context.Sampler.SingleAsync(run, ct);
        context.Report.Single("M7", "Sub-agent", "caller, sub-agent, answer", result);
    }

    public static async Task HandoffAsync(ScenarioContext context, CancellationToken ct)
    {
        await using var rig = await context.RigAsync();
        await using var host = rig.Host<TriageAgent>();

        var run = Variant.Of(
            "Typeshift",
            token => host
                .WithConversationId(Guid.CreateVersion7())
                .RunAsync(ScenarioContext.Prompt, cancellationToken: token));

        var result = await context.Sampler.SingleAsync(run, ct);
        context.Report.Single("M8", "Handoff", "triage hands off, billing answers", result);
    }
}
