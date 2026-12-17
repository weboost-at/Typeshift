namespace Typeshift.Tools.Performance.Measuring;

// A run of one side of a pair failed: the side's name, plain or Typeshift for a live row, and what it threw
internal sealed class SideFailedException(string side, Exception inner) : Exception($"the {side} side failed", inner)
{
    public string Side { get; } = side;
}
