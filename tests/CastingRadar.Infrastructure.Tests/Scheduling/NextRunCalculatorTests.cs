using CastingRadar.Application.Scheduling;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Infrastructure.Tests.Scheduling;

internal static class SourceBuilder
{
    public static readonly DateTime Now = new(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);

    public static DataSource Interval(int minutes, bool enabled = true) =>
        DataSource.Create("S", DataSourceKind.Bando, "t", "https://example.org", isEnabled: enabled,
            scheduleMode: ScheduleMode.Interval, intervalMinutes: minutes, now: Now);

    public static DataSource Cron(string expr)
    {
        var s = DataSource.Create("S", DataSourceKind.Bando, "t", "https://example.org", now: Now);
        s.SetSchedule(ScheduleMode.Cron, null, expr);
        return s;
    }

    public static DataSource Manual(bool enabled = true) =>
        DataSource.Create("S", DataSourceKind.Bando, "t", "https://example.org", isEnabled: enabled, now: Now);
}

public class NextRunCalculatorTests
{
    private static readonly DateTime Now = SourceBuilder.Now;

    private sealed class FixedRandom(int value) : Random
    {
        public override int Next(int minValue, int maxValue) => Math.Clamp(value, minValue, maxValue - 1);
    }

    // ---- cron ----

    [Theory]
    [InlineData("0 3 * * *", true)]
    [InlineData("*/15 * * * *", true)]
    [InlineData("  0 3 * * 1  ", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("   ", false)]
    [InlineData("non-un-cron", false)]
    [InlineData("0 3 * *", false)]
    [InlineData("61 * * * *", false)]
    [InlineData("0 0 3 * * *", false)]   // 6 campi: solo il formato standard a 5 e' accettato
    public void IsValidCron(string? expr, bool expected) =>
        Assert.Equal(expected, NextRunCalculator.IsValidCron(expr));

    // ---- Initial ----

    [Fact]
    public void Initial_Interval_AddsJitterCappedByInterval()
    {
        var s = SourceBuilder.Interval(60);
        Assert.Equal(Now.AddMinutes(60), NextRunCalculator.Initial(s, Now, 600, new FixedRandom(int.MaxValue))); // cap = min(60, 600)
        Assert.Equal(Now.AddMinutes(10), NextRunCalculator.Initial(s, Now, 600, new FixedRandom(10)));
    }

    [Fact]
    public void Initial_Interval_JitterCappedByMaxJitter()
    {
        var s = SourceBuilder.Interval(1440);
        Assert.Equal(Now.AddMinutes(60), NextRunCalculator.Initial(s, Now, 60, new FixedRandom(int.MaxValue)));
    }

    [Fact]
    public void Initial_Interval_ZeroJitter_IsNow()
    {
        var s = SourceBuilder.Interval(60);
        Assert.Equal(Now, NextRunCalculator.Initial(s, Now, 0, new FixedRandom(5)));
    }

    [Fact]
    public void Initial_Interval_RealRandom_StaysInRange()
    {
        var s = SourceBuilder.Interval(120);
        for (var i = 0; i < 200; i++)
        {
            var next = NextRunCalculator.Initial(s, Now, 60)!.Value;
            Assert.InRange(next, Now, Now.AddMinutes(60));
        }
    }

    [Fact]
    public void Initial_Cron_IsNextOccurrence_Utc()
    {
        Assert.Equal(new DateTime(2026, 12, 10, 3, 0, 0, DateTimeKind.Utc), NextRunCalculator.Initial(SourceBuilder.Cron("0 3 * * *"), Now, 60));
        Assert.Equal(new DateTime(2026, 12, 9, 12, 15, 0, DateTimeKind.Utc), NextRunCalculator.Initial(SourceBuilder.Cron("*/15 * * * *"), Now, 60));
    }

    [Fact]
    public void Initial_Manual_IsNull() => Assert.Null(NextRunCalculator.Initial(SourceBuilder.Manual(), Now, 60));

    // ---- AfterRun ----

    [Theory]
    [InlineData(RunStatus.Success)]
    [InlineData(RunStatus.Partial)]
    [InlineData(RunStatus.Skipped)]
    public void AfterRun_NonFailure_IsNowPlusInterval(RunStatus status) =>
        Assert.Equal(Now.AddMinutes(90), NextRunCalculator.AfterRun(SourceBuilder.Interval(90), status, 0, Now));

    [Theory]
    [InlineData(1, 60)]
    [InlineData(2, 120)]
    [InlineData(3, 240)]
    [InlineData(4, 480)]
    [InlineData(5, 480)]    // tetto x8
    [InlineData(20, 480)]
    public void AfterRun_Error_BacksOffExponentially_CappedAtEight(int failures, int expectedMinutes) =>
        Assert.Equal(Now.AddMinutes(expectedMinutes), NextRunCalculator.AfterRun(SourceBuilder.Interval(60), RunStatus.Error, failures, Now));

    [Fact]
    public void AfterRun_Error_IsCappedByMaxBackoffDays()
    {
        var s = SourceBuilder.Interval(1440); // x8 = 8 giorni > 7
        Assert.Equal(Now.AddDays(7), NextRunCalculator.AfterRun(s, RunStatus.Error, 10, Now, maxBackoffDays: 7));
        Assert.Equal(Now.AddDays(2), NextRunCalculator.AfterRun(s, RunStatus.Error, 10, Now, maxBackoffDays: 2));
    }

    [Fact]
    public void AfterRun_Blocked_WaitsAtLeast24Hours()
    {
        Assert.Equal(Now.AddHours(24), NextRunCalculator.AfterRun(SourceBuilder.Interval(60), RunStatus.Blocked, 1, Now));
        // intervallo piu' lungo di 24 h: vale quello (con backoff)
        Assert.Equal(Now.AddDays(3), NextRunCalculator.AfterRun(SourceBuilder.Interval(3 * 1440), RunStatus.Blocked, 1, Now));
    }

    [Fact]
    public void AfterRun_Manual_IsNull() =>
        Assert.Null(NextRunCalculator.AfterRun(SourceBuilder.Manual(), RunStatus.Success, 0, Now));

    [Fact]
    public void AfterRun_Cron_IsNextOccurrence_AndIgnoresBackoff()
    {
        var s = SourceBuilder.Cron("0 3 * * *");
        var expected = new DateTime(2026, 12, 10, 3, 0, 0, DateTimeKind.Utc);
        Assert.Equal(expected, NextRunCalculator.AfterRun(s, RunStatus.Success, 0, Now));
        Assert.Equal(expected, NextRunCalculator.AfterRun(s, RunStatus.Error, 5, Now));
    }

    [Fact]
    public void AfterRun_Cron_Blocked_IsPushedTo24Hours()
    {
        var s = SourceBuilder.Cron("*/15 * * * *");
        Assert.Equal(Now.AddHours(24), NextRunCalculator.AfterRun(s, RunStatus.Blocked, 1, Now));
    }

    // ---- Reschedule ----

    [Fact]
    public void Reschedule_Interval_IsNowPlusInterval() =>
        Assert.Equal(Now.AddMinutes(45), NextRunCalculator.Reschedule(SourceBuilder.Interval(45), Now));

    [Fact]
    public void Reschedule_Cron_IsNextOccurrence() =>
        Assert.Equal(new DateTime(2026, 12, 10, 3, 0, 0, DateTimeKind.Utc), NextRunCalculator.Reschedule(SourceBuilder.Cron("0 3 * * *"), Now));

    [Fact]
    public void Reschedule_Manual_IsNull() => Assert.Null(NextRunCalculator.Reschedule(SourceBuilder.Manual(), Now));
}
