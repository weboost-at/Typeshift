using Microsoft.Extensions.AI;

namespace Typeshift.Tools.Performance.Scenarios;

// The conversations scenarios start from: entries of a question and its answer, and entries of a tool call with a
// long result for the compaction that clears results
internal static class Seeds
{
    public static IReadOnlyList<ChatMessage> Messages(int entries) =>
        [.. Enumerable.Range(0, entries).SelectMany(index => Pair(index))];

    public static async Task StoreAsync(
        ITypeshiftStore<Guid> store,
        Guid conversation,
        int entries,
        TimeProvider time,
        CancellationToken ct)
    {
        for (var index = 0; index < entries; index++)
        {
            await store.AppendConversationAsync(conversation, Entry(Pair(index), time), ct);
        }
    }

    // Entries of a read tool whose results are long, the history that clearing alone brings under the target
    public static async Task StoreToolResultsAsync(
        ITypeshiftStore<Guid> store,
        Guid conversation,
        int entries,
        TimeProvider time,
        CancellationToken ct)
    {
        for (var index = 0; index < entries; index++)
        {
            var id = $"call-{index}";
            ChatMessage[] messages =
            [
                new(ChatRole.User, $"Where is order A-{index}?"),
                new(ChatRole.Assistant, [new FunctionCallContent(id, "get_order_status", Arguments(index))]),
                new(ChatRole.Tool, [new FunctionResultContent(id, new string('r', 2_000))]),
                new(ChatRole.Assistant, $"Order A-{index} has shipped.")
            ];

            await store.AppendConversationAsync(conversation, Entry(messages, time), ct);
        }
    }

    private static Dictionary<string, object?> Arguments(int index) => new() { ["orderId"] = $"A-{index}" };

    private static ChatMessage[] Pair(int index) =>
    [
        new(ChatRole.User, $"Where is order A-{index}? Please tell me what you know about it, and when it ships."),
        new(ChatRole.Assistant, $"Order A-{index} has shipped and arrives within three working days; nothing is open.")
    ];

    private static ConversationEntry Entry(IReadOnlyList<ChatMessage> messages, TimeProvider time) =>
        new()
        {
            Agent = "PlainAgent",
            At = time.GetUtcNow(),
            Messages = messages,
            EndsRun = true
        };
}
