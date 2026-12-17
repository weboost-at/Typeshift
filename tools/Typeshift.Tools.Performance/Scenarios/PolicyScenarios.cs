#pragma warning disable TYPESHIFT001 // the model policy is experimental, and M10 measures it
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Scenarios;

// M10: the time each policy path adds beyond the wait it is configured with, so a timeout that fires late under load
// shows, with no plain counterpart; M11: how long a cancelled stream takes to throw, plain against Typeshift, and that
// the next run follows at once
internal static class PolicyScenarios
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(50);

    public static async Task PoliciesAsync(ScenarioContext context, CancellationToken ct)
    {
        await using var rig = await context.RigAsync();
        await using var host = rig.Host<PlainAgent>();

        var timeout = ModelPolicy.Handle(ModelFailure.Timeout).FallbackToModel("loopback").Timeout(Timeout);
        var retry = ModelPolicy.Handle(ModelFailure.RateLimit).Retry(1)
            .Or(ModelFailure.RateLimit).FallbackToModel("loopback");
        var fallback = ModelPolicy.Handle(ModelFailure.Rejected).FallbackToModel("loopback");

        var slow = host.WithModel("loopback-slow").WithModelPolicy(timeout);
        var limited = host.WithModel("loopback-429").WithModelPolicy(retry);
        var missing = host.WithModel("loopback-404").WithModelPolicy(fallback);

        await PathAsync(context, "Timeout then fallback", slow, Timeout, ct);
        await PathAsync(context, "Retry then fallback on a 429", limited, TimeSpan.Zero, ct);
        await PathAsync(context, "Fallback on a 404", missing, TimeSpan.Zero, ct);
    }

    public static async Task CancellationAsync(ScenarioContext context, CancellationToken ct)
    {
        await using var rig = await context.RigAsync();
        await using var host = rig.Host<PlainAgent>();
        var plain = rig.Plain(PlainAgent.Instruction);

        // An app that keeps its history keeps the cancelled turn too, and asks the next question on it
        List<ChatMessage> messages = [];
        var a = Cancelling(
            context,
            rig,
            cancel => plain.ConverseStreamingAsync(messages, ScenarioContext.Prompt, cancel),
            token => plain.ConverseAsync(messages, ScenarioContext.Prompt, token),
            "plain",
            () =>
            {
                messages = [];
                return Task.CompletedTask;
            });

        var conversation = host.WithConversationId(Guid.CreateVersion7());
        var b = Cancelling(
            context,
            rig,
            cancel => conversation.RunStreamingAsync(ScenarioContext.Prompt, cancel),
            token => conversation.RunAsync(ScenarioContext.Prompt, cancellationToken: token),
            "Typeshift",
            () =>
            {
                conversation = host.WithConversationId(Guid.CreateVersion7());
                return Task.CompletedTask;
            });

        context.Report.Pair(
            "M11",
            "Cancellation",
            "plain / Typeshift",
            await context.Sampler.PairAsync(a, b, ct),
            note: "First is the time from Cancel() to the exception; the next run follows at once, plain on a list "
                + "of messages that holds the cancelled user turn, Typeshift on its conversation");
    }

    // Cancels the stream at its first update and times the exception; the next run then starts and answers at once,
    // which for a conversation shows that the cancelled run released its claim
    private static Variant Cancelling(
        ScenarioContext context,
        Rig rig,
        Func<CancellationToken, IAsyncEnumerable<ChatResponseUpdate>> stream,
        Func<CancellationToken, Task<ChatResponse>> next,
        string name,
        Func<Task>? prepare = null) =>
        Variant.Reading(
            name,
            async token =>
            {
                using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
                long cancelled = 0;

                try
                {
                    await foreach (var update in stream(cancel.Token))
                    {
                        if (cancelled != 0 || update.Text.Length == 0) continue;

                        cancelled = context.Time.GetTimestamp();
                        await cancel.CancelAsync();
                    }
                }
                catch (OperationCanceledException) when (cancelled != 0)
                {
                    var thrown = context.Time.GetElapsedTime(cancelled);
                    var answer = await next(token);

                    return (Thrown: thrown, Answer: answer);
                }

                throw new InvalidOperationException("The cancelled stream did not throw.");
            },
            ran => new RunOutcome(First: ran.Thrown, Answer: ran.Answer.Text),
            rig.Traffic,
            prepare);

    private static async Task PathAsync(
        ScenarioContext context,
        string name,
        AgentHost<PlainAgent> host,
        TimeSpan configured,
        CancellationToken ct)
    {
        var run = Variant.Of(name, token => host.RunAsync(ScenarioContext.Prompt, cancellationToken: token));
        var result = await context.Sampler.SingleAsync(run, ct);

        var added = result.Samples
            .Select(sample => sample with { WallUs = sample.WallUs - configured.TotalMicroseconds })
            .ToList();

        context.Report.Single(
            "M10",
            name,
            "Typeshift only: no plain counterpart",
            result with { Samples = added },
            note: configured == TimeSpan.Zero
                ? "time of the path"
                : "time beyond the configured wait of 50 ms; its self time still holds that wait");
    }
}

#pragma warning restore TYPESHIFT001
