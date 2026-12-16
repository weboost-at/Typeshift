namespace Typeshift.Tools.Performance.Budget;

// A request the budget did not send, since its worst case would pass a cap; the command exits 3
internal sealed class BudgetExhaustedException(string message) : Exception(message);
