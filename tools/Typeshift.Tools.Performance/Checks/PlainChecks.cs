using System.Reflection;
using System.Text.RegularExpressions;
using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Measuring;
using Typeshift.Tools.Performance.Plain;
using Typeshift.Tools.Performance.Scenarios;
using Typeshift.Tools.Performance.Toolsets;
using ScenarioRig = Typeshift.Tools.Performance.Scenarios.Rig;

namespace Typeshift.Tools.Performance.Checks;

// The checks of the plain side: that it is plain, and that a pair whose sides did different things is caught
internal sealed partial class SelfCheck
{
    private const string PlainNamespace = "Typeshift.Tools.Performance.Plain";

    // What Plain/ may name of the tool's own code: the toolsets, for their static methods, and their namespace
    private static readonly string[] PlainMayName = [nameof(OrderToolset), nameof(ChainToolset)];

    private static readonly string[] PlainMayDeclare =
    [
        $"namespace {PlainNamespace};",
        "using Typeshift.Tools.Performance.Toolsets;"
    ];

    private (string Name, Func<Task> Check)[] PlainChecks() =>
    [
        (nameof(Given_A_Pair_That_Differs_In_Tool_Calls_The_Offline_Row_Fails),
            Given_A_Pair_That_Differs_In_Tool_Calls_The_Offline_Row_Fails),
        (nameof(Given_A_Pair_That_Differs_In_Tool_Calls_The_Live_Row_Counts_It),
            Given_A_Pair_That_Differs_In_Tool_Calls_The_Live_Row_Counts_It),
        (nameof(Given_Sides_Of_Unequal_Runs_The_Pair_Diverges), Given_Sides_Of_Unequal_Runs_The_Pair_Diverges),
        (nameof(Given_Sides_Whose_Outcomes_Were_Not_Read_The_Pair_Has_No_Parity),
            Given_Sides_Whose_Outcomes_Were_Not_Read_The_Pair_Has_No_Parity),
        (nameof(Given_The_Plain_Folder_It_Names_No_Typeshift_Type), Given_The_Plain_Folder_It_Names_No_Typeshift_Type),
        (nameof(Given_A_Forbidden_Name_In_Any_Shape_Of_Code_The_Plain_Check_Finds_It),
            Given_A_Forbidden_Name_In_Any_Shape_Of_Code_The_Plain_Check_Finds_It)
    ];

    // Three runs against two, alike as far as they go: the run the shorter side lacks is a pair that diverged
    private static Task Given_Sides_Of_Unequal_Runs_The_Pair_Diverges()
    {
        var outcome = new RunOutcome(Answer: "shipped", Tools: "", ModelCalls: 1);

        var parity = Parity.Of([outcome, outcome, outcome], [outcome, outcome]);

        Expect(parity is { Agreeing: 2, Pairs: 3, Holds: false }, $"the parity is {parity}");
        Expect(parity?.FirstDifference == "3 runs against 2", $"the difference reads {parity?.FirstDifference}");
        return Task.CompletedTask;
    }

    // No parity is no pass: the check of the scenarios wants every row with a plain side to hold one
    private static Task Given_Sides_Whose_Outcomes_Were_Not_Read_The_Pair_Has_No_Parity()
    {
        var parity = Parity.Of([RunOutcome.Unread], [RunOutcome.Unread]);

        Expect(parity is null, $"the parity is {parity}");
        Expect(!Parity.Holding(parity), "a pair without parity holds");
        return Task.CompletedTask;
    }

    // Both sides make two model calls and answer alike, but the plain one is scripted to call another tool first
    private async Task Given_A_Pair_That_Differs_In_Tool_Calls_The_Offline_Row_Fails()
    {
        var report = new Report("check", Effort.Smoke);
        using var error = new StringWriter();

        await OtherToolAsync(report, offline: true, differing: 3);
        var exit = MeasureCommand.Verdict(report, Effort.Smoke, error);

        var row = report.Rows.Single();
        Expect(exit == 1, $"measure exited {exit} on a row whose sides called other tools");
        Expect(row.Parity is { Agreeing: 0, Pairs: 3 }, $"the parity of the row is {row.Parity}");
        Expect(row.Note?.Contains("tool calls [get_order_total]", StringComparison.Ordinal) == true, $"{row.Note}");
        Expect(error.ToString().Contains("M4", StringComparison.Ordinal), $"the error names no row: {error}");
    }

    // Live, no loopback counts the calls and a model may answer otherwise: the row counts the pairs that agree
    private async Task Given_A_Pair_That_Differs_In_Tool_Calls_The_Live_Row_Counts_It()
    {
        var report = new Report("check", Effort.Smoke);

        await OtherToolAsync(report, offline: false, differing: 1);

        var row = report.Rows.Single();
        var table = report.Markdown("check");
        Expect(row.Parity is { Agreeing: 2, Pairs: 3 }, $"the parity of the row is {row.Parity}");
        Expect(table.Contains("| 2 of 3 diverged |", StringComparison.Ordinal), $"the row reads {table}");
    }

    // Every identifier of Plain/ and its subfolders, outside comments and strings, against the names of Typeshift's
    // types and of the tool's own outside Plain/, so that neither a using, an alias nor a global using brings one in
    // unnoticed
    private Task Given_The_Plain_Folder_It_Names_No_Typeshift_Type()
    {
        var folder = Path.Combine(
            MeasureCommand.RepositoryRoot(),
            "tools",
            "Typeshift.Tools.Performance",
            "Plain");

        var (files, named) = Named(folder);

        Expect(files >= 2, $"Plain/ holds {files} files");
        Expect(named.Count == 0, $"Plain/ names {string.Join(", ", named)}");
        return Task.CompletedTask;
    }

    // Each shape of literal whose text hides code, and the code after one, in a subfolder: each name is found
    private static Task Given_A_Forbidden_Name_In_Any_Shape_Of_Code_The_Plain_Check_Finds_It()
    {
        string[] shapes =
        [
            """var a = $"total {Agent.Name}";""",
            """var a = $@"total {Rig.Name}";""",
            """"var a = @$"total ""{Variant.Name}""";"""",
            "var a = $$\"\"\"\n  total {{Sampler.Name}} {not}\n  \"\"\";",
            "var a = \"\"\" \" \"\"\"; Report.Write();",
            """var a = @"C:\"; Parity.Of();""",
            """var a = '"'; Effort.Of();""",
            "var a = @\"\"\"\"; Statistics.Of();"
        ];
        var folder = Directory.CreateTempSubdirectory("plain-check-").FullName;
        try
        {
            var nested = Directory.CreateDirectory(Path.Combine(folder, "Nested")).FullName;
            File.WriteAllLines(Path.Combine(nested, "Shapes.cs"), shapes);

            var (_, named) = Named(folder);

            string[] expected = ["Agent", "Rig", "Variant", "Sampler", "Report", "Parity", "Effort", "Statistics"];
            var missed = expected.Where(name => !named.Contains($"Nested/Shapes.cs: {name}")).ToList();
            Expect(
                missed.Count == 0,
                $"the check misses {string.Join(", ", missed)} and finds {string.Join(", ", named)}");
            Expect(named.Count == expected.Length, $"the check finds {string.Join(", ", named)}");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        return Task.CompletedTask;
    }

    private static (int Files, List<string> Named) Named(string folder)
    {
        var forbidden = typeof(Agent).Assembly.GetTypes()
            .Concat(Assembly.GetExecutingAssembly().GetTypes().Where(type => type.Namespace != PlainNamespace))
            .Select(type => type.Name.Split('`')[0])
            .Where(name => !name.Contains('<', StringComparison.Ordinal) && !PlainMayName.Contains(name))
            .Append("Typeshift")
            .ToHashSet(StringComparer.Ordinal);

        var files = Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories);
        var named = files
            .SelectMany(file => Identifiers(File.ReadAllLines(file))
                .Select(name => (File: Path.GetRelativePath(folder, file).Replace('\\', '/'), name)))
            .Where(item => forbidden.Contains(item.name))
            .Select(item => $"{item.File}: {item.name}")
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return (files.Length, named);
    }

    private async Task OtherToolAsync(Report report, bool offline, int differing)
    {
        var loopback = new LoopbackProvider(time) { DefaultToolArguments = ScenarioContext.OrderArguments };
        await using var rig = await ScenarioRig.CreateAsync(loopback);
        await using var host = rig.Host<ToolAgent>();
        var plain = rig.Plain(PlainAgent.Instruction, PlainTools.Orders);
        var traffic = offline ? rig.Traffic : null;
        var prepared = 0;

        var a = Variant.Answering(
            "plain",
            token => plain.AskAsync(ScenarioContext.Prompt, token),
            traffic,
            () =>
            {
                if (prepared++ < differing)
                    loopback.Enqueue(LoopbackReply.ToolCall("get_order_total", ScenarioContext.OrderArguments));
                return Task.CompletedTask;
            });
        var b = Variant.Answering(
            "Typeshift",
            token => host.RunAsync(ScenarioContext.Prompt, cancellationToken: token),
            traffic);

        using var spans = new SpanClock();
        var result = await new Sampler(time, spans, Effort.Smoke).PairAsync(a, b, CancellationToken.None);
        report.Pair("M4", "Tool round trip", "FICC / toolset", result);
    }

    // The identifiers of C# source, without its comments, strings and characters and the lines Plain/ may declare
    private static IEnumerable<string> Identifiers(string[] lines)
    {
        var code = CodeText.Of(string.Join('\n', lines.Where(line => !PlainMayDeclare.Contains(line.Trim()))));

        return Regex.Matches(code, "@?[A-Za-z_][A-Za-z0-9_]*").Select(match => match.Value.TrimStart('@'));
    }
}
