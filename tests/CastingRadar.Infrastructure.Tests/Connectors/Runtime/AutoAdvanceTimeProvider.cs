namespace CastingRadar.Infrastructure.Tests.Connectors.Runtime;

/// <summary>
/// Orologio fittizio con timer "istantanei": ogni <c>Task.Delay(d, clock)</c> avanza l'ora di d, registra d in
/// <see cref="Delays"/> e completa subito. Nessuna attesa reale; i ritardi richiesti diventano asserzioni.
/// </summary>
public sealed class AutoAdvanceTimeProvider(DateTimeOffset? start = null) : TimeProvider
{
    private readonly object _gate = new();
    private DateTimeOffset _now = start ?? new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private readonly List<TimeSpan> _delays = [];

    public IReadOnlyList<TimeSpan> Delays { get { lock (_gate) return _delays.ToArray(); } }

    public override DateTimeOffset GetUtcNow() { lock (_gate) return _now; }

    public void Advance(TimeSpan by) { lock (_gate) _now += by; }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new InstantTimer();
        if (dueTime != Timeout.InfiniteTimeSpan)
        {
            lock (_gate)
            {
                _delays.Add(dueTime);
                if (dueTime > TimeSpan.Zero) _now += dueTime;
            }
            ThreadPool.QueueUserWorkItem(_ => { if (!timer.Disposed) callback(state); });
        }
        return timer;
    }

    private sealed class InstantTimer : ITimer
    {
        public volatile bool Disposed;
        public bool Change(TimeSpan dueTime, TimeSpan period) => !Disposed;
        public void Dispose() => Disposed = true;
        public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
    }
}
