using Typeshift.Tools.Performance.Budget;

namespace Typeshift.Tools.Performance.Smoke;

// The checks of the smoke in the order they run, and the plan their declarations add up to
internal static class SmokeCatalog
{
    public static IReadOnlyList<SmokeCheck> All { get; } =
    [
        .. RunChecks.All,
        .. ToolChecks.All,
        .. ConversationChecks.All,
        .. AgentChecks.All,
        .. ProviderChecks.All
    ];

    public static Plan Plan { get; } = PlanOf(All, "smoke");

    // The plan with each retrying check run twice, which is what a smoke may spend at worst
    public static Plan WorstCase { get; } = WorstCaseOf(All, "smoke");

    // A check that retries runs again when its first run is inconclusive: the requests that would add
    public static int RetryRequests => All.Where(check => check.Retries).Sum(check => check.Requests);

    // The check of that name alone, or none for a name the smoke does not hold
    public static IReadOnlyList<SmokeCheck>? Only(string name) =>
        All.Where(check => check.Name == name).ToList() is { Count: > 0 } only ? only : null;

    // The checks a smoke command runs, "smoke" or "smoke <name>", or none for another command
    public static IReadOnlyList<SmokeCheck>? Of(string command) =>
        command == "smoke" ? All
        : command.StartsWith("smoke ", StringComparison.Ordinal) ? Only(command["smoke ".Length..])
        : null;

    public static Plan PlanOf(IReadOnlyList<SmokeCheck> checks, string command) =>
        new(
            command,
            checks.Sum(check => check.Requests),
            checks.Sum(check => check.InputTokens),
            checks.Sum(check => check.OutputTokens));

    public static Plan WorstCaseOf(IReadOnlyList<SmokeCheck> checks, string command)
    {
        var plan = PlanOf(checks, command);
        var retrying = checks.Where(check => check.Retries).ToList();

        return plan with
        {
            Requests = plan.Requests + retrying.Sum(check => check.Requests),
            InputTokens = plan.InputTokens + retrying.Sum(check => check.InputTokens),
            OutputTokens = plan.OutputTokens + retrying.Sum(check => check.OutputTokens)
        };
    }
}
