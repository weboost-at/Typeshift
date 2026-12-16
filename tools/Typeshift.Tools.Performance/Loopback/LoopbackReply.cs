namespace Typeshift.Tools.Performance.Loopback;

// One answer of the loopback: a text, or a call of a tool with its JSON arguments
internal sealed record LoopbackReply(string? Text, string? ToolName = null, string? Arguments = null)
{
    public const string DefaultText = "The loopback provider answers this request.";

    public static LoopbackReply Answer(string text) => new(text);

    public static LoopbackReply ToolCall(string name, string arguments) => new(Text: null, name, arguments);

    public bool IsToolCall => ToolName is not null;
}
