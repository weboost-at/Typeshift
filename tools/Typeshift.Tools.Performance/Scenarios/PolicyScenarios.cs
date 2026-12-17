#pragma warning disable TYPESHIFT001 // the model policy is experimental, and M10 measures it
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Measuring;

namespace Typeshift.Tools.Performance.Scenarios;

// M10: the time each policy path adds beyond the wait it is configured with, so a timeout that fires late under load
// shows; M11: how long a cancelled stream takes to throw, and that the conversation takes the next run at once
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

        var run = new Variant("Typeshift", async token =>
        {
            var conversation = host.WithConversationId(Guid.CreateVersion7());
            using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
            long cancelled = 0;

            try
            {
                await foreach (var update in conversation.RunStreamingAsync(ScenarioContext.Prompt, cancel.Token))
                {
                    if (cancelled != 0 || update.Text.Length == 0) continue;

                    cancelled = context.Time.GetTimestamp();
                    await cancel.CancelAsync();
                }
            }
            catch (OperationCanceledException) when (cancelled != 0)
            {
                var thrown = context.Time.GetElapsedTime(cancelled);

                // The claim is released: the next run on the conversation starts and answers at once
                await conversation.RunAsync(ScenarioContext.Prompt, cancellationToken: token);
                return new RunOutcome(First: thrown);
            }

            throw new InvalidOperationException("The cancelled stream did not throw.");
        });

        context.Report.Single(
            "M11",
            "Cancellation",
            "cancel after the first update",
            await context.Sampler.SingleAsync(run, ct),
            note: "First is the time from Cancel() to the exception");
    }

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
            "Typeshift",
            result with { Samples = added },
            note: configured == TimeSpan.Zero
                ? "time of the path"
                : "time beyond the configured wait of 50 ms; its self time still holds that wait");
    }
}

#pragma warning restore TYPESHIFT001
