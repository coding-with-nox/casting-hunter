namespace CastingRadar.Infrastructure.Tests.Connectors.TestKit;

/// <summary>Orologio fisso e avanzabile a mano (design §9.3). Nessun timer reale.</summary>
public sealed class FixedTimeProvider(DateTimeOffset? start = null) : TimeProvider
{
    public static readonly DateTimeOffset DefaultNow = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    private DateTimeOffset _now = start ?? DefaultNow;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;

    public void Set(DateTimeOffset now) => _now = now;
}
