namespace Typeshift.Tools.Performance.Live;

// A row of measure live that would pass its planned requests by more than half: the row fails, the next one goes on
internal sealed class RowLimitExceededException(string message) : Exception(message);
