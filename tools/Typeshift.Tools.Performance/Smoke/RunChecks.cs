using System.ClientModel;
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Loopback;

namespace Typeshift.Tools.Performance.Smoke;

// probe, run, stream, structured-output and raw-path: one request each, the paths a run takes without tools
internal static class RunChecks
{
    public static IReadOnlyList<SmokeCheck> All { get; } =
    [
        new("probe", 1, 200, SmokeCheck.OneWordOutput, false, ProbeAsync),
        new("run", 1, 200, SmokeCheck.OneWordOutput, false, RunAsync),
        new("stream", 1, 200, SmokeCheck.OneWordOutput, false, StreamAsync),
        new("structured-output", 1, 300, 160, true, StructuredAsync),
        new("raw-path", 1, 200, SmokeCheck.OneWordOutput, false, RawAsync)
    ];

    private static async Task<SmokeOutcome> ProbeAsync(SmokeRun run)
    {
        var host = run.Env.Fresh<SmokeAgent>();

        var response = await host.RunAsync(SmokeSupport.OneWord, run.Ct);
        var entries = await host.LoadConversationAsync(run.Ct);

        var findings = new Findings();
        findings.RequireAnswer(response.Text, response.Usage, run.Env.OutputCap, "the run answered");
        findings.Require(entries.Any(entry => entry.Model is { Length: > 0 }), "the entry names its model");
        findings.Note(response.Usage?.InputTokenCount is null ? "usage not reported" : "usage reported");

        return findings.ToOutcome();
    }

    private static async Task<SmokeOutcome> RunAsync(SmokeRun run)
    {
        var response = await run.Env.Fresh<SmokeAgent>().RunAsync("Where is order A-1001? One sentence.", run.Ct);

        var invoke = run.Scope.Of("invoke_agent");
        var chat = run.Scope.Of("chat");

        var findings = new Findings();
        findings.RequireAnswer(response.Text, response.Usage, run.Env.OutputCap, "RunAsync answered");
        findings.Require(invoke.Count == 1 && chat.Count == 1, $"{invoke.Count} invoke_agent, {chat.Count} chat span");
        if (invoke.Count == 1) findings.RequireUsage(invoke[0], response.Usage, "the run span's");
        if (chat.Count == 1) findings.RequireUsage(chat[0], response.Usage, "the chat span's");

        return findings.ToOutcome();
    }

    private static async Task<SmokeOutcome> StreamAsync(SmokeRun run)
    {
        var stream = run.Env.Fresh<SmokeAgent>().RunStreamingAsync("Where is order A-1001? One sentence.", run.Ct);
        var started = run.Env.Time.GetTimestamp();
        var updates = 0;
        TimeSpan? first = null;
        var text = new System.Text.StringBuilder();

        await foreach (var update in stream.WithCancellation(run.Ct))
        {
            if (update.Text.Length == 0) continue;

            updates++;
            first ??= run.Env.Time.GetElapsedTime(started);
            text.Append(update.Text);
        }

        var findings = new Findings();
        if (updates == 0)
            findings.RequireAnswer("", stream.Response.Usage, run.Env.OutputCap, "the stream yielded text");
        else
            findings.RequireUnlessDecided(
                updates > 1,
                stream.Response.Usage,
                run.Env.OutputCap,
                $"{updates} updates with text");

        findings.Require(stream.Response.Text == text.ToString(), "Response equals the concatenated updates");
        findings.Note(FormattableString.Invariant($"first update after {first?.TotalMilliseconds:0} ms"));

        return findings.ToOutcome();
    }

    private static async Task<SmokeOutcome> StructuredAsync(SmokeRun run)
    {
        run.Env.Script(LoopbackReply.Answer("""{"orderId":"A-1001","status":"shipped"}"""));

        try
        {
            var response = await run.Env.Fresh<SmokeAgent>().RunAsync<OrderSummary>(
                run.Prompt(
                    "Order A-1001 has shipped. Give its id and its status.",
                    "Reply only with JSON: the order id A-1001 and the status shipped."),
                run.Ct);

            return response.TryGetResult(out var result)
                && result.OrderId.Length > 0
                && result.Status.Length > 0
                    ? SmokeOutcome.Pass("RunAsync<OrderSummary> returned a populated Result")
                    : SmokeOutcome.Inconclusive("the answer did not fill the result");
        }
        catch (ClientResultException failed) when (failed.Status == 400)
        {
            return SmokeOutcome.Blocked("the provider answered 400 to response_format json_schema");
        }
    }

    private static async Task<SmokeOutcome> RawAsync(SmokeRun run)
    {
        var client = await run.Env.Host<SmokeAgent>().CreateChatClientAsync(run.Ct);

        var response = await client.GetResponseAsync(SmokeSupport.OneWord, cancellationToken: run.Ct);

        var findings = new Findings();
        findings.RequireAnswer(
            response.Text,
            response.Usage,
            run.Env.OutputCap,
            "CreateChatClientAsync's client answered");

        return findings.ToOutcome();
    }
}
