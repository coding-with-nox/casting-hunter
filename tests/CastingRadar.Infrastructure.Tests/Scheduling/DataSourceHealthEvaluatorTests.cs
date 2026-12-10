using CastingRadar.Application.Scheduling;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Infrastructure.Tests.Scheduling;

public class DataSourceHealthEvaluatorTests
{
    private static readonly DateTime Now = SourceBuilder.Now;

    private static void Run(DataSource s, RunStatus status, DateTime at) =>
        s.RecordRunResult(status, RunTrigger.Schedule, 1, 1, 1, 10, status is RunStatus.Error or RunStatus.Blocked ? "err" : null, at);

    private static SourceHealth Eval(DataSource s) => DataSourceHealthEvaluator.Evaluate(s, Now);

    [Fact]
    public void Disabled_WinsOverEverything()
    {
        var s = SourceBuilder.Interval(60, enabled: false);
        Run(s, RunStatus.Blocked, Now);
        Assert.Equal(SourceHealth.Disabled, Eval(s));
    }

    [Fact]
    public void NeverRun_WhenEnabledAndNoRunYet() =>
        Assert.Equal(SourceHealth.NeverRun, Eval(SourceBuilder.Interval(60)));

    [Fact]
    public void Blocked_WhenLastRunWasBlocked()
    {
        var s = SourceBuilder.Interval(60);
        Run(s, RunStatus.Blocked, Now.AddMinutes(-5));
        Assert.Equal(SourceHealth.Blocked, Eval(s));
    }

    [Fact]
    public void Blocked_WinsOverFailing()
    {
        var s = SourceBuilder.Interval(60);
        for (var i = 0; i < 4; i++) Run(s, RunStatus.Error, Now.AddMinutes(-10));
        Run(s, RunStatus.Blocked, Now.AddMinutes(-5));
        Assert.Equal(SourceHealth.Blocked, Eval(s));
    }

    [Fact]
    public void Failing_AfterThreeConsecutiveFailures_NotBeforeAndWinsOverStale()
    {
        var s = SourceBuilder.Interval(60);
        Run(s, RunStatus.Success, Now.AddMinutes(-30));
        Run(s, RunStatus.Error, Now.AddMinutes(-20));
        Run(s, RunStatus.Error, Now.AddMinutes(-10));
        Assert.Equal(DataSourceHealthEvaluator.FailingThreshold, 3);
        Assert.Equal(SourceHealth.Ok, Eval(s));                 // 2 fallimenti: non ancora Failing

        Run(s, RunStatus.Error, Now.AddMinutes(-5));
        Assert.Equal(SourceHealth.Failing, Eval(s));
    }

    [Fact]
    public void Failing_WinsOverStale()
    {
        var s = SourceBuilder.Interval(60);
        for (var i = 0; i < 3; i++) Run(s, RunStatus.Error, Now.AddDays(-5));
        Assert.Equal(SourceHealth.Failing, Eval(s));
    }

    [Theory]
    [InlineData(30, SourceHealth.Ok)]
    [InlineData(119, SourceHealth.Ok)]
    [InlineData(120, SourceHealth.Ok)]      // limite incluso: 2 x intervallo
    [InlineData(121, SourceHealth.Stale)]
    [InlineData(60 * 24, SourceHealth.Stale)]
    public void Stale_WhenLastSuccessOlderThanTwiceTheInterval(int minutesAgo, SourceHealth expected)
    {
        var s = SourceBuilder.Interval(60);
        Run(s, RunStatus.Success, Now.AddMinutes(-minutesAgo));
        Assert.Equal(expected, Eval(s));
    }

    [Fact]
    public void Stale_WhenRunButNeverSucceeded()
    {
        var s = SourceBuilder.Interval(60);
        Run(s, RunStatus.Error, Now.AddMinutes(-5));
        Assert.Equal(SourceHealth.Stale, Eval(s));
    }

    [Fact]
    public void Partial_CountsAsSuccess()
    {
        var s = SourceBuilder.Interval(60);
        Run(s, RunStatus.Partial, Now.AddMinutes(-10));
        Assert.Equal(SourceHealth.Ok, Eval(s));
    }

    [Fact]
    public void Cron_AndManual_AreNeverStale()
    {
        var cron = SourceBuilder.Cron("0 3 * * *");
        Run(cron, RunStatus.Success, Now.AddDays(-30));
        Assert.Equal(SourceHealth.Ok, Eval(cron));

        var manual = SourceBuilder.Manual();
        Run(manual, RunStatus.Success, Now.AddDays(-30));
        Assert.Equal(SourceHealth.Ok, Eval(manual));
    }

    [Fact]
    public void SuccessAfterFailures_ResetsToOk()
    {
        var s = SourceBuilder.Interval(60);
        for (var i = 0; i < 5; i++) Run(s, RunStatus.Error, Now.AddMinutes(-30));
        Run(s, RunStatus.Success, Now.AddMinutes(-1));
        Assert.Equal(SourceHealth.Ok, Eval(s));
    }
}
