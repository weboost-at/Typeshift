using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Clients;
using Typeshift.Tools.Performance.Live;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;
using Typeshift.Tools.Performance.Plain;
using Typeshift.Tools.Performance.Scenarios;
using Typeshift.Tools.Performance.Smoke;
using Typeshift.Tools.Performance.Toolsets;
using ScenarioRig = Typeshift.Tools.Performance.Scenarios.Rig;

namespace Typeshift.Tools.Performance.Checks;

// The checks of `measure`: its statistics against known vectors, the self time against spans made by hand, what
// Typeshift adds to the plain request, that each scenario makes the model calls it says, and that every scenario runs
internal sealed partial class SelfCheck
{
    // Where the requests of the plain side and of Typeshift may differ, by path with an array's index read as [n], and
    // how, given the role of the message at that index in Typeshift's request: the agent's name as the author of each
    // of its answers that a later request of the run carries; a sub-agent's answer in a tool message, which the plain
    // function returns as a string that Microsoft.Extensions.AI sends as JSON text in quotes while Typeshift sends the
    // text; the `$schema` key that Microsoft.Extensions.AI writes in a response schema and Typeshift leaves out
    private static readonly Dictionary<string, Func<JsonDifference, DifferenceSite, bool>> AllowedDifferences =
        new(StringComparer.Ordinal)
        {
            ["$.messages[n].name"] = (difference, site) =>
                site.Role == "assistant" && difference.A == "absent"
                && difference.B == JsonSerializer.Serialize(site.Agent),
            ["$.messages[n].content"] = (difference, site) =>
                site.Shape.StartsWith("M7,", StringComparison.Ordinal) && site.Role == "tool"
                && QuotedAs(difference.A, difference.B),
            ["$.response_format.json_schema.schema.$schema"] = (difference, _) =>
                difference.A == SchemaDraft && difference.B == "absent"
        };

    // The draft Microsoft.Extensions.AI writes as the `$schema` of a response schema, as raw JSON text
    private const string SchemaDraft = "\"https://json-schema.org/draft/2020-12/schema\"";

    private static bool QuotedAs(string quoted, string text)
    {
        try
        {
            return quoted.StartsWith('"') && text != "absent" && JsonSerializer.Deserialize<string>(quoted) == text;
        }
        catch (JsonException)
        {
            return false;
        }
    }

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
        (nameof(Given_Plain_And_Typeshift_The_Requests_Differ_Only_By_What_Typeshift_Adds),
            Given_Plain_And_Typeshift_The_Requests_Differ_Only_By_What_Typeshift_Adds),
        (nameof(Given_A_Content_Difference_Outside_The_Tool_Messages_Of_M7_Or_Not_Quoted_Text_It_Is_Not_Allowed),
            Given_A_Content_Difference_Outside_The_Tool_Messages_Of_M7_Or_Not_Quoted_Text_It_Is_Not_Allowed),
        (nameof(Given_Each_Scenario_Its_Runs_Make_The_Model_Calls_It_Names),
            Given_Each_Scenario_Its_Runs_Make_The_Model_Calls_It_Names),
        (nameof(Given_A_Provider_Document_The_Live_Connector_Builds_The_Client_Of_The_Target),
            Given_A_Provider_Document_The_Live_Connector_Builds_The_Client_Of_The_Target),
        (nameof(Given_Each_Scenario_It_Runs_Three_Times_Without_Error),
            Given_Each_Scenario_It_Runs_Three_Times_Without_Error),
        (nameof(Given_A_Loopback_For_The_Provider_Measure_Live_Fills_Every_Row),
            Given_A_Loopback_For_The_Provider_Measure_Live_Fills_Every_Row),
        (nameof(Given_A_Provider_That_Cannot_Be_Reached_Each_Live_Row_Fails_And_It_Prints_Its_Spend),
            Given_A_Provider_That_Cannot_Be_Reached_Each_Live_Row_Fails_And_It_Prints_Its_Spend),
        (nameof(Given_The_Stand_In_T1_Makes_The_Requests_Its_Plan_Counts),
            Given_The_Stand_In_T1_Makes_The_Requests_Its_Plan_Counts),
        (nameof(Given_A_Row_That_Passes_Its_Plan_By_Half_It_Fails_And_The_Next_Rows_Go_On),
            Given_A_Row_That_Passes_Its_Plan_By_Half_It_Fails_And_The_Next_Rows_Go_On),
        (nameof(Given_A_Pair_Whose_One_Side_Fails_The_Failed_Line_Names_The_Side),
            Given_A_Pair_Whose_One_Side_Fails_The_Failed_Line_Names_The_Side),
        (nameof(Given_A_Row_Id_Measure_Live_Runs_Its_Rows_Alone_Within_Their_Plan),
            Given_A_Row_Id_Measure_Live_Runs_Its_Rows_Alone_Within_Their_Plan),
        .. PlainChecks()
    ];

    // A connection refused names the address it tried, which each row's failure redacts like the configured host; the
    // loopback's rows, which run first, are filled all the same
    private async Task Given_A_Provider_That_Cannot_Be_Reached_Each_Live_Row_Fails_And_It_Prints_Its_Spend()
    {
        using var output = new StringWriter();

        var exit = await new LiveMeasureCommand(time, Effort.Smoke, output).RunOfflineAsync(unreachable: true);

        var text = output.ToString();
        var failed = text.Split('\n').Where(line => line.StartsWith("Failed:", StringComparison.Ordinal)).ToList();
        var loopback = text.Split('\n').Count(line => line.StartsWith("| M", StringComparison.Ordinal)
            && line.Contains(", loopback ", StringComparison.Ordinal));
        Expect(exit == 1, $"measure live exited {exit}");
        Expect(failed.Count == 11, $"{failed.Count} rows failed, not T1 and the 10 rows of the stand-in");
        Expect(loopback == 10, $"{loopback} lines of the loopback, not 10");
        Expect(text.Contains("Spent:", StringComparison.Ordinal), "it did not print its spend");
        Expect(!text.Contains("127.0.0.1", StringComparison.Ordinal), $"it holds the address: {text}");
        Expect(
            failed.All(line => line.Contains("[endpoint]", StringComparison.Ordinal)),
            $"a failure hid no endpoint: {string.Join(" / ", failed)}");
    }

    // A pair whose Typeshift side throws fails with that side's name, which the row's failure line prints
    private async Task Given_A_Pair_Whose_One_Side_Fails_The_Failed_Line_Names_The_Side()
    {
        using var spans = new SpanClock();
        var sampler = new Sampler(time, spans, Effort.Smoke);
        var plain = Variant.Of("plain", _ => Task.CompletedTask);
        var typeshift = Variant.Of(
            "Typeshift",
            _ => throw new InvalidOperationException("The response did not contain JSON to be deserialized."));

        var failure = await Throws<SideFailedException>(
            () => sampler.PairAsync(plain, typeshift, CancellationToken.None));

        var line = LiveMeasureCommand.Failed("M12 structured output, stand-in", failure, target: null);
        Expect(
            line == "Failed: M12 structured output, stand-in: the Typeshift side: InvalidOperationException: "
                + "The response did not contain JSON to be deserialized.",
            line);
    }

    // With an id, measure live runs that id's rows alone, on the loopback and the stand-in, without T1, and its plan
    // counts those rows' requests only; an id it does not run has no plan
    private async Task Given_A_Row_Id_Measure_Live_Runs_Its_Rows_Alone_Within_Their_Plan()
    {
        using var output = new StringWriter();

        var exit = await new LiveMeasureCommand(time, Effort.Smoke, output).RunOfflineAsync(row: "M12");

        var lines = output.ToString().Split('\n', StringSplitOptions.TrimEntries);
        var rows = lines.Where(line => line.StartsWith("| M", StringComparison.Ordinal)).ToList();
        Expect(exit == 0, $"measure live exited {exit}: {string.Join(" / ", lines.TakeLast(4))}");
        Expect(rows.Count == 2, $"{rows.Count} rows: {string.Join(" / ", rows)}");
        Expect(rows.All(line => line.StartsWith("| M12 ", StringComparison.Ordinal)), string.Join(" / ", rows));
        Expect(!lines.Any(line => line.StartsWith("| T1 ", StringComparison.Ordinal)), "T1 ran");
        Expect(
            Budget.Plan.MeasureLiveRow("M12")?.Requests == LiveSizes.Structured.Requests,
            "the plan of M12 is not its row's requests");
        Expect(Budget.Plan.MeasureLiveRow("M2") is null, "M2, which measure live does not run, has a plan");
    }

    // The first requests of T1 and the calls that follow a tool call, against a stand-in that calls a tool once, are
    // the plan's count without its margin, but for ask_user: the stand-in calls it with the order's arguments, which
    // the run sends back, so the questions agent asks once more
    private async Task Given_The_Stand_In_T1_Makes_The_Requests_Its_Plan_Counts()
    {
        await using var standIn = new LoopbackProvider(time)
        {
            DefaultToolArguments = LiveMeasureCommand.StandInArguments
        };
        await standIn.StartAsync();
        var factory = new ClientFactory();
        var tap = new UsageTap(factory.CreateLoopback(standIn.Endpoint, LoopbackProvider.DefaultModel));
        await using var rig = await ScenarioRig.CreateAsync(new LoopbackProvider(time), (factory, tap));

        await new TokenTable(tap, TextWriter.Null).RunAsync(rig, CancellationToken.None);

        var planned = LiveSizes.ShapeFirstRequests + LiveSizes.ShapeFollowUps + LiveSizes.AskUserRetry;
        Expect(standIn.Requests == planned, $"T1 made {standIn.Requests} requests, its plan counts {planned}");
    }

    // A stand-in that calls tools for four rounds makes the rows with tools pass their plan by more than half: each of
    // them fails, T1 among them, while the rows without tools after them run and fill their lines
    private async Task Given_A_Row_That_Passes_Its_Plan_By_Half_It_Fails_And_The_Next_Rows_Go_On()
    {
        using var output = new StringWriter();

        var exit = await new LiveMeasureCommand(time, Effort.Smoke, output).RunOfflineAsync(toolRounds: 4);

        var lines = output.ToString().Split('\n', StringSplitOptions.TrimEntries);
        var failed = lines.Where(line => line.StartsWith("Failed:", StringComparison.Ordinal)).ToList();
        var history = lines.Count(line => line.StartsWith("| M5 ", StringComparison.Ordinal)
            && line.Contains(", stand-in ", StringComparison.Ordinal));
        string[] rows = ["T1", "M4 1 tool round", "M7 sub-agent"];
        Expect(exit == 1, $"measure live exited {exit}");
        foreach (var row in rows)
        {
            Expect(
                failed.Any(line => line.StartsWith($"Failed: {row}", StringComparison.Ordinal)
                    && line.Contains("past the limit of", StringComparison.Ordinal)),
                $"{row} did not stop at its limit: {string.Join(" / ", failed)}");
        }

        Expect(history == 3, $"{history} lines of M5 for the stand-in, not 3");
    }

    // measure live with a loopback in the provider's place: the command ends without a stop, T1 reads the first request
    // of each shape on both sides, every row of M1, M3, M4 (one and eight rounds), M5 (three lengths), M6, M7 and M12
    // has one line for the stand-in and one for the loopback, the stand-in's lines hold the tokens it reported and the
    // loopback's none, and each tool row counts the runs that called the tool
    private async Task Given_A_Loopback_For_The_Provider_Measure_Live_Fills_Every_Row()
    {
        using var output = new StringWriter();

        var exit = await new LiveMeasureCommand(time, Effort.Smoke, output).RunOfflineAsync();

        var lines = output.ToString().Split('\n', StringSplitOptions.TrimEntries);
        var shapes = lines.Where(line => line.StartsWith("| ", StringComparison.Ordinal)
            && line.EndsWith(" |", StringComparison.Ordinal)
            && line.Split('|').Length == 6
            && !line.StartsWith("| T1 ", StringComparison.Ordinal)
            && !line.StartsWith("|---", StringComparison.Ordinal)).ToList();
        Expect(exit == 0, $"measure live exited {exit}: {string.Join(" / ", lines.TakeLast(4))}");
        Expect(shapes.Count == 5, $"T1 has {shapes.Count} rows");
        Expect(
            shapes.Take(4).All(line => !line.Contains("| - |", StringComparison.Ordinal)),
            "a shape of T1 has no input tokens");

        string[] rows = ["M1", "M3", "M4", "M5", "M6", "M7", "M12"];
        var expected = new Dictionary<string, int> { ["M4"] = 4, ["M5"] = 6 };
        foreach (var id in rows)
        {
            var count = lines.Count(line => line.StartsWith($"| {id} ", StringComparison.Ordinal));
            Expect(count == expected.GetValueOrDefault(id, 2), $"{id} has {count} rows");
        }

        var live = lines.Where(line => line.StartsWith("| M", StringComparison.Ordinal) && line.Contains(", stand-in "))
            .ToList();
        var loopback = lines
            .Where(line => line.StartsWith("| M", StringComparison.Ordinal) && line.Contains(", loopback "))
            .ToList();
        Expect(live.Count == 10, $"{live.Count} lines of the stand-in, not 10");
        Expect(loopback.Count == 10, $"{loopback.Count} lines of the loopback, not 10");
        foreach (var row in live)
            Expect(!row.Contains("| - / - | - / - | - / - |", StringComparison.Ordinal), $"no tokens: {row}");
        foreach (var row in lines.Where(line => line.StartsWith("| M4 ", StringComparison.Ordinal)))
            Expect(
                row.Contains(" runs called the tool", StringComparison.Ordinal)
                && !row.Contains(" 0 of ", StringComparison.Ordinal),
                $"an M4 row has no tool call: {row}");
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
        using var raw = new ActivitySource(SpanClock.PlainSource);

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
        using var raw = new ActivitySource(SpanClock.PlainSource);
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
        string[] variants = ["plain", "Typeshift"];

        var first = ConcurrencyScenario.Interleaved(variants, 0);
        var second = ConcurrencyScenario.Interleaved(variants, 1);
        var third = ConcurrencyScenario.Interleaved(variants, 2);

        Expect(first.SequenceEqual(["plain", "Typeshift"]), $"the first repetition runs {string.Join(", ", first)}");
        Expect(second.SequenceEqual(["Typeshift", "plain"]), $"the second runs {string.Join(", ", second)}");
        Expect(third.SequenceEqual(first), $"the third runs {string.Join(", ", third)}");
        return Task.CompletedTask;
    }

    private static ConcurrencyRow Level(double throughput) =>
        new("plain", 4, 40, throughput, 20, 200, 210, 0.1, 8, 0, 0, 0, 0, 0, 0, null, 4, Unstable: false, Note: null);

    // Every request of A and of B, for each shape a scenario compares with a plain side: a run, a stream, a stored
    // history against the same history the app keeps, tool runs of one, four and eight rounds, a sub-agent and a typed
    // answer. The bodies, read as JSON, hold the same values but at a path of AllowedDifferences, and every difference
    // found is printed
    private async Task Given_Plain_And_Typeshift_The_Requests_Differ_Only_By_What_Typeshift_Adds()
    {
        var none = CancellationToken.None;
        var found = new List<(string Shape, string Agent, string? Role, JsonDifference Difference)>();
        await using var rig = await ScenarioRig.CreateAsync(new LoopbackProvider(time) { CaptureBodies = true });
        await using var host = rig.Host<PlainAgent>();
        var plain = rig.Plain(PlainAgent.Instruction);

        found.AddRange(await DifferencesAsync(
            "M1",
            host.Agent.Name,
            rig.Loopback,
            () => plain.AskAsync(ScenarioContext.Prompt, none),
            () => host.RunAsync(ScenarioContext.Prompt)));
        found.AddRange(await DifferencesAsync(
            "M3",
            host.Agent.Name,
            rig.Loopback,
            async () => await plain.StreamAsync(ScenarioContext.Prompt, none).ToChatResponseAsync(none),
            async () => await host.RunStreamingAsync(ScenarioContext.Prompt, none).ToChatResponseAsync(none)));

        foreach (var entries in new[] { 0, 100 })
        {
            var history = Seeds.Messages(entries);
            var conversation = Guid.CreateVersion7();
            await Seeds.StoreAsync(rig.Store, conversation, entries, time, none);

            found.AddRange(await DifferencesAsync(
                $"M5 at {entries}",
                host.Agent.Name,
                rig.Loopback,
                () => plain.ConverseAsync([.. history], ScenarioContext.Prompt, none),
                () => host.WithConversationId(conversation).RunAsync(ScenarioContext.Prompt)));
        }

        foreach (var rounds in new[] { 1, 4, 8 })
        {
            var loopback = new LoopbackProvider(time)
            {
                ToolRounds = rounds,
                DefaultToolArguments = ScenarioContext.OrderArguments,
                CaptureBodies = true
            };

            await using var tools = await ScenarioRig.CreateAsync(loopback);
            await using var toolHost = tools.Host<ToolAgent>();
            var toolPlain = tools.Plain(PlainAgent.Instruction, PlainTools.Orders);

            found.AddRange(await DifferencesAsync(
                $"M4 of {rounds}",
                toolHost.Agent.Name,
                loopback,
                () => toolPlain.AskAsync(ScenarioContext.Prompt, none),
                () => toolHost.RunAsync(ScenarioContext.Prompt)));
        }

        var chaining = new LoopbackProvider(time)
        {
            ToolRounds = ChainToolset.Rounds,
            DefaultToolArguments = ScenarioContext.OrderArguments,
            CaptureBodies = true
        };

        await using (var chains = await ScenarioRig.CreateAsync(chaining))
        {
            await using var chain = chains.Host<LiveChainAgent>();
            var chainPlain = chains.Plain(SmokeAgent.Instruction, PlainTools.Chain);

            found.AddRange(await DifferencesAsync(
                "M4 chain",
                chain.Agent.Name,
                chaining,
                () => chainPlain.AskAsync(ScenarioContext.Prompt, none),
                () => chain.RunAsync(ScenarioContext.Prompt)));
        }

        var asking = new LoopbackProvider(time)
        {
            DefaultToolArguments = """{"input":"Where is order A-1001?"}""",
            CaptureBodies = true
        };

        await using (var callers = await ScenarioRig.CreateAsync(asking))
        {
            await using var caller = callers.Host<CallerAgent>();
            var callerPlain = callers.Plain(
                CallerAgent.Instruction,
                [PlainSubAgent.Order(callers.Plain(PlainAgent.Instruction))]);

            found.AddRange(await DifferencesAsync(
                "M7",
                caller.Agent.Name,
                asking,
                () => callerPlain.AskAsync(ScenarioContext.Prompt, none),
                () => caller.RunAsync(ScenarioContext.Prompt)));

            await using var live = callers.Host<Agents.Live.CallerAgent>();
            var livePlain = callers.Plain(
                CallerAgent.Instruction,
                [PlainSubAgent.Order(callers.Plain(SmokeAgent.Instruction))]);

            found.AddRange(await DifferencesAsync(
                "M7, live agents",
                live.Agent.Name,
                asking,
                () => livePlain.AskAsync(ScenarioContext.Prompt, none),
                () => live.RunAsync(ScenarioContext.Prompt)));
        }

        var structured = new LoopbackProvider(time) { CaptureBodies = true };
        await using (var typed = await ScenarioRig.CreateAsync(structured))
        {
            await using var typedHost = typed.Host<PlainAgent>();
            var typedPlain = typed.Plain(PlainAgent.Instruction);
            var summary = LoopbackReply.Answer("""{"orderId":"A-1001","status":"shipped"}""");

            found.AddRange(await DifferencesAsync(
                "M12",
                typedHost.Agent.Name,
                structured,
                () =>
                {
                    structured.Enqueue(summary);
                    return typedPlain.AskAsync<OrderSummary>(ScenarioContext.Prompt, none);
                },
                () =>
                {
                    structured.Enqueue(summary);
                    return typedHost.RunAsync<OrderSummary>(ScenarioContext.Prompt);
                }));
        }

        foreach (var (shape, _, _, difference) in found)
            Console.WriteLine($"      {shape}: {difference.Path}: plain {difference.A}, Typeshift {difference.B}");

        var unexplained = found
            .Where(item => !Added(item.Difference, new DifferenceSite(item.Shape, item.Agent, item.Role)))
            .ToList();
        Expect(
            unexplained.Count == 0,
            "the requests differ where Typeshift adds nothing: "
            + string.Join("; ", unexplained.Select(item => $"{item.Shape} {item.Difference.Path}")));
    }

    private static bool Added(JsonDifference difference, DifferenceSite site) =>
        AllowedDifferences.TryGetValue(Regex.Replace(difference.Path, "\\[[0-9]+\\]", "[n]"), out var allowed)
        && allowed(difference, site);

    // The role of the message a path of a request body points into, or null for a path outside the messages
    private static string? Role(JsonElement body, string path) =>
        Regex.Match(path, "^\\$\\.messages\\[([0-9]+)\\]") is { Success: true } match
        && body.TryGetProperty("messages", out var messages)
        && int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) is var index
        && index < messages.GetArrayLength()
        && messages[index].TryGetProperty("role", out var role)
            ? role.GetString()
            : null;

    private async Task<IReadOnlyList<(string Shape, string Agent, string? Role, JsonDifference Difference)>>
        DifferencesAsync(
        string shape,
        string agent,
        LoopbackProvider loopback,
        Func<Task> a,
        Func<Task> b)
    {
        loopback.TakeBodies();
        await a();
        var bodiesA = loopback.TakeBodies();
        await b();
        var bodiesB = loopback.TakeBodies();

        Expect(bodiesA.Count > 0, $"{shape}: plain sent no request");
        Expect(
            bodiesA.Count == bodiesB.Count,
            $"{shape}: plain sent {bodiesA.Count} requests, Typeshift {bodiesB.Count}");

        var found = new List<(string, string, string?, JsonDifference)>();
        for (var index = 0; index < bodiesA.Count; index++)
        {
            using var bodyA = JsonDocument.Parse(Normalized(bodiesA[index]));
            using var bodyB = JsonDocument.Parse(Normalized(bodiesB[index]));
            found.AddRange(JsonDifferences.Of(bodyA.RootElement, bodyB.RootElement)
                .Select(difference => (
                    $"{shape}, request {index + 1}",
                    agent,
                    Role(bodyB.RootElement, difference.Path),
                    difference)));
        }

        return found;
    }

    // C1's content allowance holds for the tool messages of M7 and for text that was quoted; any other content, and
    // content that is not JSON text, is a difference rather than a crash
    private Task Given_A_Content_Difference_Outside_The_Tool_Messages_Of_M7_Or_Not_Quoted_Text_It_Is_Not_Allowed()
    {
        var quoted = new JsonDifference(
            "$.messages[2].content",
            "\"Order A-1 has shipped.\"",
            "Order A-1 has shipped.");
        var unquoted = quoted with { A = "Order A-1 has shipped." };
        var broken = quoted with { A = "\"Order A-1 has shipped." };
        var other = quoted with { B = "Order A-2 has shipped." };

        Expect(Added(quoted, new("M7, request 3", "CallerAgent", "tool")), "quoted text in an M7 tool message");
        Expect(!Added(quoted, new("M4 of 8, request 3", "ToolAgent", "tool")), "a tool message outside M7");
        Expect(!Added(quoted, new("M7, request 3", "CallerAgent", "user")), "a message of the user in M7");
        Expect(!Added(unquoted, new("M7, request 3", "CallerAgent", "tool")), "text that was not quoted");
        Expect(!Added(broken, new("M7, request 3", "CallerAgent", "tool")), "a quote that never closes");
        Expect(!Added(other, new("M7, request 3", "CallerAgent", "tool")), "other text inside the quotes");

        return Task.CompletedTask;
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
            await rig.Plain(PlainAgent.Instruction).AskAsync(ScenarioContext.Prompt, CancellationToken.None);
            Expect(rig.Loopback.Requests == 1, $"a plain run made {rig.Loopback.Requests} model calls");
        }

        var eight = new LoopbackProvider(time)
        {
            ToolRounds = 8,
            DefaultToolArguments = ScenarioContext.OrderArguments
        };
        await using (var rig = await context.RigAsync(eight))
        {
            await rig.Plain(PlainAgent.Instruction, PlainTools.Orders)
                .AskAsync(ScenarioContext.Prompt, CancellationToken.None);
            Expect(rig.Loopback.Requests == 9, $"a plain run of 8 rounds made {rig.Loopback.Requests} model calls");

            await using var host = rig.Host<ToolAgent>();
            await host.RunAsync(ScenarioContext.Prompt);
            Expect(rig.Loopback.Requests == 18, $"a run of 8 tool rounds made {rig.Loopback.Requests - 9} model calls");
        }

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

            var reducing = rig.Plain(PlainAgent.Instruction, reducer: PlainReducer.Summarizing);
            await reducing.ConverseAsync(
                [.. Seeds.Messages(CompactionScenario.SummarizedEntries)],
                ScenarioContext.Prompt,
                CancellationToken.None);
            Expect(rig.Loopback.Requests == 5, $"plain compaction made {rig.Loopback.Requests - 3} model calls");
        }

        var asking = new LoopbackProvider(time) { DefaultToolArguments = """{"input":"A-1001"}""" };
        await using (var rig = await context.RigAsync(asking))
        {
            await using var caller = rig.Host<CallerAgent>();
            await caller.RunAsync(ScenarioContext.Prompt);
            Expect(rig.Loopback.Requests == 3, $"a sub-agent run made {rig.Loopback.Requests} model calls");

            await rig.Plain(CallerAgent.Instruction, [PlainSubAgent.Order(rig.Plain(PlainAgent.Instruction))])
                .AskAsync(ScenarioContext.Prompt, CancellationToken.None);
            Expect(rig.Loopback.Requests == 6, $"a plain sub-agent run made {rig.Loopback.Requests - 3} model calls");
        }

        await using (var rig = await context.RigAsync())
        {
            rig.Loopback.Enqueue(LoopbackReply.Answer("""{"orderId":"A-1001","status":"shipped"}"""));
            await rig.Plain(PlainAgent.Instruction)
                .AskAsync<OrderSummary>(ScenarioContext.Prompt, CancellationToken.None);
            Expect(rig.Loopback.Requests == 1, $"a plain structured run made {rig.Loopback.Requests} model calls");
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
        string[] expected = ["M0", "M1", "M2", "M3", "M4", "M5", "M6", "M7", "M8", "M10", "M11", "M12"];

        Expect(expected.All(ids.Contains), $"the report holds rows {string.Join(", ", ids)} of M0 to M12");
        Expect(report.Concurrency.Count > 0, "no row for the concurrency scenario");
        Expect(report.Concurrency.All(row => row.CpuUtilisation > 0), "a concurrency row without CPU utilisation");
        Expect(
            report.Concurrency.Chunk(2).All(pair => pair[0].Variant == "plain" && pair[1].Variant == "Typeshift"
                && pair[0].Concurrency == pair[1].Concurrency),
            "a level does not hold plain and Typeshift side by side");
        Expect(report.Rows.All(row => row.Pairs == 3), "a scenario took other than three runs of a variant");
        var pairs = report.Rows.Where(row => row.B is not null).ToList();
        Expect(pairs.Count == 14, $"{pairs.Count} rows compare a plain side, not the 14 of M1 to M7, M11 and M12");
        Expect(
            pairs.All(row => Parity.Holding(row.Parity)),
            "a plain pair without parity: "
            + string.Join("; ", pairs.Select(row => $"{row.Id} {row.Name} {row.Note}")));
        var single = report.Rows.Where(row => row.B is null && row.Id != "M0").ToList();
        Expect(
            single.All(row => row.Variants.StartsWith("Typeshift only", StringComparison.Ordinal)),
            "a row without a plain side that does not say so: "
            + string.Join("; ", single.Select(row => $"{row.Id} {row.Variants}")));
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
