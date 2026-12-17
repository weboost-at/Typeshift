using System.ClientModel;
#pragma warning disable TYPESHIFT001 // the model policy is experimental, and these checks are about it
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Agents;

namespace Typeshift.Tools.Performance.Smoke;

// Which provider and model a run lands on, and what the model policy does when a call fails: the default provider
// resolver, a provider document and its connector, a fallback, a timeout, a cancelled stream and a burst
internal static class ProviderChecks
{
    public static IReadOnlyList<SmokeCheck> All { get; } =
    [
        new("connector", 2, 400, SmokeCheck.OneWordOutput, false, ConnectorAsync),
        new("resolved-default-provider", 2, 400, SmokeCheck.OneWordOutput, false, ResolverAsync),
        new("fallback-unknown-model", 2, 400, SmokeCheck.OneWordOutput, false, FallbackAsync),
        new("timeout-fallback", 1, 200, SmokeCheck.OneWordOutput, false, TimeoutFallbackAsync),
        new("timeout", 2, 400, SmokeCheck.OneWordOutput, false, TimeoutAsync),
        new("cancellation", 2, 500, SmokeCheck.OneWordOutput, false, CancellationAsync),
        new("burst", 4, 800, SmokeCheck.OneWordOutput, false, BurstAsync)
    ];

    private static async Task<SmokeOutcome> ConnectorAsync(SmokeRun run)
    {
        var provider = new ChatProvider
        {
            Kind = "openai",
            Name = "smoke-connector",
            Model = run.Env.Model,
            ApiKey = SmokeEnvironment.PlantedKey
        };

        var calls = run.Env.ConnectorCalls;
        await run.Env.Fresh<SmokeAgent>().WithProvider(provider).RunAsync(SmokeSupport.OneWord, run.Ct);
        await run.Env.Fresh<SmokeAgent>().WithProvider(provider with { }).RunAsync(SmokeSupport.OneWord, run.Ct);

        var findings = new Findings();
        findings.Require(
            run.Env.ConnectorCalls - calls == 1,
            "two runs with equal documents called the connector once");
        findings.Require(
            run.Scope.Of("invoke_agent").All(span => span.Tag("typeshift.provider") == provider.Name),
            "typeshift.provider is the document's Name");
        findings.Require(!run.Env.Secrets.Any(run.Scope.Holds), "no span or log line holds a key");

        return findings.ToOutcome();
    }

    private static async Task<SmokeOutcome> ResolverAsync(SmokeRun run)
    {
        var second = run.Env.SecondModel ?? run.Env.Model;
        var findings = new Findings();

        var first = new ChatProvider { Kind = "openai", Name = "resolved-a", Model = run.Env.Model };
        var changed = new ChatProvider { Kind = "openai", Name = "resolved-b", Model = second };

        try
        {
            findings.Require(
                await ProviderOfAsync(run, first) == "resolved-a",
                "a run without WithProvider ran on the provider the resolver named");
            findings.Require(
                await ProviderOfAsync(run, changed) == "resolved-b",
                "a changed document moved the next run");
        }
        finally
        {
            run.Env.Resolver.Current = null;
        }

        return findings.ToOutcome();
    }

    private static async Task<string?> ProviderOfAsync(SmokeRun run, ChatProvider document)
    {
        run.Env.Resolver.Current = document;

        var host = run.Env.Fresh<SmokeAgent>();
        await host.RunAsync(SmokeSupport.OneWord, run.Ct);

        return (await Answer(host, run.Ct))?.Provider;
    }

    private static async Task<SmokeOutcome> FallbackAsync(SmokeRun run)
    {
        var policy = ModelPolicy.Handle(ModelFailure.Rejected).FallbackToModel(run.Env.Model);
        var host = run.Env.Fresh<SmokeAgent>().WithModel(SmokeEnvironment.UnknownModel).WithModelPolicy(policy);

        // A provider that answers an unknown model as a refused key gives the policy Auth, which it rightly does not
        // fall back on
        try
        {
            await host.RunAsync(SmokeSupport.OneWord, run.Ct);
        }
        catch (ClientResultException refused) when (refused.Status is 401 or 403)
        {
            return SmokeOutcome.Blocked(
                $"the provider answered the unknown model with status {refused.Status}, which reads as Auth");
        }

        var fallbacks = run.Scope.Events("typeshift.model.fallback");
        var model = (await Answer(host, run.Ct))?.Model;

        var findings = new Findings();
        findings.Require(fallbacks.Count == 1, $"{fallbacks.Count} typeshift.model.fallback event");
        findings.Require(
            fallbacks.All(each => each.Tags.GetValueOrDefault("typeshift.model.failure") == "Rejected"),
            "the failure is Rejected");
        findings.Require(
            model is { Length: > 0 } && model != SmokeEnvironment.UnknownModel,
            "the entry's Model is the fallback");
        findings.Note($"the provider answered the unknown model with status {run.Env.LastStatus}");

        return findings.ToOutcome();
    }

    private static async Task<SmokeOutcome> TimeoutFallbackAsync(SmokeRun run)
    {
        var policy = ModelPolicy
            .Handle(ModelFailure.Timeout)
            .FallbackTo("live", run.Env.Model)
            .Timeout(run.Env.SlowWait);
        var host = run.Env.Fresh<SmokeAgent>().WithProvider("slow").WithModelPolicy(policy);
        var billed = run.Env.Account.Sent;
        var slow = run.Env.Slow.Requests;

        await host.RunAsync(SmokeSupport.OneWord, run.Ct);

        var fallbacks = run.Scope.Events("typeshift.model.fallback");

        var findings = new Findings();
        findings.Require(
            fallbacks.Count == 1 && fallbacks[0].Tags.GetValueOrDefault("typeshift.model.failure") == "Timeout",
            "one fallback event with the failure Timeout");
        findings.Require(
            (await Answer(host, run.Ct))?.Provider == "live",
            "the entry's Provider is live");
        findings.Require(run.Env.Slow.Requests - slow == 1, "the slow model got the one request");
        findings.Require(run.Env.Account.Sent - billed == 1, "only the live request was billed");

        return findings.ToOutcome();
    }

    private static async Task<SmokeOutcome> TimeoutAsync(SmokeRun run)
    {
        // 20 ms: no provider answers that fast, and the request has its slot and reached the guard by then
        var host = run.Env.Fresh<SmokeAgent>().WithModelPolicy(ModelPolicy.None.Timeout(TimeSpan.FromMilliseconds(20)));
        var charged = run.Env.Account.Spent.ChargedAtWorstCase;
        var sent = run.Env.Account.Sent;
        if (run.Env.Loopback is { } loopback) loopback.Delay = TimeSpan.FromMilliseconds(200);

        TimeoutException? timedOut = null;
        try
        {
            await host.RunAsync(SmokeSupport.OneWord, run.Ct);

            return SmokeOutcome.Inconclusive("the provider answered within 20 ms");
        }
        catch (TimeoutException exception)
        {
            timedOut = exception;
        }
        finally
        {
            if (run.Env.Loopback is { } slowed) slowed.Delay = TimeSpan.Zero;
        }

        var entries = await host.LoadConversationAsync(run.Ct);
        var retried = await host.WithModelPolicy(ModelPolicy.None).RetryAsync(run.Ct);

        var findings = new Findings();
        findings.Require(timedOut is not null, "the run threw TimeoutException");
        findings.Require(
            entries.Last().Messages.SelectMany(message => message.Contents).OfType<ErrorContent>().Any(),
            "the conversation ends with an ErrorContent entry");
        if (run.Env.Account.Sent > sent)
            findings.Require(
                run.Env.Account.Spent.ChargedAtWorstCase > charged,
                "the timed out request was charged its worst case");
        else
            findings.Note("the timeout came before the request had its slot");
        findings.RequireAnswer(retried.Text, retried.Usage, run.Env.OutputCap, "RetryAsync answered");

        return findings.ToOutcome();
    }

    private static async Task<SmokeOutcome> CancellationAsync(SmokeRun run)
    {
        var host = run.Env.Fresh<SmokeAgent>();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(run.Ct);
        var cancelled = false;
        var charged = run.Env.Account.Spent.ChargedAtWorstCase;

        try
        {
            await foreach (var update in host.RunStreamingAsync("Write two sentences about orders.", cancel.Token))
            {
                if (update.Text.Length == 0) continue;

                await cancel.CancelAsync();
                cancelled = true;
            }
        }
        catch (OperationCanceledException)
        {
            // The cancelled stream gave its slot back, so the next run starts without waiting for one
            var free = run.Env.Account.FreeSlots;
            var stored = Shape(await host.LoadConversationAsync(run.Ct));
            var next = await host.RunAsync(SmokeSupport.OneWord, run.Ct);

            var findings = new Findings();
            findings.Require(cancelled, "the stream was cancelled after its first update");
            findings.Require(
                run.Env.Account.Spent.ChargedAtWorstCase > charged,
                "the cancelled stream was charged its worst case");
            findings.Require(
                free == run.Env.Account.Caps.Concurrency,
                $"{free} of {run.Env.Account.Caps.Concurrency} slots free when the next run started");
            findings.Require(run.Scope.Events("typeshift.model.retry").Count == 0, "no retry event");
            findings.RequireAnswer(
                next.Text,
                next.Usage,
                run.Env.OutputCap,
                FormattableString.Invariant(
                    $"the next run on the conversation answered (finish {next.FinishReason?.Value ?? "none"}, ")
                + FormattableString.Invariant(
                    $"{next.Usage?.OutputTokenCount ?? 0} output tokens, {next.Usage?.ReasoningTokenCount ?? 0} of ")
                + FormattableString.Invariant($"them reasoning; the cancelled run stored {stored})"));

            return findings.ToOutcome();
        }

        return SmokeOutcome.Inconclusive("the stream ended before the cancellation took effect");
    }

    // The kinds of what a conversation holds, one message after the other, with the length of its text: what a later
    // run of it sends the model, without the text the model wrote
    private static string Shape(IReadOnlyList<ConversationEntry> entries) =>
        string.Join(
            ", ",
            entries
                .SelectMany(entry => entry.Messages)
                .Select(message => FormattableString.Invariant(
                    $"{message.Role} [{string.Join(" ", message.Contents.Select(content => content.GetType().Name))}] ")
                    + FormattableString.Invariant($"{message.Text.Length} chars")));

    // The last model response of the conversation: the entry that names the provider and the model that answered
    private static async Task<ConversationEntry?> Answer(AgentHost<SmokeAgent> host, CancellationToken ct) =>
        (await host.LoadConversationAsync(ct)).LastOrDefault(entry => entry.Model is not null);

    private static async Task<SmokeOutcome> BurstAsync(SmokeRun run)
    {
        var hosts = Enumerable.Range(0, 4).Select(_ => run.Env.Fresh<SmokeAgent>()).ToList();

        var answers = await Task.WhenAll(hosts.Select(host => host.RunAsync(SmokeSupport.OneWord, run.Ct)));

        var findings = new Findings();
        foreach (var answer in answers)
            findings.RequireAnswer(answer.Text, answer.Usage, run.Env.OutputCap, "each of four runs answered");

        var ends = new List<int>();
        foreach (var host in hosts)
            ends.Add((await host.LoadConversationAsync(run.Ct)).Count(entry => entry.EndsRun));

        findings.Require(ends.All(count => count == 1), "each conversation ends with one EndsRun entry");

        return findings.ToOutcome();
    }
}

#pragma warning restore TYPESHIFT001
