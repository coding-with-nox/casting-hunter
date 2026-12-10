using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Tests;

public class CrmFase2DomainTests
{
    private static Opportunity NewOpp() => Opportunity.Create(Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public void NextAction_CreatesLinkedActivity_AndClearingCancelsIt()
    {
        var o = NewOpp();
        var due = DateTime.UtcNow.AddDays(3);
        o.Update(OpportunityPriority.Media, null, null, null, null, null, "Chiamare il direttore", due, null, null);

        var a = Assert.Single(o.Activities);
        Assert.True(a.IsNextAction);
        Assert.Equal("Chiamare il direttore", a.Title);
        Assert.Equal(ActivityStatus.DaFare, a.Status);

        o.Update(OpportunityPriority.Media, null, null, null, null, null, "Scrivere una mail", due.AddDays(1), null, null);
        Assert.Single(o.Activities);
        Assert.Equal("Scrivere una mail", a.Title);

        o.Update(OpportunityPriority.Media, null, null, null, null, null, null, null, null, null);
        Assert.Equal(ActivityStatus.Annullata, a.Status);
    }

    [Fact]
    public void CompletingNextActionActivity_ClearsNextActionOnOpportunity()
    {
        var o = NewOpp();
        o.Update(OpportunityPriority.Media, null, null, null, null, null, "Inviare dossier", DateTime.UtcNow.AddDays(1), null, null);
        var a = o.Activities.Single();
        o.UpdateActivity(a.Id, a.Type, a.Title, null, a.DueAt, ActivityStatus.Completata, "ok", null);
        Assert.Null(o.NextAction);
        Assert.Null(o.NextActionDate);
    }

    [Fact]
    public void SuggestedActivity_IsIdempotentOnKey_AndAcceptable()
    {
        var o = NewOpp();
        var first = o.AddSuggestedActivity("regola:1", ActivityType.FollowUp, "Follow-up", DateTime.UtcNow.AddDays(2));
        var second = o.AddSuggestedActivity("regola:1", ActivityType.FollowUp, "Follow-up", DateTime.UtcNow.AddDays(2));
        Assert.NotNull(first);
        Assert.Null(second);
        Assert.True(first!.IsSuggested);
        o.AcceptSuggestion(first.Id);
        Assert.False(first.IsSuggested);
    }

    [Fact]
    public void Proposal_NoDefaultAmount_AndValidation()
    {
        var p = EconomicProposal.Create(Guid.NewGuid(), 1, null, ProposalStatus.Bozza, null, null, null, null);
        Assert.Null(p.Amount);
        Assert.Throws<DomainValidationException>(() => p.Update(-1, ProposalStatus.Bozza, null, null, null, null));
        p.Update(null, ProposalStatus.Inviata, null, null, null, null);
        Assert.NotNull(p.SentAt);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.org/a")]
    [InlineData("non un link")]
    public void Material_RejectsNonHttpLinks(string url) =>
        Assert.Throws<DomainValidationException>(() => Material.Create(Guid.NewGuid(), null, "x", url, MaterialKind.Video, null));

    [Fact]
    public void Material_RequiresProductionOrOpportunity() =>
        Assert.Throws<DomainValidationException>(() => Material.Create(null, null, "x", "https://example.org", MaterialKind.Altro, null));

    [Fact]
    public void Replica_EndBeforeStart_IsRejected()
    {
        var e = Engagement.Create(Guid.NewGuid(), "Stagione", null, EngagementStatus.Ipotesi, null);
        var s = DateTime.UtcNow;
        Assert.Throws<DomainValidationException>(() => e.AddReplica(s, s.AddHours(-1), null, null));
    }

    [Fact]
    public void ImapSettings_RejectsPlaintextSecurity()
    {
        var s = ImapSettings.CreateEmpty();
        Assert.Throws<DomainValidationException>(() => s.Update("imap.example.org", 143, "None", "u", "INBOX", null, true, null, null));
        s.Update("imap.example.org", 993, ImapSettings.SslOnConnect, "u", "INBOX", null, true, null, "cifrata");
        Assert.True(s.HasPassword);
        s.Update("imap.example.org", 993, ImapSettings.SslOnConnect, "u", "INBOX", null, true, null, null);
        Assert.True(s.HasPassword); // null = password invariata
    }
}
