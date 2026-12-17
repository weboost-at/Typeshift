#pragma warning disable MEAI001 // the summarizing reducer is evaluation-only in 10.11.1, and M6 measures it
using Microsoft.Extensions.AI;

namespace Typeshift.Tools.Performance.Plain;

// Compaction as an app gets it from Microsoft.Extensions.AI: a reducer that keeps the last messages and summarizes the
// rest in one model call once more than the target and the threshold are held
internal static class PlainReducer
{
    private const int KeptMessages = 10;
    private const int Threshold = 5;

    public static IChatReducer Summarizing(IChatClient summarizer) =>
        new SummarizingChatReducer(summarizer, KeptMessages, Threshold);
}

#pragma warning restore MEAI001
