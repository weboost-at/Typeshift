using System.Diagnostics;
using System.Globalization;

namespace Typeshift;

// D95: a listener over the spans every run records already, which prints only the runs that carry it. It samples
// AllData, never AllDataAndRecorded, so what an exporter receives and the sampled flag a request carries stay the
// app's sampler's. A line is one WriteLine on a synchronized writer, so lines of concurrent runs never mix
internal sealed class ConsoleTrace : IDisposable
{
    // The custom property of a run's span that names the trace printing it
    private const string Mark = "typeshift.console_trace";

    private const int MaxContent = 200;

    private readonly TextWriter _writer;
    private readonly ActivityListener _listener;
    private volatile bool _stopped;

    public ConsoleTrace(TextWriter writer)
    {
        _writer = TextWriter.Synchronized(writer);
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == Telemetry.SourceName,
            Sample = Sample,
            ActivityStopped = Stopped
        };

        ActivitySource.AddActivityListener(_listener);
    }

    // Before the run's first child span, so every span under the run finds the mark by its parents
    public void Started(Activity? run)
    {
        if (run is null || _stopped) return;

        run.SetCustomProperty(Mark, this);

        try
        {
            Write(run, StartOf(run));
        }
        catch (Exception)
        {
            // A trace is no part of the run: what fails in it stops the trace, and the run goes on. The container
            // disposes the listener, never the runtime's loop that notifies it, so it keeps sampling until then
            _stopped = true;
        }
    }

    public void Dispose()
    {
        _stopped = true;
        _listener.Dispose();
    }

    private static ActivitySamplingResult Sample(ref ActivityCreationOptions<ActivityContext> options) =>
        ActivitySamplingResult.AllData;

    // On the thread that stops the span, which is the run's own: nothing may escape it
    private void Stopped(Activity span)
    {
        if (_stopped) return;

        try
        {
            Print(span);
        }
        catch (Exception)
        {
            // A trace is no part of the run: what fails in it stops the trace, and the run goes on. The container
            // disposes the listener, never the runtime's loop that notifies it, so it keeps sampling until then
            _stopped = true;
        }
    }

    private void Print(Activity span)
    {
        if (RunOf(span) is not { } run) return;

        switch (span.GetTagItem("gen_ai.operation.name"))
        {
            case "chat":
                Write(run, ChatOf(span));
                break;
            case "execute_tool":
                Write(run, ToolOf(span));
                break;
            case "invoke_agent":
                foreach (var step in span.Events)
                {
                    if (EventOf(step) is { } line) Write(run, line);
                }

                Write(run, EndOf(span));
                break;
        }
    }

    // The span's own run, when this trace prints it: a span whose nearest run is another runtime's, or a run of no
    // trace, writes nothing
    private Activity? RunOf(Activity span)
    {
        for (var current = span; current is not null; current = current.Parent)
        {
            if (current.GetTagItem("gen_ai.operation.name") is "invoke_agent")
                return current.GetCustomProperty(Mark) == this ? current : null;
        }

        return null;
    }

    private void Write(Activity run, string step) => _writer.WriteLine(LineOf(run, step));

    // [typeshift <tag>] <indent><agent>: <step>, the tag the outermost traced run's, two spaces for each traced run
    // between
    private string LineOf(Activity run, string step)
    {
        var outermost = run;
        var depth = 0;

        for (var current = run.Parent; current is not null; current = current.Parent)
        {
            if (current.GetCustomProperty(Mark) != this) continue;

            outermost = current;
            depth++;
        }

        var tag = outermost.SpanId.ToHexString()[..6];
        var indent = new string(' ', depth * 2);

        return $"[typeshift {tag}] {indent}{run.GetTagItem("gen_ai.agent.name")}: {step}";
    }

    private static string StartOf(Activity run)
    {
        var line = "run started";

        if (run.GetTagItem("gen_ai.request.model") is string model) line += $", {model}";
        if (run.GetTagItem("typeshift.provider") is string provider) line += $" on {provider}";
        if (run.GetTagItem("gen_ai.conversation.id") is string conversation) line += $", conversation {conversation}";
        return line;
    }

    private static string ChatOf(Activity span)
    {
        var model = span.GetTagItem("gen_ai.response.model") ?? span.GetTagItem("gen_ai.request.model");
        var line = $"chat {model}, {Seconds(span)}{Tokens(span)}";

        if (span.Status is ActivityStatusCode.Error) line += $", failed: {span.GetTagItem("error.type")}";
        return line;
    }

    private static string ToolOf(Activity span)
    {
        var line = $"tool {span.GetTagItem("gen_ai.tool.name")}, {Seconds(span)}";

        if (span.Status is ActivityStatusCode.Error)
            line += $", failed: {span.GetTagItem("error.type")}: {OneLine(span.StatusDescription)}";

        return line + Content(span, "arguments", "gen_ai.tool.call.arguments")
            + Content(span, "result", "gen_ai.tool.call.result");
    }

    private static string EndOf(Activity run)
    {
        if (run.Status is ActivityStatusCode.Error)
            return $"run failed, {Seconds(run)}, {run.GetTagItem("error.type")}: {OneLine(run.StatusDescription)}";

        var waiting = run.GetTagItem("typeshift.decisions.asked") switch
        {
            1 => " waiting for 1 decision",
            int asked and > 1 => string.Create(CultureInfo.InvariantCulture, $" waiting for {asked} decisions"),
            _ => ""
        };

        return $"run ended{waiting}, {Seconds(run)}{Tokens(run)}";
    }

    private static string? EventOf(ActivityEvent step)
    {
        var tags = step.Tags.ToDictionary(tag => tag.Key, tag => tag.Value);

        return step.Name switch
        {
            "typeshift.model.retry" => $"retry {Pair(tags, "from")} after {tags["typeshift.model.failure"]}",
            "typeshift.model.fallback" =>
                $"fallback from {Pair(tags, "from")} to {Pair(tags, "to")} after {tags["typeshift.model.failure"]}",
            "typeshift.decision.asked" => AskedOf(tags),
            "typeshift.decision.settled" => SettledOf(tags),
            _ => null
        };
    }

    private static string Pair(Dictionary<string, object?> tags, string side)
    {
        var model = tags.GetValueOrDefault($"typeshift.model.{side}.model");

        return tags.GetValueOrDefault($"typeshift.model.{side}.provider") is { } provider
            ? $"{model} on {provider}"
            : $"{model}";
    }

    private static string AskedOf(Dictionary<string, object?> tags)
    {
        var asks = tags.GetValueOrDefault("typeshift.decision.kind") switch
        {
            "plan" => "asks approval of the plan",
            "question" => "asks questions",
            _ => $"asks approval of {tags.GetValueOrDefault("gen_ai.tool.name")}"
        };

        return asks + Decision(tags) + Content(tags, "arguments", "gen_ai.tool.call.arguments");
    }

    private static string SettledOf(Dictionary<string, object?> tags) =>
        $"{tags.GetValueOrDefault("gen_ai.tool.name")} {tags.GetValueOrDefault("typeshift.decision.outcome")}"
        + Decision(tags)
        + Content(tags, "result", "gen_ai.tool.call.result");

    private static string Decision(Dictionary<string, object?> tags) =>
        tags.GetValueOrDefault("typeshift.decision.id") is { } id ? $", decision {id}" : "";

    private static string Tokens(Activity span) =>
        (span.GetTagItem("gen_ai.usage.input_tokens"), span.GetTagItem("gen_ai.usage.output_tokens")) switch
        {
            ({ } input, { } output) => string.Create(
                CultureInfo.InvariantCulture,
                $", {input} in / {output} out tokens"),
            _ => ""
        };

    private static string Seconds(Activity span) =>
        string.Create(CultureInfo.InvariantCulture, $"{span.Duration.TotalSeconds:0.00} s");

    private static string Content(Activity span, string name, string tag) =>
        span.GetTagItem(tag) is { } value ? Cut(name, value) : "";

    private static string Content(Dictionary<string, object?> tags, string name, string tag) =>
        tags.GetValueOrDefault(tag) is { } value ? Cut(name, value) : "";

    // Content only where the span carries it, which is where message capture is on (D36), on one line
    private static string Cut(string name, object value)
    {
        var text = OneLine(Convert.ToString(value, CultureInfo.InvariantCulture));

        return text.Length > MaxContent ? $", {name} {text[..MaxContent]}..." : $", {name} {text}";
    }

    private static string OneLine(string? text) => (text ?? "").Replace('\r', ' ').Replace('\n', ' ');
}
