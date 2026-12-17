using System.Buffers;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace Typeshift.Tools.Performance.Loopback;

// The bodies the loopback writes, in OpenAI's Chat Completions shape: a completion, the chunks of a stream with a
// usage chunk at the end, and an error. A text completion is serialized once per model and length of the request,
// so the server costs nearly the same whichever client calls it. Ids count up per loopback
internal sealed class LoopbackReplies
{
    private readonly ConcurrentDictionary<(string Model, int Prompt, bool Usage), byte[]> _answers = new();

    private long _ids;

    public static int PromptTokens(long requestBytes) => (int)(requestBytes / 4);

    public static int CompletionTokens(LoopbackReply reply) =>
        (reply.Text ?? reply.Arguments ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

    public byte[] Completion(LoopbackReply reply, string model, int prompt, bool usage) =>
        reply == Default
            ? _answers.GetOrAdd((model, prompt, usage), key => WriteCompletion(reply, key.Model, key.Prompt, key.Usage))
            : WriteCompletion(reply, model, prompt, usage);

    public static LoopbackReply Default { get; } = LoopbackReply.Answer(LoopbackReply.DefaultText);

    // The SSE events of a streamed reply: the reply in `chunks` pieces, a chunk with the finish reason, a usage chunk
    // unless left out, and the end marker
    public IReadOnlyList<byte[]> Stream(LoopbackReply reply, string model, int prompt, bool usage, int chunks)
    {
        var id = NextId("chatcmpl");
        var toolCallId = reply.IsToolCall ? NextId("call") : null;
        var whole = reply.Text ?? reply.Arguments ?? "";
        var events = new List<byte[]>();

        foreach (var (piece, index) in Pieces(whole, chunks).Select((piece, index) => (piece, index)))
            events.Add(Event(writer => WriteChunk(writer, id, model, reply, toolCallId, piece, first: index == 0)));

        events.Add(Event(writer => WriteFinish(writer, id, model, reply)));
        if (usage) events.Add(Event(writer => WriteUsageChunk(writer, id, model, prompt, CompletionTokens(reply))));
        events.Add("data: [DONE]\n\n"u8.ToArray());

        return events;
    }

    public static byte[] Error(int status, string message, string type, string code) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteStartObject("error");
            writer.WriteString("message", message);
            writer.WriteString("type", type);
            writer.WriteString("code", code);
            writer.WriteNumber("status", status);
            writer.WriteEndObject();
            writer.WriteEndObject();
        });

    public static byte[] Models(string model) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("object", "list");
            writer.WriteStartArray("data");
            writer.WriteStartObject();
            writer.WriteString("id", model);
            writer.WriteString("object", "model");
            writer.WriteNumber("created", 0);
            writer.WriteString("owned_by", "loopback");
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteEndObject();
        });

    private byte[] WriteCompletion(LoopbackReply reply, string model, int prompt, bool usage) =>
        Write(writer =>
        {
            WriteHead(writer, NextId("chatcmpl"), "chat.completion", model);
            writer.WriteStartArray("choices");
            writer.WriteStartObject();
            writer.WriteNumber("index", 0);
            writer.WriteStartObject("message");
            writer.WriteString("role", "assistant");
            if (reply.IsToolCall)
            {
                writer.WriteNull("content");
                writer.WriteStartArray("tool_calls");
                WriteToolCall(writer, NextId("call"), reply.ToolName!, reply.Arguments ?? "{}", withIndex: false);
                writer.WriteEndArray();
            }
            else
            {
                writer.WriteString("content", reply.Text);
            }

            writer.WriteEndObject();
            writer.WriteString("finish_reason", reply.IsToolCall ? "tool_calls" : "stop");
            writer.WriteEndObject();
            writer.WriteEndArray();
            if (usage) WriteUsage(writer, model, prompt, CompletionTokens(reply));
            writer.WriteEndObject();
        });

    private static void WriteChunk(
        Utf8JsonWriter writer,
        string id,
        string model,
        LoopbackReply reply,
        string? toolCallId,
        string piece,
        bool first)
    {
        WriteHead(writer, id, "chat.completion.chunk", model);
        writer.WriteStartArray("choices");
        writer.WriteStartObject();
        writer.WriteNumber("index", 0);
        writer.WriteStartObject("delta");
        if (first) writer.WriteString("role", "assistant");
        if (reply.IsToolCall)
        {
            writer.WriteStartArray("tool_calls");
            if (first) WriteToolCall(writer, toolCallId!, reply.ToolName!, piece, withIndex: true);
            else WriteArgumentsPiece(writer, piece);
            writer.WriteEndArray();
        }
        else
        {
            writer.WriteString("content", piece);
        }

        writer.WriteEndObject();
        writer.WriteNull("finish_reason");
        writer.WriteEndObject();
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteFinish(Utf8JsonWriter writer, string id, string model, LoopbackReply reply)
    {
        WriteHead(writer, id, "chat.completion.chunk", model);
        writer.WriteStartArray("choices");
        writer.WriteStartObject();
        writer.WriteNumber("index", 0);
        writer.WriteStartObject("delta");
        writer.WriteEndObject();
        writer.WriteString("finish_reason", reply.IsToolCall ? "tool_calls" : "stop");
        writer.WriteEndObject();
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteUsageChunk(Utf8JsonWriter writer, string id, string model, int prompt, int completion)
    {
        WriteHead(writer, id, "chat.completion.chunk", model);
        writer.WriteStartArray("choices");
        writer.WriteEndArray();
        WriteUsage(writer, model, prompt, completion);
        writer.WriteEndObject();
    }

    private static void WriteHead(Utf8JsonWriter writer, string id, string kind, string model)
    {
        writer.WriteStartObject();
        writer.WriteString("id", id);
        writer.WriteString("object", kind);
        writer.WriteNumber("created", 0);
        writer.WriteString("model", model);
    }

    private static void WriteToolCall(Utf8JsonWriter writer, string id, string name, string arguments, bool withIndex)
    {
        writer.WriteStartObject();
        if (withIndex) writer.WriteNumber("index", 0);
        writer.WriteString("id", id);
        writer.WriteString("type", "function");
        writer.WriteStartObject("function");
        writer.WriteString("name", name);
        writer.WriteString("arguments", arguments);
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void WriteArgumentsPiece(Utf8JsonWriter writer, string piece)
    {
        writer.WriteStartObject();
        writer.WriteNumber("index", 0);
        writer.WriteStartObject("function");
        writer.WriteString("arguments", piece);
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    // The model loopback-cached reports half of each prompt as read from the provider's cache, as OpenAI's API does
    private static void WriteUsage(Utf8JsonWriter writer, string model, int prompt, int completion)
    {
        writer.WriteStartObject("usage");
        writer.WriteNumber("prompt_tokens", prompt);
        writer.WriteNumber("completion_tokens", completion);
        writer.WriteNumber("total_tokens", prompt + completion);
        if (model == LoopbackProvider.CachedModel)
        {
            writer.WriteStartObject("prompt_tokens_details");
            writer.WriteNumber("cached_tokens", prompt / 2);
            writer.WriteEndObject();
        }

        writer.WriteEndObject();
    }

    private static IEnumerable<string> Pieces(string whole, int chunks)
    {
        var size = Math.Max(1, (whole.Length + chunks - 1) / Math.Max(1, chunks));

        for (var start = 0; start < whole.Length; start += size)
            yield return whole.Substring(start, Math.Min(size, whole.Length - start));

        if (whole.Length == 0) yield return "";
    }

    private static byte[] Event(Action<Utf8JsonWriter> write)
    {
        var json = Write(write);
        var line = new byte[json.Length + 8];
        "data: "u8.CopyTo(line);
        json.CopyTo(line, 6);
        "\n\n"u8.CopyTo(line.AsSpan(6 + json.Length));

        return line;
    }

    private static byte[] Write(Action<Utf8JsonWriter> write)
    {
        var buffer = new ArrayBufferWriter<byte>(512);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            write(writer);
        }

        return buffer.WrittenSpan.ToArray();
    }

    private string NextId(string prefix) =>
        string.Concat(prefix, "-", Interlocked.Increment(ref _ids).ToString(CultureInfo.InvariantCulture));
}
