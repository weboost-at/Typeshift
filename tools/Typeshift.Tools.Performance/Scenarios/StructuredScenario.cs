using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;
using Typeshift.Tools.Performance.Smoke;

namespace Typeshift.Tools.Performance.Scenarios;

// M12: a typed answer, GetResponseAsync<T> of Microsoft.Extensions.AI against RunAsync<T>. The loopback answers each
// request with the JSON of an order summary, and the pair compares what both parse
internal static class StructuredScenario
{
    public const string ReflectionNote =
        "plain builds its schema and parses the answer by reflection on each call, as GetResponseAsync<T> does";

    private const string Summary = """{"orderId":"A-1001","status":"shipped"}""";

    public static async Task RunAsync(ScenarioContext context, CancellationToken ct)
    {
        await using var rig = await context.RigAsync();
        await using var host = rig.Host<PlainAgent>();
        var plain = rig.Plain(PlainAgent.Instruction);

        var a = Variant.Reading(
            "plain",
            async token => (await plain.AskAsync<OrderSummary>(ScenarioContext.Prompt, token)).Result,
            Outcome,
            rig.Traffic,
            Prepare);

        var b = Variant.Reading(
            "Typeshift",
            async token => (await host.RunAsync<OrderSummary>(ScenarioContext.Prompt, token)).Result,
            Outcome,
            rig.Traffic,
            Prepare);

        context.Report.Pair(
            "M12",
            "Structured output",
            "GetResponseAsync<T> / RunAsync<T>",
            await context.Sampler.PairAsync(a, b, ct),
            note: ReflectionNote);

        Task Prepare()
        {
            rig.Loopback.Enqueue(LoopbackReply.Answer(Summary));
            return Task.CompletedTask;
        }
    }

    private static RunOutcome Outcome(OrderSummary result) => new(Answer: $"{result.OrderId}: {result.Status}");
}
