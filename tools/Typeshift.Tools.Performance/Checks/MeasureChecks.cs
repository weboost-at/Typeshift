using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Clients;
using Typeshift.Tools.Performance.Live;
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
        (nameof(Given_A_Server_That_Saw_One_Request_At_A_Time_The_Level_Of_16_Says_So),
            Given_A_Server_That_Saw_One_Request_At_A_Time_The_Level_Of_16_Says_So),
        (nameof(Given_Levels_One_After_The_Other_Each_Reads_Its_Own_Peak_Of_Requests_In_Flight),
            Given_Levels_One_After_The_Other_Each_Reads_Its_Own_Peak_Of_Requests_In_Flight),
        (nameof(Given_A_Burst_Of_Threads_The_Peak_Is_Sampled_During_It),
            Given_A_Burst_Of_Threads_The_Peak_Is_Sampled_During_It),
        (nameof(Given_Repetitions_The_Level_Is_The_Median_And_A_Spread_Over_10_Percent_Is_Unstable),
            Given_Repetitions_The_Level_Is_The_Median_And_A_Spread_Over_10_Percent_Is_Unstable),
        (nameof(Given_Repetitions_Of_A_Level_Each_Variant_Goes_First_In_Turn),
            Given_Repetitions_Of_A_Level_Each_Variant_Goes_First_In_Turn),
        (nameof(Given_A_And_B_The_Request_Bodies_Are_The_Same), Given_A_And_B_The_Request_Bodies_Are_The_Same),
        (nameof(Given_Each_Scenario_Its_Runs_Make_The_Model_Calls_It_Names),
            Given_Each_Scenario_Its_Runs_Make_The_Model_Calls_It_Names),
        (nameof(Given_A_Provider_Document_The_Live_Connector_Builds_The_Client_Of_The_Target),
            Given_A_Provider_Document_The_Live_Connector_Builds_The_Client_Of_The_Target),
        (nameof(Given_Each_Scenario_It_Runs_Three_Times_Without_Error),
            Given_Each_Scenario_It_Runs_Three_Times_Without_Error),
        (nameof(Given_A_Loopback_For_The_Provider_Measure_Live_Fills_Every_Row),
            Given_A_Loopback_For_The_Provider_Measure_Live_Fills_Every_Row),
        (nameof(Given_A_Provider_That_Cannot_Be_Reached_Measure_Live_Stops_And_Prints_Its_Spend),
            Given_A_Provider_That_Cannot_Be_Reached_Measure_Live_Stops_And_Prints_Its_Spend)
    ];

    // A connection refused names the address it tried, which the stop redacts like the configured host
    private async Task Given_A_Provider_That_Cannot_Be_Reached_Measure_Live_Stops_And_Prints_Its_Spend()
    {
        using var output = new StringWriter();

        var exit = await new LiveMeasureCommand(time, Effort.Smoke, output).RunOfflineAsync(unreachable: true);

        var text = output.ToString();
        var stopped = text.Split('\n').FirstOrDefault(line => line.StartsWith("Stopped:", StringComparison.Ordinal));
        Expect(exit == 1, $"measure live exited {exit}");
        Expect(stopped is not null, "it did not stop");
        Expect(text.Contains("Spent:", StringComparison.Ordinal), "it did not print its spend");
        Expect(!text.Contains("127.0.0.1", StringComparison.Ordinal), $"it holds the address: {stopped}");
        Expect(stopped!.Contains("[endpoint]", StringComparison.Ordinal), $"it hid no endpoint: {stopped}");
    }

    // measure live with a loopback in the provider's place: the command ends without a stop, every first request of
    // L1 and every call of L5 reports its input tokens, L2 to L4 each have a row for the stand-in and the loopback, and
    // at least one run of L4 called the tool, which its row counts
    private async Task Given_A_Loopback_For_The_Provider_Measure_Live_Fills_Every_Row()
    {
        using var output = new StringWriter();

        var exit = await new LiveMeasureCommand(time, Effort.Smoke, output).RunOfflineAsync();

        var lines = output.ToString().Split('\n', StringSplitOptions.TrimEntries);
        var first = lines.Where(line => line.StartsWith("| ", StringComparison.Ordinal)
            && line.EndsWith(" |", StringComparison.Ordinal)
            && line.Split('|').Length == 5
            && !line.StartsWith("| L1 ", StringComparison.Ordinal)).ToList();
        var seeded = lines.Where(line => line.StartsWith("| With", StringComparison.Ordinal)).ToList();
        Expect(exit == 0, $"measure live exited {exit}: {string.Join(" / ", lines.TakeLast(4))}");
        Expect(first.Count == 6, $"L1 has {first.Count} rows");
        Expect(first.All(line => !line.Contains("| - |", StringComparison.Ordinal)), "an L1 row has no input tokens");
        Expect(seeded.Count == 2, $"L5 has {seeded.Count} rows");
        Expect(seeded.All(line => !line.Contains(" - ", StringComparison.Ordinal)), "an L5 call has no usage");
        foreach (var id in new[] { "L2", "L3", "L4" })
            Expect(
                lines.Count(line => line.StartsWith($"| {id} ", StringComparison.Ordinal)) == 2,
                $"{id} does not have two rows");
        foreach (var row in lines.Where(line => line.StartsWith("| L4 ", StringComparison.Ordinal)))
            Expect(
                row.Contains(" runs called the tool", StringComparison.Ordinal)
                && !row.Contains(" 0 of ", StringComparison.Ordinal),
                $"an L4 row has no tool call: {row}");
    }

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

    private Task Given_A_Server_That_Saw_One_Request_At_A_Time_The_Level_Of_16_Says_So()
    {
        var verdict = ConcurrencyScenario.Verdict(utilisation: 0.1, throughput: 5, ideal: 80, level: 16, inFlight: 1);

        Expect(verdict == "the server saw 1 in flight", $"the verdict reads '{verdict}'");
        return Task.CompletedTask;
    }

    private async Task Given_Levels_One_After_The_Other_Each_Reads_Its_Own_Peak_Of_Requests_In_Flight()
    {
        using var spans = new SpanClock();
        var context = new ScenarioContext(
            time,
            new Sampler(time, spans, Effort.Smoke),
            new Report("", Effort.Smoke),
            spans);
        var loopback = new LoopbackProvider(time) { Delay = TimeSpan.FromMilliseconds(100) };
        await using var rig = await context.RigAsync(loopback);
        await using var host = rig.Host<PlainAgent>();
        Task Run(CancellationToken token) => host.RunAsync(ScenarioContext.Prompt, cancellationToken: token);

        var none = CancellationToken.None;
        var wide = await ConcurrencyScenario.LevelAsync(context, loopback, "Typeshift", Run, 4, 1, none);
        var single = await ConcurrencyScenario.LevelAsync(context, loopback, "Typeshift", Run, 1, 1, none);

        Expect(wide.ServerMostInFlight > 1, $"four workers made the server see {wide.ServerMostInFlight} at once");
        Expect(single.ServerMostInFlight == 1, $"one worker after them: the server saw {single.ServerMostInFlight}");
    }

    // The timer fires by hand: without it, the reading at the start and at the end would both be 3
    private Task Given_A_Burst_Of_Threads_The_Peak_Is_Sampled_During_It()
    {
        var reading = 3;
        var timers = new ManualTimers();
        using var gauge = new PeakGauge(timers, () => reading, TimeSpan.FromMilliseconds(5));

        reading = 7;
        timers.Fire();
        reading = 3;
        var peak = gauge.Peak;

        Expect(peak == 7, $"the peak of a burst that ended before the run did reads {peak}");

        return Task.CompletedTask;
    }

    private Task Given_Repetitions_The_Level_Is_The_Median_And_A_Spread_Over_10_Percent_Is_Unstable()
    {
        var steady = ConcurrencyScenario.Median([Level(100), Level(104), Level(97)]);
        var spread = ConcurrencyScenario.Median([Level(100), Level(150), Level(104)]);
        var report = new Report("", Effort.Smoke);
        report.Add(spread);

        Expect(steady.ThroughputPerSecond == 100, $"the median of 100, 104 and 97 is {steady.ThroughputPerSecond}");
        Expect(!steady.Unstable, "repetitions within 10% are unstable");
        Expect(spread.ThroughputPerSecond == 104, $"the median of 100, 150 and 104 is {spread.ThroughputPerSecond}");
        Expect(spread.Unstable, "a repetition 44% from the median is stable");
        Expect(report.AnyUnstable, "an unstable level does not count in the report");
        return Task.CompletedTask;
    }

    private Task Given_Repetitions_Of_A_Level_Each_Variant_Goes_First_In_Turn()
    {
        string[] variants = ["raw", "Typeshift"];

        var first = ConcurrencyScenario.Interleaved(variants, 0);
        var second = ConcurrencyScenario.Interleaved(variants, 1);
        var third = ConcurrencyScenario.Interleaved(variants, 2);

        Expect(first.SequenceEqual(["raw", "Typeshift"]), $"the first repetition runs {string.Join(", ", first)}");
        Expect(second.SequenceEqual(["Typeshift", "raw"]), $"the second runs {string.Join(", ", second)}");
        Expect(third.SequenceEqual(first), $"the third runs {string.Join(", ", third)}");
        return Task.CompletedTask;
    }

    private static ConcurrencyRow Level(double throughput) =>
        new("raw", 4, 40, throughput, 20, 200, 210, 0.1, 8, 0, 0, 0, 0, 0, 0, null, 4, Unstable: false, Note: null);

    // Every request of A and of B, for each shape a scenario compares: a plain run, a run on a stored conversation, a
    // stream, tool runs of one and four rounds, and a stored history against the same history sent by hand
    private async Task Given_A_And_B_The_Request_Bodies_Are_The_Same()
    {
        var none = CancellationToken.None;
        await using var plain = await ScenarioRig.CreateAsync(new LoopbackProvider(time) { CaptureBodies = true });
        await using var plainHost = plain.Host<PlainAgent>();
        var plainRaw = await plain.RawAsync(plainHost);

        await SameBodiesAsync(
            "a run (M1)",
            plain.Loopback,
            () => plainRaw.AskAsync(ScenarioContext.Prompt, CancellationToken.None),
            () => plainHost.RunAsync(ScenarioContext.Prompt));
        await SameBodiesAsync(
            "a run with a conversation (M2)",
            plain.Loopback,
            () => plainHost.RunAsync(ScenarioContext.Prompt),
            () => plainHost.WithConversationId(Guid.CreateVersion7()).RunAsync(ScenarioContext.Prompt));
        await SameBodiesAsync(
            "a stream (M3)",
            plain.Loopback,
            async () => await plainRaw.StreamAsync(ScenarioContext.Prompt, none).ToChatResponseAsync(none),
            async () => await plainHost.RunStreamingAsync(ScenarioContext.Prompt, none).ToChatResponseAsync(none));

        foreach (var entries in new[] { 0, 3, 100 })
        {
            var history = Seeds.Messages(entries);
            var conversation = Guid.Empty;
            await SameBodiesAsync(
                $"a history of {entries} entries (M5)",
                plain.Loopback,
                () => plainRaw.Client.GetResponseAsync(
                    [.. history, new(ChatRole.User, ScenarioContext.Prompt)],
                    plainRaw.Options,
                    CancellationToken.None),
                () => plainHost.WithConversationId(conversation).RunAsync(ScenarioContext.Prompt),
                prepare: async () =>
                {
                    conversation = Guid.CreateVersion7();
                    await Seeds.StoreAsync(plain.Store, conversation, entries, time, CancellationToken.None);
                });
        }

        foreach (var rounds in new[] { 0, 1, 4 })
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

            await SameBodiesAsync(
                $"a run of {rounds} tool rounds (M4)",
                loopback,
                () => raw.AskAsync(ScenarioContext.Prompt, CancellationToken.None),
                () => host.RunAsync(ScenarioContext.Prompt));
        }
    }

    private async Task SameBodiesAsync(
        string shape,
        LoopbackProvider loopback,
        Func<Task> a,
        Func<Task> b,
        Func<Task>? prepare = null)
    {
        if (prepare is not null) await prepare();
        loopback.TakeBodies();
        await a();
        var bodiesA = loopback.TakeBodies();

        if (prepare is not null) await prepare();
        loopback.TakeBodies();
        await b();
        var bodiesB = loopback.TakeBodies();

        Expect(bodiesA.Count > 0, $"{shape}: A sent no request");
        Expect(bodiesA.Count == bodiesB.Count, $"{shape}: A sent {bodiesA.Count} requests and B {bodiesB.Count}");

        for (var index = 0; index < bodiesA.Count; index++)
        {
            var (textA, textB) = (Normalized(bodiesA[index]), Normalized(bodiesB[index]));
            var at = textA.Zip(textB, (x, y) => x == y).TakeWhile(same => same).Count();

            Expect(textA == textB, $"{shape}: request {index + 1} differs at {at}: A "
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

        var client = await new LiveConnector(factory.CreateLive)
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
        Expect(
            report.Concurrency.Chunk(2).All(pair => pair[0].Variant == "raw" && pair[1].Variant == "Typeshift"
                && pair[0].Concurrency == pair[1].Concurrency),
            "a level does not hold raw and Typeshift side by side");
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
