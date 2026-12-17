namespace Typeshift.Tools.Performance.Checks;

// A clock whose timers fire only when a check says so, so a check proves what a timer adds without waiting for one
internal sealed class ManualTimers : TimeProvider
{
    private readonly List<ManualTimer> _timers = [];

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(() => callback(state));
        _timers.Add(timer);

        return timer;
    }

    public void Fire()
    {
        foreach (var timer in _timers.Where(timer => !timer.Disposed))
            timer.Tick();
    }

    private sealed class ManualTimer(Action tick) : ITimer
    {
        public bool Disposed { get; private set; }

        public void Tick() => tick();

        public bool Change(TimeSpan dueTime, TimeSpan period) => !Disposed;

        public void Dispose() => Disposed = true;

        public ValueTask DisposeAsync()
        {
            Dispose();

            return ValueTask.CompletedTask;
        }
    }
}
