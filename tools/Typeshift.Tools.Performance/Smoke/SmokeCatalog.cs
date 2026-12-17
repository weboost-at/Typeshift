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

    public static Plan Plan { get; } = new(
        "smoke",
        All.Sum(check => check.Requests),
        All.Sum(check => check.InputTokens),
        All.Sum(check => check.OutputTokens));

    // The plan with each retrying check run twice, which is what a smoke may spend at worst
    public static Plan WorstCase { get; } = new(
        "smoke",
        Plan.Requests + RetryRequests,
        Plan.InputTokens + All.Where(check => check.Retries).Sum(check => check.InputTokens),
        Plan.OutputTokens + All.Where(check => check.Retries).Sum(check => check.OutputTokens));

    // A check that retries runs again when its first run is inconclusive: the requests that would add
    public static int RetryRequests => All.Where(check => check.Retries).Sum(check => check.Requests);
}
