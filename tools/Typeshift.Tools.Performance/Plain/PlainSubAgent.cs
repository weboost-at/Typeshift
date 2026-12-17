using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.AI;

namespace Typeshift.Tools.Performance.Plain;

// A sub-agent as an app writes it for Microsoft.Extensions.AI: a tool whose function runs a second pipeline with the
// sub-agent's own instructions, inside the span an app that traces its agents opens for it
internal static class PlainSubAgent
{
    private static readonly ActivitySource Source = new(PlainPipeline.SpanSource);

    public static AITool Order(PlainPipeline sub) =>
        AIFunctionFactory.Create(
            async ([Description("What to ask or tell the agent.")] string input, CancellationToken ct) =>
            {
                using var span = Source.StartActivity("invoke_agent order_agent");
                span?.SetTag("gen_ai.operation.name", "invoke_agent");

                return (await sub.AskAsync(input, ct)).Text;
            },
            name: "order_agent",
            description: "Knows the state of every order.");
}
