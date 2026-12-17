using System.Globalization;
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Agents.Live;
using Typeshift.Tools.Performance.Plain;
using Typeshift.Tools.Performance.Scenarios;
using Typeshift.Tools.Performance.Smoke;
using CallerAgent = Typeshift.Tools.Performance.Agents.Live.CallerAgent;

namespace Typeshift.Tools.Performance.Live;

// T1: the input tokens of the first request of a run for each shape an agent can have, against the request an app
// writes by hand for the same instructions, tools, sub-agent or structured output. The first request carries what the
// agent offers before any tool result or sub-agent answer adds to it, so the difference is what Typeshift adds. The
// questions of the agent has no plain counterpart
internal sealed class TokenTable(UsageTap tap, TextWriter output)
{
    private const string Question = ScenarioContext.Prompt;

    public async Task RunAsync(Rig rig, CancellationToken ct)
    {
        tap.Take();
        var rows = new List<(string Shape, long? Plain, long? Typeshift)>
        {
            (
                "No tools",
                await PlainAsync(rig, SmokeAgent.Instruction, null, ct),
                await FirstAsync<SmokeAgent>(rig, ct)),
            (
                "A toolset of three tools",
                await PlainAsync(rig, SmokeAgent.Instruction, PlainTools.Orders, ct),
                await FirstAsync<LiveToolsAgent>(rig, ct)),
            (
                "A sub-agent",
                await PlainAsync(
                    rig,
                    Agents.CallerAgent.Instruction,
                    [PlainSubAgent.Order(rig.Plain(SmokeAgent.Instruction))],
                    ct),
                await FirstAsync<CallerAgent>(rig, ct)),
            ("Structured output", await StructuredAsync(rig, ct), await StructuredTypeshiftAsync(rig, ct))
        };

        var questions = await FirstAsync<LiveQuestionsAgent>(rig, ct);

        output.WriteLine();
        output.WriteLine("| T1 First request of a run | Plain input tokens | Typeshift input tokens "
            + "| Typeshift adds |");
        output.WriteLine("|---|---|---|---|");
        foreach (var (shape, plain, typeshift) in rows)
            output.WriteLine(Invariant(
                $"| {shape} | {Tokens(plain)} | {Tokens(typeshift)} | {Tokens(typeshift - plain)} |"));

        output.WriteLine(Invariant($"| `UseQuestions()`, Typeshift only | - | {Tokens(questions)} | - |"));
        output.WriteLine();
    }

    private async Task<long?> PlainAsync(Rig rig, string instructions, IEnumerable<AITool>? tools, CancellationToken ct)
    {
        await rig.Plain(instructions, tools).AskAsync(Question, ct);

        return First();
    }

    private async Task<long?> StructuredAsync(Rig rig, CancellationToken ct)
    {
        await rig.Plain(SmokeAgent.Instruction).AskAsync<OrderSummary>(Question, ct);

        return First();
    }

    private async Task<long?> StructuredTypeshiftAsync(Rig rig, CancellationToken ct)
    {
        await using var host = rig.Host<SmokeAgent>();
        await host.WithConversationId(Guid.CreateVersion7()).RunAsync<OrderSummary>(Question, cancellationToken: ct);

        return First();
    }

    // On a conversation, since a run without one is not offered ask_user: it has nowhere to keep the question
    private async Task<long?> FirstAsync<TAgent>(Rig rig, CancellationToken ct)
        where TAgent : Agent
    {
        await using var host = rig.Host<TAgent>();
        await host.WithConversationId(Guid.CreateVersion7()).RunAsync(Question, cancellationToken: ct);

        return First();
    }

    private long? First() => tap.Take().FirstOrDefault()?.InputTokenCount;

    private static string Tokens(long? count) => count is { } known ? Invariant($"{known:N0}") : "-";

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
