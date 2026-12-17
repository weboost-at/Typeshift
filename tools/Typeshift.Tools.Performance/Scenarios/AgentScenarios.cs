using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;
using Typeshift.Tools.Performance.Plain;

namespace Typeshift.Tools.Performance.Scenarios;

// M7: a caller that asks a sub-agent, three model calls, against a tool of the function-invoking loop that runs a
// second plain pipeline; M8: a triage agent that hands off to billing, two, which has no plain counterpart. Self time
// per run is the figure: what is spent beside the model calls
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

        var sub = rig.Plain(PlainAgent.Instruction);
        var plain = rig.Plain(
            "Ask the order agent about the customer's order, then answer in one short sentence.",
            [PlainSubAgent.Order(sub)]);

        var a = Variant.Answering("plain", token => plain.AskAsync(ScenarioContext.Prompt, token), rig.Traffic);
        var b = Variant.Answering(
            "Typeshift",
            token => host.RunAsync(ScenarioContext.Prompt, cancellationToken: token),
            rig.Traffic);

        context.Report.Pair(
            "M7",
            "Sub-agent",
            "FICC and a second pipeline / UseAgent",
            await context.Sampler.PairAsync(a, b, ct));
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
        context.Report.Single("M8", "Handoff", "Typeshift only: triage hands off, billing answers", result);
    }
}
