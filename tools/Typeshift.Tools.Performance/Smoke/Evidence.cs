using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Typeshift.Tools.Performance.Smoke;

internal sealed record SpanEvent(string Name, IReadOnlyDictionary<string, string> Tags);

internal sealed record Observed(
    string Name,
    string Operation,
    ActivityTraceId Trace,
    ActivitySpanId Id,
    ActivitySpanId Parent,
    IReadOnlyDictionary<string, string> Tags,
    IReadOnlyList<SpanEvent> Events,
    bool Failed)
{
    public string Tag(string key) => Tags.TryGetValue(key, out var value) ? value : "";

    public long? Tokens(string key) => long.TryParse(Tag(key), out var count) ? count : null;
}

internal sealed record LogLine(string Category, int Id, string Name, LogLevel Level, string Text);

// What the library shows of a run, read back: the spans of its ActivitySource and the log lines of its category, kept
// in memory. A check begins a scope, which starts a root activity, so the spans of that check, and no other, share its
// trace. Texts are kept to be searched for a secret and are never printed
internal sealed class Evidence : IDisposable
{
    private const string SmokeSource = "Typeshift.Smoke";

    private readonly ConcurrentQueue<Observed> _spans = new();
    private readonly ActivityListener _listener;
    private readonly ActivitySource _source = new(SmokeSource);

    public Evidence()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is "Typeshift" or SmokeSource,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = Record
        };

        ActivitySource.AddActivityListener(_listener);
    }

    public LogSink Logs { get; } = new();

    public Scope Begin() =>
        new(this, _source.StartActivity("smoke.check", ActivityKind.Internal, parentContext: default)!);

    public void Dispose()
    {
        _listener.Dispose();
        _source.Dispose();
    }

    private void Record(Activity activity)
    {
        var tags = activity.TagObjects.ToDictionary(
            tag => tag.Key,
            tag => Convert.ToString(tag.Value, System.Globalization.CultureInfo.InvariantCulture) ?? "");

        var events = activity.Events
            .Select(each => new SpanEvent(
                each.Name,
                each.Tags.ToDictionary(
                    tag => tag.Key,
                    tag => Convert.ToString(tag.Value, System.Globalization.CultureInfo.InvariantCulture) ?? "")))
            .ToList();

        var operation = tags.TryGetValue("gen_ai.operation.name", out var named) ? named : activity.OperationName;
        _spans.Enqueue(new Observed(
            activity.OperationName,
            operation,
            activity.TraceId,
            activity.SpanId,
            activity.ParentSpanId,
            tags,
            events,
            activity.Status == ActivityStatusCode.Error));
    }

    internal sealed class Scope : IDisposable
    {
        private readonly Evidence _owner;
        private readonly Activity _root;
        private readonly int _logsFrom;

        public Scope(Evidence owner, Activity root)
        {
            _owner = owner;
            _root = root;
            _logsFrom = owner.Logs.Count;
        }

        public IReadOnlyList<Observed> Spans =>
            [.. _owner._spans.Where(span => span.Trace == _root.TraceId && span.Name != "smoke.check")];

        public IReadOnlyList<LogLine> Lines => _owner.Logs.Since(_logsFrom);

        public IReadOnlyList<Observed> Of(string operation) => [.. Spans.Where(span => span.Operation == operation)];

        public IReadOnlyList<SpanEvent> Events(string name) =>
            [.. Spans.SelectMany(span => span.Events).Where(each => each.Name == name)];

        // Whether any tag, event tag or log text of the scope holds the secret
        public bool Holds(string secret)
        {
            bool Has(string text) => text.Contains(secret, StringComparison.Ordinal);

            return Spans.Any(span => span.Tags.Values.Any(Has) || span.Events.Any(each => each.Tags.Values.Any(Has)))
                || Lines.Any(line => Has(line.Text));
        }

        public void Dispose() => _root.Stop();
    }

    internal sealed class LogSink : ILoggerProvider
    {
        private readonly List<LogLine> _lines = [];

        public int Count
        {
            get
            {
                lock (_lines) return _lines.Count;
            }
        }

        public IReadOnlyList<LogLine> Since(int index)
        {
            lock (_lines) return [.. _lines.Skip(index)];
        }

        public ILogger CreateLogger(string categoryName) => new Sink(this, categoryName);

        public void Dispose()
        {
        }

        private sealed class Sink(LogSink owner, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                var text = formatter(state, exception) + exception;
                var line = new LogLine(category, eventId.Id, eventId.Name ?? "", logLevel, text);
                lock (owner._lines) owner._lines.Add(line);
            }
        }
    }
}
