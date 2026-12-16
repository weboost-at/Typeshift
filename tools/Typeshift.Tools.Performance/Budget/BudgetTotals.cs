namespace Typeshift.Tools.Performance.Budget;

// What an invocation has spent: the requests settled, their tokens, how many were charged at their reservation for
// want of a usage report, and their EUR when prices are known
internal sealed record BudgetTotals(
    int Requests,
    long InputTokens,
    long CachedInputTokens,
    long OutputTokens,
    int ChargedAtWorstCase,
    decimal? Eur);
