namespace Typeshift.Tools.Performance.Scenarios;

// The scenarios of `measure` in the order they run, each by its id
internal static class ScenarioList
{
    public static IReadOnlyList<(string Id, Func<ScenarioContext, CancellationToken, Task> Run)> All { get; } =
    [
        ("M0", HttpFloor.RunAsync),
        ("M1", RunScenarios.RunAsync),
        ("M3", StreamingScenario.RunAsync),
        ("M4", ToolScenario.RunAsync),
        ("M5", HistoryScenario.RunAsync),
        ("M6", CompactionScenario.RunAsync),
        ("M7", AgentScenarios.SubAgentAsync),
        ("M8", AgentScenarios.HandoffAsync),
        ("M9", ConcurrencyScenario.RunAsync),
        ("M10", PolicyScenarios.PoliciesAsync),
        ("M11", PolicyScenarios.CancellationAsync),
        ("M12", StructuredScenario.RunAsync)
    ];

    // The scenarios an id asks for, in order: none for an id that is no scenario, and M2, which M1 measures, as M1
    public static IReadOnlyList<(string Id, Func<ScenarioContext, CancellationToken, Task> Run)> Select(string id) =>
        [.. All.Where(scenario => scenario.Id == (id == "M2" ? "M1" : id))];
}
