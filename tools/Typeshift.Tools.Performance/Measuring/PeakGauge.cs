namespace Typeshift.Tools.Performance.Measuring;

// The highest value a reading took while it lives, sampled on a timer of the injected clock: a reading taken only
// where a run ends sees the pool after the burst, not during it
internal sealed class PeakGauge : IDisposable
{
    private readonly Func<int> _read;
    private readonly ITimer _timer;
    private int _peak;

    public PeakGauge(TimeProvider time, Func<int> read, TimeSpan period)
    {
        _read = read;
        Sample();
        _timer = time.CreateTimer(_ => Sample(), null, period, period);
    }

    public int Peak => Volatile.Read(ref _peak);

    public void Sample()
    {
        var value = _read();
        var seen = Volatile.Read(ref _peak);
        while (value > seen)
        {
            var previous = Interlocked.CompareExchange(ref _peak, value, seen);
            if (previous == seen) return;
            seen = previous;
        }
    }

    public void Dispose()
    {
        Sample();
        _timer.Dispose();
    }
}
