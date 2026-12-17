using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Typeshift.Tools.Performance.Loopback;

// An OpenAI-compatible provider in process, on 127.0.0.1 and a free port: the instrument every offline measurement
// and check calls through the real SDK. It answers with a reply a check enqueued, else with a call of the first tool
// offered until ToolRounds tool results follow the last user message, else with a text. A model named loopback-*
// provokes a failure, so a scenario picks one with WithModel. It counts what arrives, so a check can tell that a
// refused request never did
internal sealed class LoopbackProvider : IAsyncDisposable
{
    public const string DefaultModel = "loopback";

    // A model whose usage reports half of each prompt as cached input
    public const string CachedModel = "loopback-cached";

    private readonly ConcurrentQueue<LoopbackReply> _enqueued = new();
    private readonly LoopbackReplies _replies = new();
    private readonly TimeProvider _time;
    private WebApplication? _app;
    private int _requests;
    private long _bytes;
    private int _inFlight;
    private int _mostInFlight;
    private int _lastOutputCap;
    private readonly List<byte[]> _bodies = [];

    public LoopbackProvider(TimeProvider time) => _time = time;

    public Uri Endpoint { get; private set; } = null!;

    public int ToolRounds { get; set; } = 1;

    public string DefaultToolArguments { get; set; } = "{}";

    public int Chunks { get; init; } = 20;

    public TimeSpan ChunkDelay { get; init; } = TimeSpan.FromMilliseconds(2);

    public TimeSpan Delay { get; set; } = TimeSpan.Zero;

    public TimeSpan SlowDelay { get; init; } = TimeSpan.FromSeconds(30);

    // Answers 500 on every path while set, for the check that the SDK sends one request per attempt
    public bool Failing { get; set; }

    // Answers a completion with 302 to this location while set, for the check that no handler follows a redirect
    public Uri? RedirectTo { get; set; }

    // Awaited before each answer while set, so a check holds requests in flight until it opens the gate
    public Task? Hold { get; set; }

    public int Requests => Volatile.Read(ref _requests);

    public long Bytes => Interlocked.Read(ref _bytes);

    public int MostInFlight => Volatile.Read(ref _mostInFlight);

    // Starts the peak again from the requests in flight now, so a level of a scenario reads its own
    public void ResetMostInFlight() => Volatile.Write(ref _mostInFlight, Volatile.Read(ref _inFlight));

    // The max_completion_tokens of the last request, 0 when it named none
    public int LastOutputCap => Volatile.Read(ref _lastOutputCap);

    // Keeps the body of every request while set, for the check that two variants send the same requests
    public bool CaptureBodies { get; set; }

    // The bodies captured since the last call, in the order they arrived
    public IReadOnlyList<byte[]> TakeBodies()
    {
        lock (_bodies)
        {
            var taken = _bodies.ToArray();
            _bodies.Clear();
            return taken;
        }
    }

    public void Enqueue(LoopbackReply reply) => _enqueued.Enqueue(reply);

    // Drops the answers a check scripted and did not use, so the next check starts from the defaults
    public void Unscript() => _enqueued.Clear();

    public async ValueTask DisposeAsync()
    {
        if (_app is { } app) await app.DisposeAsync();
    }

    public async Task StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args = [] });
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0));

        var app = builder.Build();
        app.MapPost("/v1/chat/completions", CompleteAsync);
        app.MapGet("/v1/models", ListModelsAsync);
        _app = app;

        await app.StartAsync();
        Endpoint = new Uri(new Uri(app.Urls.First()), "/v1/");
    }

    private async Task ListModelsAsync(HttpContext context)
    {
        Interlocked.Increment(ref _requests);
        if (Failing)
        {
            await FailAsync(context, 500);
            return;
        }

        await WriteJsonAsync(context, 200, LoopbackReplies.Models(DefaultModel));
    }

    private async Task CompleteAsync(HttpContext context)
    {
        Interlocked.Increment(ref _requests);
        var inFlight = Interlocked.Increment(ref _inFlight);
        Raise(ref _mostInFlight, inFlight);

        try
        {
            if (RedirectTo is { } location)
            {
                context.Response.Redirect(location.AbsoluteUri);
                return;
            }

            await AnswerAsync(context, context.RequestAborted);
        }
        finally
        {
            Interlocked.Decrement(ref _inFlight);
        }
    }

    private async Task AnswerAsync(HttpContext context, CancellationToken ct)
    {
        using var body = new MemoryStream();
        await context.Request.Body.CopyToAsync(body, ct);
        Interlocked.Add(ref _bytes, body.Length);

        var request = LoopbackRequest.Read(body.GetBuffer().AsMemory(0, (int)body.Length));
        Volatile.Write(ref _lastOutputCap, request.OutputCap);
        if (CaptureBodies)
        {
            lock (_bodies) _bodies.Add(body.ToArray());
        }

        if (Hold is { } hold) await hold.WaitAsync(ct);
        if (Delay > TimeSpan.Zero) await Task.Delay(Delay, _time, ct);

        if (Failing)
        {
            await FailAsync(context, 500);
            return;
        }

        switch (request.Model)
        {
            case "loopback-404" or "typeshift-no-such-model": await FailAsync(context, 404); return;
            case "loopback-400": await FailAsync(context, 400); return;
            case "loopback-401": await FailAsync(context, 401); return;
            case "loopback-429": await FailAsync(context, 429); return;
            case "loopback-500": await FailAsync(context, 500); return;
            case "loopback-slow": await Task.Delay(SlowDelay, _time, ct); break;
        }

        var reply = Choose(request);
        var prompt = LoopbackReplies.PromptTokens(body.Length);
        var usage = request.Model != "loopback-nousage";

        if (request.Stream)
            await StreamAsync(context, reply, request.Model, prompt, usage, cut: request.Model == "loopback-cut", ct);
        else
            await WriteJsonAsync(context, 200, _replies.Completion(reply, request.Model, prompt, usage));
    }

    private LoopbackReply Choose(LoopbackRequest request) =>
        _enqueued.TryDequeue(out var enqueued) ? enqueued
        : request.FirstTool is { } tool && request.ToolResultsSinceUser < ToolRounds
            ? LoopbackReply.ToolCall(tool, DefaultToolArguments)
            : LoopbackReplies.Default;

    private async Task StreamAsync(
        HttpContext context,
        LoopbackReply reply,
        string model,
        int prompt,
        bool usage,
        bool cut,
        CancellationToken ct)
    {
        context.Response.StatusCode = 200;
        context.Response.ContentType = "text/event-stream";

        var events = _replies.Stream(reply, model, prompt, usage, Chunks);
        for (var index = 0; index < events.Count; index++)
        {
            if (cut && index == 3)
            {
                context.Abort();
                return;
            }

            if (index > 0 && ChunkDelay > TimeSpan.Zero) await Task.Delay(ChunkDelay, _time, ct);
            await context.Response.Body.WriteAsync(events[index], ct);
            await context.Response.Body.FlushAsync(ct);
        }
    }

    private static Task FailAsync(HttpContext context, int status)
    {
        var (type, code, message) = status switch
        {
            404 => ("invalid_request_error", "model_not_found", "The model does not exist."),
            400 => ("invalid_request_error", "bad_request", "The request is not valid."),
            401 => ("authentication_error", "invalid_api_key", "The key is not valid."),
            429 => ("rate_limit_error", "rate_limit_exceeded", "Too many requests."),
            _ => ("server_error", "server_error", "The loopback failed on purpose.")
        };

        if (status == 429) context.Response.Headers.RetryAfter = "0";

        return WriteJsonAsync(context, status, LoopbackReplies.Error(status, message, type, code));
    }

    private static async Task WriteJsonAsync(HttpContext context, int status, byte[] json)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";
        context.Response.ContentLength = json.Length;
        await context.Response.Body.WriteAsync(json, context.RequestAborted);
    }

    private static void Raise(ref int most, int value)
    {
        var seen = Volatile.Read(ref most);
        while (value > seen)
        {
            var previous = Interlocked.CompareExchange(ref most, value, seen);
            if (previous == seen) return;
            seen = previous;
        }
    }

    // What the loopback reads of a request: one JsonDocument over the body
    private sealed record LoopbackRequest(
        string Model,
        bool Stream,
        string? FirstTool,
        int ToolResultsSinceUser,
        int OutputCap)
    {
        public static LoopbackRequest Read(ReadOnlyMemory<byte> body)
        {
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;

            return new LoopbackRequest(
                Model: root.TryGetProperty("model", out var model) ? model.GetString() ?? DefaultModel : DefaultModel,
                Stream: root.TryGetProperty("stream", out var stream) && stream.ValueKind == JsonValueKind.True,
                FirstTool: FirstToolOf(root),
                ToolResultsSinceUser: ToolResultsSinceUserOf(root),
                OutputCap: OutputCapOf(root));
        }

        private static string? FirstToolOf(JsonElement root) =>
            root.TryGetProperty("tools", out var tools) && tools.GetArrayLength() > 0
                && tools[0].TryGetProperty("function", out var function)
                && function.TryGetProperty("name", out var name)
                    ? name.GetString()
                    : null;

        private static int ToolResultsSinceUserOf(JsonElement root)
        {
            if (!root.TryGetProperty("messages", out var messages)) return 0;

            var results = 0;
            foreach (var message in messages.EnumerateArray())
            {
                var role = message.TryGetProperty("role", out var given) ? given.GetString() : null;
                results = role switch
                {
                    "user" => 0,
                    "tool" => results + 1,
                    _ => results
                };
            }

            return results;
        }

        private static int OutputCapOf(JsonElement root) =>
            root.TryGetProperty("max_completion_tokens", out var cap) && cap.TryGetInt32(out var completion)
                ? completion
                : root.TryGetProperty("max_tokens", out var legacy) && legacy.TryGetInt32(out var tokens) ? tokens : 0;
    }
}
