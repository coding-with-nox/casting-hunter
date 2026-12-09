using CastingRadar.Infrastructure.Connectors.Runtime;

namespace CastingRadar.Infrastructure.Tests.Connectors.Runtime;

public class HostThrottleTests
{
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(2);

    [Fact]
    public async Task FirstAccess_IsImmediate()
    {
        var clock = new AutoAdvanceTimeProvider();
        var throttle = new HostThrottle(clock);

        using var lease = await throttle.AcquireAsync("a.example", Delay, CancellationToken.None);

        Assert.Empty(clock.Delays);
    }

    [Fact]
    public async Task SecondAccess_SameHost_WaitsMinDelayFromRelease()
    {
        var clock = new AutoAdvanceTimeProvider();
        var throttle = new HostThrottle(clock);
        var t0 = clock.GetUtcNow();

        (await throttle.AcquireAsync("a.example", Delay, CancellationToken.None)).Dispose();
        using var second = await throttle.AcquireAsync("a.example", Delay, CancellationToken.None);

        Assert.Equal([Delay], clock.Delays);
        Assert.Equal(t0 + Delay, clock.GetUtcNow());
    }

    [Fact]
    public async Task AccessAfterDelayElapsed_DoesNotWait()
    {
        var clock = new AutoAdvanceTimeProvider();
        var throttle = new HostThrottle(clock);

        (await throttle.AcquireAsync("a.example", Delay, CancellationToken.None)).Dispose();
        clock.Advance(TimeSpan.FromSeconds(10));
        using var second = await throttle.AcquireAsync("a.example", Delay, CancellationToken.None);

        Assert.Empty(clock.Delays);
    }

    [Fact]
    public async Task DifferentHosts_AreIndependent()
    {
        var clock = new AutoAdvanceTimeProvider();
        var throttle = new HostThrottle(clock);

        (await throttle.AcquireAsync("a.example", Delay, CancellationToken.None)).Dispose();
        using var other = await throttle.AcquireAsync("b.example", Delay, CancellationToken.None);

        Assert.Empty(clock.Delays);
    }

    [Fact]
    public async Task HostComparison_IsCaseInsensitive()
    {
        var clock = new AutoAdvanceTimeProvider();
        var throttle = new HostThrottle(clock);

        (await throttle.AcquireAsync("Example.ORG", Delay, CancellationToken.None)).Dispose();
        using var second = await throttle.AcquireAsync("example.org", Delay, CancellationToken.None);

        Assert.Single(clock.Delays);
    }

    [Fact]
    public async Task OnlyOneConcurrentAccess_PerHost()
    {
        var throttle = new HostThrottle(new AutoAdvanceTimeProvider());
        var first = await throttle.AcquireAsync("a.example", TimeSpan.Zero, CancellationToken.None);

        var pending = throttle.AcquireAsync("a.example", TimeSpan.Zero, CancellationToken.None);
        await Task.Delay(100);
        Assert.False(pending.IsCompleted);

        first.Dispose();
        using var second = await pending.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task DisposeTwice_ReleasesOnlyOnce()
    {
        var throttle = new HostThrottle(new AutoAdvanceTimeProvider());
        var first = await throttle.AcquireAsync("a.example", TimeSpan.Zero, CancellationToken.None);
        first.Dispose();
        var second = await throttle.AcquireAsync("a.example", TimeSpan.Zero, CancellationToken.None);

        first.Dispose(); // no-op: non deve liberare il turno di "second"

        var third = throttle.AcquireAsync("a.example", TimeSpan.Zero, CancellationToken.None);
        await Task.Delay(100);
        Assert.False(third.IsCompleted);
        second.Dispose();
        (await third.WaitAsync(TimeSpan.FromSeconds(5))).Dispose();
    }

    [Fact]
    public async Task CancelledWhileQueued_ThrowsAndLeavesHostUsable()
    {
        var throttle = new HostThrottle(new AutoAdvanceTimeProvider());
        var first = await throttle.AcquireAsync("a.example", TimeSpan.Zero, CancellationToken.None);
        using var cts = new CancellationTokenSource();

        var queued = throttle.AcquireAsync("a.example", TimeSpan.Zero, cts.Token);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued);

        first.Dispose();
        (await throttle.AcquireAsync("a.example", TimeSpan.Zero, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5))).Dispose();
    }
}
