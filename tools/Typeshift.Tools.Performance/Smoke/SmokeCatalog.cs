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
        All.Sum(check => check.OutputTokens),
        Estimated: false);

    // A check that retries runs again when its first run is inconclusive: the requests that would add
    public static int RetryRequests => All.Where(check => check.Retries).Sum(check => check.Requests);
}
