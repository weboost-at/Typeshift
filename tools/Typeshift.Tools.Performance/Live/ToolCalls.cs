using System.Globalization;
using Microsoft.Extensions.AI;

namespace Typeshift.Tools.Performance.Live;

// The runs whose answer holds a call of a tool: a run the model answered without one timed no round trip, and its row
// says how many did
internal sealed class ToolCalls
{
    private int _runs;
    private int _called;

    public string Note => string.Create(CultureInfo.InvariantCulture, $"{_called} of {_runs} runs called the tool");

    public ChatResponse Read(ChatResponse response)
    {
        Interlocked.Increment(ref _runs);
        if (response.Messages.SelectMany(message => message.Contents).OfType<FunctionCallContent>().Any())
            Interlocked.Increment(ref _called);

        return response;
    }
}
