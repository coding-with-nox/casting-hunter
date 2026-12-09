using System.Collections.Concurrent;

namespace CastingRadar.Infrastructure.Connectors.Runtime;

/// <summary>
/// Un solo accesso concorrente per host e ritardo minimo tra accessi, condivisi da tutti i run (singleton).
/// L'orologio e' iniettabile per i test.
/// </summary>
public sealed class HostThrottle(TimeProvider clock)
{
    private sealed class Gate
    {
        public readonly SemaphoreSlim Semaphore = new(1, 1);
        public DateTimeOffset NextAllowed = DateTimeOffset.MinValue;
    }

    private readonly ConcurrentDictionary<string, Gate> _gates = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Attende il turno dell'host; il rilascio (Dispose) fissa il prossimo accesso a now + minDelay.</summary>
    public async Task<IDisposable> AcquireAsync(string host, TimeSpan minDelay, CancellationToken ct)
    {
        var gate = _gates.GetOrAdd(host, _ => new Gate());
        await gate.Semaphore.WaitAsync(ct);
        try
        {
            var wait = gate.NextAllowed - clock.GetUtcNow();
            if (wait > TimeSpan.Zero) await Task.Delay(wait, clock, ct);
        }
        catch
        {
            gate.Semaphore.Release();
            throw;
        }
        return new Releaser(gate, clock, minDelay);
    }

    private sealed class Releaser(Gate gate, TimeProvider clock, TimeSpan minDelay) : IDisposable
    {
        private int _disposed;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
            gate.NextAllowed = clock.GetUtcNow() + minDelay;
            gate.Semaphore.Release();
        }
    }
}
