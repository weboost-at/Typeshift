using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Clients;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;
using Typeshift.Tools.Performance.Scenarios;
using ScenarioRig = Typeshift.Tools.Performance.Scenarios.Rig;

namespace Typeshift.Tools.Performance.Checks;

// The checks of `measure`: its statistics against known vectors, the self time against spans made by hand, that A and
// B send the same request, that each scenario makes the model calls it says, and that every scenario runs
internal sealed partial class SelfCheck
{
    private (string Name, Func<Task> Check)[] MeasureChecks() =>
    [
        (nameof(Given_Known_Samples_Median_P95_And_Ci_Ranks_Match), Given_Known_Samples_Median_P95_And_Ci_Ranks_Match),
        (nameof(Given_Thirds_That_Drift_The_Samples_Are_Unstable), Given_Thirds_That_Drift_The_Samples_Are_Unstable),
        (nameof(Given_Overlapping_Model_Calls_Their_Time_Is_Subtracted_Once),
            Given_Overlapping_Model_Calls_Their_Time_Is_Subtracted_Once),
        (nameof(Given_A_Tool_That_Holds_An_Agent_Only_The_Agents_Model_Calls_Are_Subtracted),
            Given_A_Tool_That_Holds_An_Agent_Only_The_Agents_Model_Calls_Are_Subtracted),
        (nameof(Given_Runs_At_The_Same_Time_Their_Spans_Stay_In_Their_Own_Trace),
            Given_Runs_At_The_Same_Time_Their_Spans_Stay_In_Their_Own_Trace),
        (nameof(Given_A_Limited_Effort_It_Keeps_The_Warmup_Time), Given_A_Limited_Effort_It_Keeps_The_Warmup_Time),
        (nameof(Given_A_Listener_That_Allocates_On_Stop_The_Bytes_Of_A_Run_Do_Not_Hold_It),
            Given_A_Listener_That_Allocates_On_Stop_The_Bytes_Of_A_Run_Do_Not_Hold_It),
        (nameof(Given_A_Trace_Without_A_Run_The_Clock_Drops_It), Given_A_Trace_Without_A_Run_The_Clock_Drops_It),
        (nameof(Given_An_Id_Of_M2_It_Runs_M1_And_An_Unknown_Id_Exits_2),
            Given_An_Id_Of_M2_It_Runs_M1_And_An_Unknown_Id_Exits_2),
        (nameof(Given_A_And_B_The_Request_Bodies_Are_The_Same), Given_A_And_B_The_Request_Bodies_Are_The_Same),
        (nameof(Given_Each_Scenario_Its_Runs_Make_The_Model_Calls_It_Names),
            Given_Each_Scenario_Its_Runs_Make_The_Model_Calls_It_Names),
        (nameof(Given_A_Provider_Document_The_Live_Connector_Builds_The_Client_Of_The_Target),
            Given_A_Provider_Document_The_Live_Connector_Builds_The_Client_Of_The_Target),
        (nameof(Given_Each_Scenario_It_Runs_Three_Times_Without_Error),
            Given_Each_Scenario_It_Runs_Three_Times_Without_Error)
    ];

    private Task Given_Known_Samples_Median_P95_And_Ci_Ranks_Match()
    {
        double[] twenty = [.. Enumerable.Range(1, 20).Reverse().Select(value => (double)value)];
        double[] ten = [.. Enumerable.Range(1, 10).Select(value => (double)value)];

        Expect(Statistics.Median(twenty) == 10, $"the median of 1 to 20 is {Statistics.Median(twenty)}");
        Expect(Statistics.Percentile(twenty, 95) == 19, $"the p95 of 1 to 20 is {Statistics.Percentile(twenty, 95)}");
        Expect(Statistics.Median(ten[..9]) == 5, "the median of 1 to 9");
        Expect(Statistics.MedianInterval(ten) == (2, 9), $"the interval of n = 10 is {Statistics.MedianInterval(ten)}");
        Expect(
            Statistics.MedianInterval([.. twenty]) == (6, 15),
            $"the interval of n = 20 is {Statistics.MedianInterval([.. twenty])}");
        Expect(Statistics.Slope(ten, [.. ten.Select(value => 2 * value + 1)]) == 2, "the slope of 2x + 1");
        return Task.CompletedTask;
    }

    private Task Given_Thirds_That_Drift_The_Samples_Are_Unstable()
    {
        double[] steady = [10, 10, 10, 10, 10, 10, 10, 10, 10];
        double[] drifting = [10, 10, 10, 10, 10, 10, 20, 20, 20];

        Expect(Statistics.Stable(steady, 0.10), "steady samples are unstable");
        Expect(!Statistics.Stable(drifting, 0.10), "samples that doubled in the last third are stable");
        return Task.CompletedTask;
    }

    private Task Given_Overlapping_Model_Calls_Their_Time_Is_Subtracted_Once()
    {
        var run = Span("perf.run", 0, 100);
        SpanClock.Span[] spans = [run, Span("chat", 10, 30), Span("chat", 20, 50), Span("execute_tool", 60, 70)];

        var self = SpanClock.SelfTime(spans);

        Expect(self == 50_000, $"{self} us of self time for 100 ms with 50 ms of calls, overlap counted once");
        return Task.CompletedTask;
    }

    private Task Given_A_Tool_That_Holds_An_Agent_Only_The_Agents_Model_Calls_Are_Subtracted()
    {
        var run = Span("perf.run", 0, 100);
        var tool = Span("execute_tool", 20, 80);
        var agent = Span("invoke_agent", 25, 75, tool.Id);
        SpanClock.Span[] spans = [run, tool, agent, Span("chat", 30, 50, agent.Id), Span("chat", 0, 20)];

        var self = SpanClock.SelfTime(spans);

        Expect(self == 60_000, $"{self} us of self time, 100 ms less two calls of 20 ms");
        return Task.CompletedTask;
    }

    private async Task Given_Runs_At_The_Same_Time_Their_Spans_Stay_In_Their_Own_Trace()
    {
        using var clock = new SpanClock();
        using var runs = new ActivitySource(SpanClock.RunSource);
        using var raw = new ActivitySource(SpanClock.RawSource);

        async Task<(ActivityTraceId Trace, double Self)> One(TimeSpan model)
        {
            using var run = runs.StartActivity("perf.run", ActivityKind.Internal, parentContext: default)!;
            using (var chat = raw.StartActivity("chat")!)
            {
                chat.SetTag("gen_ai.operation.name", "chat");
                await Task.Delay(model, time);
            }

            await Task.Delay(TimeSpan.FromMilliseconds(5), time);
            run.Stop();
            return (run.TraceId, clock.TakeSelfTime(run.TraceId));
        }

        var both = await Task.WhenAll(One(TimeSpan.FromMilliseconds(40)), One(TimeSpan.FromMilliseconds(80)));

        Expect(both[0].Trace != both[1].Trace, "two runs at once share a trace");
        Expect(
            both.All(result => result.Self is >= 2_000 and < 30_000),
            $"the self times {both[0].Self}, {both[1].Self} us");
    }

    private Task Given_A_Limited_Effort_It_Keeps_The_Warmup_Time()
    {
        var limited = Effort.Full.Limited(pairs: 100, warmup: 20);

        Expect(limited.WarmupTime == Effort.Full.WarmupTime, $"the warm-up lasts {limited.WarmupTime}");
        Expect(limited.Warmup == 20, $"the warm-up is {limited.Warmup} runs");
        return Task.CompletedTask;
    }

    private async Task Given_A_Listener_That_Allocates_On_Stop_The_Bytes_Of_A_Run_Do_Not_Hold_It()
    {
        using var spans = new SpanClock();
        var sink = new List<byte[]>();
        using var allocating = new ActivityListener
        {
            ShouldListenTo = source => source.Name == SpanClock.RunSource,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _ =>
            {
                lock (sink) sink.Add(new byte[200_000]);
            }
        };

        ActivitySource.AddActivityListener(allocating);
        var variant = Variant.Of("nothing", _ => Task.CompletedTask);

        var result = await new Sampler(time, spans, Effort.Smoke).PairAsync(variant, variant, CancellationToken.None);

        var bytes = Statistics.Median([.. result.B.Select(sample => sample.Bytes)]);
        Expect(bytes < 100_000, $"a run that allocates nothing is charged {bytes:N0} bytes");
    }

    private Task Given_A_Trace_Without_A_Run_The_Clock_Drops_It()
    {
        using var clock = new SpanClock();
        using var raw = new ActivitySource(SpanClock.RawSource);
        using var runs = new ActivitySource(SpanClock.RunSource);

        raw.StartActivity("chat", ActivityKind.Internal, parentContext: default)!.Dispose();
        var heldBeforeRun = clock.Traces;
        var run = runs.StartActivity("perf.run", ActivityKind.Internal, parentContext: default)!;
        run.Stop();

        Expect(heldBeforeRun == 0, $"the clock holds {heldBeforeRun} traces of no run");
        Expect(clock.Traces == 1, $"the clock holds {clock.Traces} traces after one run");
        Expect(!double.IsNaN(clock.TakeSelfTime(run.TraceId)), "the run's trace has no self time");
        return Task.CompletedTask;
    }

    private async Task Given_An_Id_Of_M2_It_Runs_M1_And_An_Unknown_Id_Exits_2()
    {
        var selected = ScenarioList.Select("M2").Select(scenario => scenario.Id);

        var exit = await new MeasureCommand(time).RunAsync(Effort.Smoke, "M99");

        Expect(selected.SequenceEqual(["M1"]), $"M2 selects {string.Join(", ", selected)}");
        Expect(ScenarioList.Select("M99").Count == 0, "an unknown id selects a scenario");
        Expect(exit == 2, $"an unknown id exits {exit}");
    }

    private async Task Given_A_And_B_The_Request_Bodies_Are_The_Same()
    {
        foreach (var rounds in new[] { 0, 1 })
        {
            var loopback = new LoopbackProvider(time)
            {
                ToolRounds = rounds,
                DefaultToolArguments = ScenarioContext.OrderArguments,
                CaptureBodies = true
            };

            await using var rig = await ScenarioRig.CreateAsync(loopback);
            await using var host = rig.Host<ToolAgent>();
            var raw = await rig.RawAsync(host);

            await raw.AskAsync(ScenarioContext.Prompt, CancellationToken.None);
            var a = loopback.LastBody;
            await host.RunAsync(ScenarioContext.Prompt);
            var b = loopback.LastBody;

            var (textA, textB) = (Normalized(a), Normalized(b));
            var at = textA.Zip(textB, (x, y) => x == y).TakeWhile(same => same).Count();

            Expect(textA == textB, $"with {rounds} tool rounds, the bodies differ at {at}: A "
                + $"{textA[Math.Max(0, at - 40)..Math.Min(textA.Length, at + 80)]} and B "
                + textB[Math.Max(0, at - 40)..Math.Min(textB.Length, at + 80)]);
        }
    }

    private async Task Given_Each_Scenario_Its_Runs_Make_The_Model_Calls_It_Names()
    {
        using var spans = new SpanClock();
        var context = new ScenarioContext(
            time,
            new Sampler(time, spans, Effort.Smoke),
            new Report("", Effort.Smoke),
            spans);

        await using (var rig = await context.RigAsync())
        {
            await using var host = rig.Host<CompactingAgent>();
            var cleared = Guid.CreateVersion7();
            await Seeds.StoreToolResultsAsync(
                rig.Store,
                cleared,
                CompactionScenario.ClearedEntries,
                time,
                CancellationToken.None);
            await host.WithConversationId(cleared).RunAsync(ScenarioContext.Prompt);
            Expect(rig.Loopback.Requests == 1, $"compaction by clearing made {rig.Loopback.Requests} model calls");

            var summarized = Guid.CreateVersion7();
            await Seeds.StoreAsync(
                rig.Store,
                summarized,
                CompactionScenario.SummarizedEntries,
                time,
                CancellationToken.None);
            await host.WithConversationId(summarized).RunAsync(ScenarioContext.Prompt);
            Expect(rig.Loopback.Requests == 3, $"compaction by summary made {rig.Loopback.Requests - 1} model calls");
        }

        var asking = new LoopbackProvider(time) { DefaultToolArguments = """{"input":"A-1001"}""" };
        await using (var rig = await context.RigAsync(asking))
        {
            await using var caller = rig.Host<CallerAgent>();
            await caller.RunAsync(ScenarioContext.Prompt);
            Expect(rig.Loopback.Requests == 3, $"a sub-agent run made {rig.Loopback.Requests} model calls");
        }

        await using (var rig = await context.RigAsync())
        {
            await using var triage = rig.Host<TriageAgent>();
            await triage.WithConversationId(Guid.CreateVersion7()).RunAsync(ScenarioContext.Prompt);
            Expect(rig.Loopback.Requests == 2, $"a handoff run made {rig.Loopback.Requests} model calls");
        }
    }

    private async Task Given_A_Provider_Document_The_Live_Connector_Builds_The_Client_Of_The_Target()
    {
        using var factory = new ClientFactory(Target());

        var client = await new LiveConnector(factory)
            .ConnectAsync(new ChatProvider { Kind = "openai", Model = "document-model" }, CancellationToken.None);

        var metadata = client.GetService<ChatClientMetadata>();
        Expect(metadata?.DefaultModelId == "document-model", $"the client's model is {metadata?.DefaultModelId}");
    }

    private async Task Given_Each_Scenario_It_Runs_Three_Times_Without_Error()
    {
        using var spans = new SpanClock();
        var report = new Report("check", Effort.Smoke);
        var context = new ScenarioContext(time, new Sampler(time, spans, Effort.Smoke), report, spans);

        foreach (var (id, run) in ScenarioList.All) await run(context, CancellationToken.None);

        var ids = report.Rows.Select(row => row.Id).ToHashSet();
        string[] expected = ["M0", "M1", "M2", "M3", "M4", "M5", "M6", "M7", "M8", "M10", "M11"];

        Expect(expected.All(ids.Contains), $"the report holds rows {string.Join(", ", ids)} of M0 to M11");
        Expect(report.Concurrency.Count > 0, "no row for the concurrency scenario");
        Expect(report.Concurrency.All(row => row.CpuUtilisation > 0), "a concurrency row without CPU utilisation");
        Expect(report.Rows.All(row => row.Pairs == 3), "a scenario took other than three runs of a variant");
    }

    // The loopback numbers the id of each tool call it makes, which differs between two runs of the same request
    private static string Normalized(byte[] body) =>
        Regex.Replace(Encoding.UTF8.GetString(body), "call-[0-9]+", "call-N");

    private static SpanClock.Span Span(string operation, int startMs, int endMs, ActivitySpanId? parent = null) =>
        new(
            ActivitySpanId.CreateRandom(),
            parent ?? default,
            operation,
            startMs * TimeSpan.TicksPerMillisecond,
            endMs * TimeSpan.TicksPerMillisecond);
}
