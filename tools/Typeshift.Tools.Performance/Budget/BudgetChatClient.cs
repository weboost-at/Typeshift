using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Guards;

namespace Typeshift.Tools.Performance.Budget;

// The client registered for every live provider key, below Typeshift, so it sees every attempt a run makes: retries,
// fallbacks, summaries, sub-agents and the raw path's calls. Each request goes out with the output cap on a copy of
// its options, holds its worst case against the caps while it runs, and settles on every way out of the call
internal sealed class BudgetChatClient(IChatClient inner, BudgetAccount account) : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var (sent, capped) = Prepare(messages, options);
        var reservation = await account.EnterAsync(
            Plan.WorstInput(sent, capped),
            capped.MaxOutputTokens!.Value,
            Model(capped),
            cancellationToken);

        UsageDetails? usage = null;
        var passage = HostGuard.Watch();
        try
        {
            var response = await base.GetResponseAsync(sent, capped, cancellationToken);
            usage = response.Usage;

            return response;
        }
        catch (OperationCanceledException)
        {
            account.Cancel(reservation, usage, passage.Value);
            throw;
        }
        finally
        {
            account.Settle(reservation, usage);
        }
    }

    // The finally runs when the stream ends, throws, or its caller disposes it before the end; only a stream read to
    // its end settles with the usage it reported
    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var (sent, capped) = Prepare(messages, options);
        var reservation = await account.EnterAsync(
            Plan.WorstInput(sent, capped),
            capped.MaxOutputTokens!.Value,
            Model(capped),
            cancellationToken);

        UsageDetails? usage = null;
        var completed = false;
        var passage = HostGuard.Watch();
        try
        {
            await foreach (var update in base.GetStreamingResponseAsync(sent, capped, cancellationToken))
            {
                foreach (var content in update.Contents)
                    if (content is UsageContent reported) usage = reported.Details;

                yield return update;
            }

            completed = true;
        }
        finally
        {
            if (!completed && cancellationToken.IsCancellationRequested)
                account.Cancel(reservation, null, passage.Value);
            else
                account.Settle(reservation, completed ? usage : null);
        }
    }

    // The model a request names, else the one its client calls by default
    private string? Model(ChatOptions options) =>
        options.ModelId ?? InnerClient.GetService<ChatClientMetadata>()?.DefaultModelId;

    private (IList<ChatMessage> Messages, ChatOptions Options) Prepare(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options)
    {
        var cap = account.Caps.OutputPerRequest;
        var capped = options?.Clone() ?? new ChatOptions();
        capped.MaxOutputTokens = Math.Min(capped.MaxOutputTokens ?? cap, cap);

        return (messages as IList<ChatMessage> ?? [.. messages], capped);
    }
}
