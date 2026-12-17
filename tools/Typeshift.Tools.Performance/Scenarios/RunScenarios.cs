using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Scenarios;

// M1: a run without tools against the same question asked through Microsoft.Extensions.AI alone; M2: the same question
// as the first turn of a conversation, kept in a list the app holds against kept in Typeshift's store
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

        List<ChatMessage> messages = [];
        var conversation = Guid.Empty;

        var kept = Variant.Answering(
            "plain",
            token => plain.ConverseAsync(messages, ScenarioContext.Prompt, token),
            rig.Traffic,
            () =>
            {
                messages = [];
                return Task.CompletedTask;
            });

        var stored = Variant.Answering(
            "Typeshift",
            token => host
                .WithConversationId(conversation)
                .RunAsync(ScenarioContext.Prompt, cancellationToken: token),
            rig.Traffic,
            () =>
            {
                conversation = Guid.CreateVersion7();
                return Task.CompletedTask;
            });

        context.Report.Pair(
            "M2",
            "A run with a conversation",
            "plain list / conversation",
            await context.Sampler.PairAsync(kept, stored, ct));
    }
}
