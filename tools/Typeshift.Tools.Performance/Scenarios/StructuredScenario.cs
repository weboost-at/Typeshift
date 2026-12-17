using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;
using Typeshift.Tools.Performance.Smoke;

namespace Typeshift.Tools.Performance.Scenarios;

// M12: a typed answer, GetResponseAsync<T> of Microsoft.Extensions.AI against RunAsync<T>. The loopback answers each
// request with the JSON of an order summary, and the pair compares what both parse
internal static class StructuredScenario
{
    private const string Summary = """{"orderId":"A-1001","status":"shipped"}""";

    public static async Task RunAsync(ScenarioContext context, CancellationToken ct)
    {
        await using var rig = await context.RigAsync();
        await using var host = rig.Host<PlainAgent>();
        var plain = rig.Plain(PlainAgent.Instruction);

        var a = new Variant(
            "plain",
            async token => Outcome((await plain.AskAsync<OrderSummary>(ScenarioContext.Prompt, token)).Result),
            Prepare,
            rig.Traffic);

        var b = new Variant(
            "Typeshift",
            async token => Outcome((await host.RunAsync<OrderSummary>(ScenarioContext.Prompt, token)).Result),
            Prepare,
            rig.Traffic);

        context.Report.Pair(
            "M12",
            "Structured output",
            "GetResponseAsync<T> / RunAsync<T>",
            await context.Sampler.PairAsync(a, b, ct));

        Task Prepare()
        {
            rig.Loopback.Enqueue(LoopbackReply.Answer(Summary));
            return Task.CompletedTask;
        }
    }

    private static RunOutcome Outcome(OrderSummary result) => new(Answer: $"{result.OrderId}: {result.Status}");
}
