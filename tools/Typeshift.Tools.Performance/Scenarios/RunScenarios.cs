using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Scenarios;

// M1: a run without tools against the same question asked through Microsoft.Extensions.AI alone; M2: the same run with
// a stored conversation against the run without one, so the difference is what storing costs
internal static class RunScenarios
{
    public static async Task RunAsync(ScenarioContext context, CancellationToken ct)
    {
        await using var rig = await context.RigAsync();
        await using var host = rig.Host<PlainAgent>();
        var plain = rig.Plain(PlainAgent.Instruction);

        var a = Variant.Answering("plain", token => plain.AskAsync(ScenarioContext.Prompt, token), rig.Traffic);
        var b = Variant.Answering(
            "Typeshift",
            token => host.RunAsync(ScenarioContext.Prompt, cancellationToken: token),
            rig.Traffic);
        context.Report.Pair("M1", "A run, no tools", "plain / Typeshift", await context.Sampler.PairAsync(a, b, ct));

        var stored = Variant.Answering(
            "stored",
            token => host
                .WithConversationId(Guid.CreateVersion7())
                .RunAsync(ScenarioContext.Prompt, cancellationToken: token),
            rig.Traffic);

        context.Report.Pair(
            "M2",
            "A run with a conversation",
            "no conversation / conversation",
            await context.Sampler.PairAsync(b, stored, ct));
    }
}
