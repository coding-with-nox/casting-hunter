using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Tests;

public class CrmOpportunityTests
{
    private static Opportunity NewOpp(decimal? value = null, decimal? costs = null) =>
        Opportunity.Create(Guid.NewGuid(), Guid.NewGuid(), expectedValue: value, expectedCosts: costs);

    [Fact]
    public void Create_StartsInDaQualificareWithInitialStageChange()
    {
        var o = NewOpp();
        Assert.Equal(OpportunityStage.DaQualificare, o.Stage);
        var change = Assert.Single(o.StageChanges);
        Assert.Null(change.FromStage);
        Assert.Equal(OpportunityStage.DaQualificare, change.ToStage);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Create_InvalidProbability_Throws(int p) =>
        Assert.Throws<DomainValidationException>(() =>
            Opportunity.Create(Guid.NewGuid(), Guid.NewGuid(), probability: p));

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(null)]
    public void Create_ValidProbability_Ok(int? p) =>
        Assert.Equal(p, Opportunity.Create(Guid.NewGuid(), Guid.NewGuid(), probability: p).Probability);

    [Fact]
    public void ChangeStage_RecordsFromToAndNote()
    {
        var o = NewOpp();
        var change = o.ChangeStage(OpportunityStage.DaContattare, "u1", "  pronto  ");

        Assert.Equal(OpportunityStage.DaContattare, o.Stage);
        Assert.Equal(OpportunityStage.DaQualificare, change.FromStage);
        Assert.Equal(OpportunityStage.DaContattare, change.ToStage);
        Assert.Equal("pronto", change.Note);
        Assert.Equal("u1", change.OwnerId);
        Assert.Equal(2, o.StageChanges.Count);
        Assert.Contains(change, o.StageChanges);
    }

    [Fact]
    public void ChangeStage_SameStage_Throws() =>
        Assert.Throws<DomainValidationException>(() => NewOpp().ChangeStage(OpportunityStage.DaQualificare, null, null));

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void ChangeStage_PersoWithoutReason_ThrowsAndKeepsStage(string? reason)
    {
        var o = NewOpp();
        Assert.Throws<DomainValidationException>(() => o.ChangeStage(OpportunityStage.Perso, null, null, reason));
        Assert.Equal(OpportunityStage.DaQualificare, o.Stage);
        Assert.Single(o.StageChanges);
    }

    [Fact]
    public void ChangeStage_PersoWithReason_StoresReason()
    {
        var o = NewOpp();
        o.ChangeStage(OpportunityStage.Perso, null, null, " budget ");
        Assert.Equal(OpportunityStage.Perso, o.Stage);
        Assert.Equal("budget", o.LossReason);
    }

    [Theory]
    [InlineData(1000, 400, 600)]
    [InlineData(1000, null, 1000)]
    [InlineData(500, 800, -300)]
    public void ExpectedMargin_IsValueMinusCosts(int value, int? costs, int expected)
    {
        var o = NewOpp(value, costs);
        Assert.Equal((decimal)expected, o.ExpectedMargin);
    }

    [Fact]
    public void ExpectedMargin_NullWithoutValue() => Assert.Null(NewOpp(null, 100m).ExpectedMargin);

    private static OpportunityActivity Add(Opportunity o, ActivityType t, ActivityStatus s, DateTime? at, DateTime? due = null) =>
        o.AddActivity(t, "att", at, due, s, null, null, null);

    [Fact]
    public void ContactActivity_Completed_SetsFirstAndLastContact()
    {
        var o = NewOpp();
        var when = DateTime.UtcNow.AddDays(-3);
        Add(o, ActivityType.Telefonata, ActivityStatus.Completata, when);
        Assert.Equal(when, o.FirstContactDate);
        Assert.Equal(when, o.LastContactDate);
    }

    [Fact]
    public void ContactActivity_Later_UpdatesLastKeepsFirst()
    {
        var o = NewOpp();
        var first = DateTime.UtcNow.AddDays(-10);
        var second = DateTime.UtcNow.AddDays(-2);
        Add(o, ActivityType.EmailIniziale, ActivityStatus.Completata, first);
        Add(o, ActivityType.FollowUp, ActivityStatus.Completata, second);
        Assert.Equal(first, o.FirstContactDate);
        Assert.Equal(second, o.LastContactDate);
    }

    [Fact]
    public void ContactActivity_Cancelled_Ignored()
    {
        var o = NewOpp();
        Add(o, ActivityType.Telefonata, ActivityStatus.Annullata, DateTime.UtcNow.AddDays(-1));
        Assert.Null(o.FirstContactDate);
        Assert.Null(o.LastContactDate);
    }

    [Fact]
    public void ContactActivity_OnlyPlanned_Ignored()
    {
        var o = NewOpp();
        Add(o, ActivityType.Telefonata, ActivityStatus.DaFare, null, DateTime.UtcNow.AddDays(2));
        Assert.Null(o.LastContactDate);
    }

    [Fact]
    public void ContactActivity_InFuture_Ignored()
    {
        var o = NewOpp();
        Add(o, ActivityType.Incontro, ActivityStatus.Completata, DateTime.UtcNow.AddDays(5));
        Assert.Null(o.FirstContactDate);
        Assert.Null(o.LastContactDate);
    }

    [Fact]
    public void NonContactActivity_Ignored()
    {
        var o = NewOpp();
        Add(o, ActivityType.VerificaDati, ActivityStatus.Completata, DateTime.UtcNow.AddDays(-1));
        Assert.Null(o.LastContactDate);
    }

    [Fact]
    public void Activity_EmptyTitle_Throws() =>
        Assert.Throws<DomainValidationException>(() =>
            NewOpp().AddActivity(ActivityType.Altro, " ", null, null, ActivityStatus.DaFare, null, null, null));

    [Fact]
    public void CrmOrganization_Create_RequiresName()
    {
        Assert.Throws<DomainValidationException>(() => CrmOrganization.Create("  "));
        var org = CrmOrganization.Create(" Teatro X ");
        Assert.Equal("Teatro X", org.Name);
        Assert.Equal(Reliability.DaVerificare, org.Reliability);
    }
}
