using System.Collections.Concurrent;
using System.Diagnostics;
using Typeshift.Tools.Performance.Plain;

namespace Typeshift.Tools.Performance.Measuring;

// Records the spans of the three sources a measurement reads and computes the self time of a run from them: its wall
// time minus the union of its chat spans and of those execute_tool spans that hold no invoke_agent. A run is the
// perf.run activity the sampler starts as a root, so spans group by TraceId whatever else runs at the same time
internal sealed class SpanClock : IDisposable
{
    public const string RunSource = "Typeshift.Performance";
    public const string PlainSource = PlainPipeline.SpanSource;

    private readonly ConcurrentDictionary<ActivityTraceId, ConcurrentQueue<Span>> _spans = new();
    private readonly ActivityListener _listener;

    public SpanClock()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is "Typeshift" or PlainSource or RunSource,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = Record
        };

        ActivitySource.AddActivityListener(_listener);
    }

    public int Traces => _spans.Count;

    public void Dispose() => _listener.Dispose();

    // The spans of one trace, removed from the clock; the self time of the run that trace holds, in microseconds
    public double TakeSelfTime(ActivityTraceId trace) =>
        _spans.TryRemove(trace, out var spans) ? SelfTime([.. spans]) : double.NaN;

    // The self time of every trace the clock holds, which it forgets
    public IReadOnlyList<double> TakeSelfTimes()
    {
        var times = new List<double>();
        foreach (var trace in _spans.Keys) times.Add(TakeSelfTime(trace));

        return times;
    }

    public static double SelfTime(IReadOnlyList<Span> spans)
    {
        var runs = spans.Where(span => span.Operation == "perf.run").ToList();
        if (runs.Count == 0) return double.NaN;

        var run = runs[0];

        var holdingAgents = AncestorsOfAgents(spans);
        var covered = spans
            .Where(span => span.Operation == "chat"
                || span.Operation == "execute_tool" && !holdingAgents.Contains(span.Id))
            .Select(span => (Start: Math.Max(span.Start, run.Start), End: Math.Min(span.End, run.End)))
            .Where(interval => interval.End > interval.Start)
            .OrderBy(interval => interval.Start)
            .ToList();

        long union = 0;
        var from = long.MinValue;
        foreach (var (start, end) in covered)
        {
            var begin = Math.Max(start, from);
            if (end > begin) union += end - begin;
            from = Math.Max(from, end);
        }

        return (run.End - run.Start - union) / (double)TimeSpan.TicksPerMicrosecond;
    }

    // The ids of every span that has an invoke_agent span below it
    private static HashSet<ActivitySpanId> AncestorsOfAgents(IReadOnlyList<Span> spans)
    {
        var parents = spans.ToDictionary(span => span.Id, span => span.Parent);
        var ancestors = new HashSet<ActivitySpanId>();

        foreach (var agent in spans.Where(span => span.Operation == "invoke_agent"))
        {
            var parent = agent.Parent;
            while (parents.TryGetValue(parent, out var next) && ancestors.Add(parent)) parent = next;
        }

        return ancestors;
    }

    private void Record(Activity activity)
    {
        var operation = activity.GetTagItem("gen_ai.operation.name") as string
            ?? (activity.OperationName == "perf.run" ? "perf.run" : activity.DisplayName.Split(' ')[0]);

        // A trace whose root stops without being a run is not a measurement: nothing would ever take it
        if (operation != "perf.run" && activity.Parent is null && activity.ParentSpanId == default)
        {
            _spans.TryRemove(activity.TraceId, out _);
            return;
        }

        var start = activity.StartTimeUtc.Ticks;
        var span = new Span(activity.SpanId, activity.ParentSpanId, operation, start, start + activity.Duration.Ticks);
        _spans.GetOrAdd(activity.TraceId, _ => new ConcurrentQueue<Span>()).Enqueue(span);
    }

    internal readonly record struct Span(
        ActivitySpanId Id,
        ActivitySpanId Parent,
        string Operation,
        long Start,
        long End);
}
