using Microsoft.Extensions.AI;

namespace Typeshift.Tools.Performance.Plain;

// The work as an app writes it with Microsoft.Extensions.AI alone: the function-invoking loop over the client, a span
// per model call as an app that exports them records, and the instructions, the model and the tools in ChatOptions
internal sealed class PlainPipeline
{
    public const string SpanSource = "PlainApp";

    private readonly IChatClient _client;

    public PlainPipeline(
        IChatClient client,
        string instructions,
        string? model = null,
        IEnumerable<AITool>? tools = null,
        Func<IChatClient, IChatReducer>? reducer = null)
    {
        var observed = new ChatClientBuilder(client).UseOpenTelemetry(sourceName: SpanSource).Build();
        var builder = new ChatClientBuilder(client).UseFunctionInvocation();

        // The reducer runs before each model call of the loop, a tool round's included, and summarizes through the
        // client that records its spans too
        if (reducer is not null) builder.UseChatReducer(reducer(observed));

        _client = builder.UseOpenTelemetry(sourceName: SpanSource).Build();

        Options = new ChatOptions
        {
            Instructions = instructions,
            ModelId = model,
            Tools = tools is null ? null : [.. tools]
        };
    }

    public ChatOptions Options { get; }

    public Task<ChatResponse> AskAsync(string prompt, CancellationToken ct) =>
        _client.GetResponseAsync([new ChatMessage(ChatRole.User, prompt)], Options, ct);

    public Task<ChatResponse<T>> AskAsync<T>(string prompt, CancellationToken ct) =>
        _client.GetResponseAsync<T>([new ChatMessage(ChatRole.User, prompt)], Options, cancellationToken: ct);

    public IAsyncEnumerable<ChatResponseUpdate> StreamAsync(string prompt, CancellationToken ct) =>
        _client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, prompt)], Options, ct);

    // The stream of a conversation the app keeps itself: the question is appended before the first update, so a
    // cancelled turn stays in the messages
    public IAsyncEnumerable<ChatResponseUpdate> ConverseStreamingAsync(
        List<ChatMessage> messages,
        string prompt,
        CancellationToken ct)
    {
        messages.Add(new ChatMessage(ChatRole.User, prompt));

        return _client.GetStreamingResponseAsync(messages, Options, ct);
    }

    // A conversation the app keeps itself: the question and the answer are appended to its messages
    public async Task<ChatResponse> ConverseAsync(List<ChatMessage> messages, string prompt, CancellationToken ct)
    {
        messages.Add(new ChatMessage(ChatRole.User, prompt));
        var response = await _client.GetResponseAsync(messages, Options, ct);
        messages.AddMessages(response);

        return response;
    }
}
