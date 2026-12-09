using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Tests.Connectors;

public class DataSourceSeedTests
{
    private static readonly DateTime Now = new(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ToEntity_maps_every_declared_field()
    {
        var seed = new DataSourceSeed(
            "Fonte X", DataSourceKind.Lead, "https://example.invalid/api",
            ScheduleMode.Interval, 43200,
            OptionsJson: """{"maxPages":3}""",
            LicenseName: "CC BY 4.0", LicenseUrl: "https://example.invalid/license", LicenseNotes: "Citare la fonte",
            RobotsPolicy: RobotsPolicy.Respect,
            UserAgentPolicy: UserAgentPolicy.Honest,
            Region: SourceRegion.Europe, Regione: "EU", Category: "P2 - Test", Priority: 15,
            IsOfficial: false, IsEnabled: false, MinDelayMs: 3000, Notes: "robots verificato 2026-12-09");

        var e = seed.ToEntity("fonte-x", Now);

        Assert.Equal("Fonte X", e.Name);
        Assert.Equal(DataSourceKind.Lead, e.Kind);
        Assert.Equal("fonte-x", e.ConnectorType);
        Assert.Equal("https://example.invalid/api", e.BaseUrl);
        Assert.Equal(ScheduleMode.Interval, e.ScheduleMode);
        Assert.Equal(43200, e.IntervalMinutes);
        Assert.Equal("""{"maxPages":3}""", e.OptionsJson);
        Assert.Equal("CC BY 4.0", e.LicenseName);
        Assert.Equal("https://example.invalid/license", e.LicenseUrl);
        Assert.Equal("Citare la fonte", e.LicenseNotes);
        Assert.Equal(RobotsPolicy.Respect, e.RobotsPolicy);
        Assert.Equal(UserAgentPolicy.Honest, e.UserAgentPolicy);
        Assert.Equal(SourceRegion.Europe, e.Region);
        Assert.Equal("EU", e.Regione);
        Assert.Equal("P2 - Test", e.Category);
        Assert.Equal(15, e.Priority);
        Assert.False(e.IsOfficial);
        Assert.False(e.IsEnabled);
        Assert.Equal(3000, e.MinDelayMs);
        Assert.Equal("robots verificato 2026-12-09", e.Notes);
        Assert.True(e.IsBuiltIn);
    }

    [Fact]
    public void ToEntity_defaults_are_respectful()
    {
        var e = new DataSourceSeed("Y", DataSourceKind.Bando, IntervalMinutes: 60).ToEntity("y", Now);
        Assert.Equal(RobotsPolicy.Respect, e.RobotsPolicy);
        Assert.Equal(UserAgentPolicy.Honest, e.UserAgentPolicy);
        Assert.Null(e.UserAgentExceptionReason);
        Assert.Null(e.RobotsExceptionReason);
        Assert.True(e.IsEnabled);
    }

    [Fact]
    public void ToEntity_browser_user_agent_keeps_reason()
    {
        var e = new DataSourceSeed("Z", DataSourceKind.Bando, IntervalMinutes: 1440,
            UserAgentPolicy: UserAgentPolicy.Browser, UserAgentExceptionReason: "ANAC blocca UA non browser").ToEntity("z", Now);
        Assert.Equal(UserAgentPolicy.Browser, e.UserAgentPolicy);
        Assert.Equal("ANAC blocca UA non browser", e.UserAgentExceptionReason);
    }

    [Fact]
    public void ToEntity_ignore_robots_keeps_reason()
    {
        var e = new DataSourceSeed("R", DataSourceKind.Bando, IntervalMinutes: 60,
            RobotsPolicy: RobotsPolicy.Ignore, RobotsExceptionReason: "Autorizzazione scritta").ToEntity("r", Now);
        Assert.Equal(RobotsPolicy.Ignore, e.RobotsPolicy);
        Assert.Equal("Autorizzazione scritta", e.RobotsExceptionReason);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ToEntity_browser_without_reason_is_rejected(string? reason)
    {
        var seed = new DataSourceSeed("B", DataSourceKind.Bando, IntervalMinutes: 60,
            UserAgentPolicy: UserAgentPolicy.Browser, UserAgentExceptionReason: reason);
        Assert.Throws<DomainValidationException>(() => seed.ToEntity("b", Now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void ToEntity_ignore_without_reason_is_rejected(string? reason)
    {
        var seed = new DataSourceSeed("I", DataSourceKind.Bando, IntervalMinutes: 60,
            RobotsPolicy: RobotsPolicy.Ignore, RobotsExceptionReason: reason);
        Assert.Throws<DomainValidationException>(() => seed.ToEntity("i", Now));
    }

    [Fact]
    public void ToEntity_interval_without_minutes_is_rejected()
    {
        var seed = new DataSourceSeed("N", DataSourceKind.Bando, ScheduleMode: ScheduleMode.Interval);
        Assert.Throws<DomainValidationException>(() => seed.ToEntity("n", Now));
    }

    [Fact]
    public void ToEntity_manual_needs_no_interval()
    {
        var e = new DataSourceSeed("M", DataSourceKind.Lead, ScheduleMode: ScheduleMode.Manual).ToEntity("m", Now);
        Assert.Equal(ScheduleMode.Manual, e.ScheduleMode);
        Assert.Null(e.IntervalMinutes);
    }

    [Fact]
    public void ToEntity_blank_name_or_connector_type_is_rejected()
    {
        Assert.Throws<DomainValidationException>(() =>
            new DataSourceSeed(" ", DataSourceKind.Lead, ScheduleMode: ScheduleMode.Manual).ToEntity("x", Now));
        Assert.Throws<DomainValidationException>(() =>
            new DataSourceSeed("ok", DataSourceKind.Lead, ScheduleMode: ScheduleMode.Manual).ToEntity(" ", Now));
    }

    [Fact]
    public void DataSourceInfo_is_an_immutable_snapshot_of_the_entity()
    {
        var e = new DataSourceSeed("S", DataSourceKind.Bando, "https://example.invalid/", IntervalMinutes: 60,
            OptionsJson: "{}", LicenseName: "L").ToEntity("s", Now);
        var info = DataSourceInfo.FromEntity(e);
        e.SetBaseUrl("https://changed.invalid/");
        Assert.Equal("https://example.invalid/", info.BaseUrl);
        Assert.Equal("S", info.Name);
        Assert.Equal("s", info.ConnectorType);
        Assert.Equal("L", info.LicenseName);
    }
}
