using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Tests;

public class CrmFase3DomainTests
{
    private static (Engagement E, Guid R1, Guid R2) TwoReplicas()
    {
        var e = Engagement.Create(Guid.NewGuid(), "Stagione", null, EngagementStatus.Confermata, null);
        var s = new DateTime(2031, 1, 1, 20, 0, 0, DateTimeKind.Utc);
        return (e, e.AddReplica(s, null, null, null).Id, e.AddReplica(s.AddDays(1), null, null, null).Id);
    }

    [Fact]
    public void CompleteReplica_SetsSvolta_WithNoDefaultActuals()
    {
        var (e, r1, _) = TwoReplicas();
        var r = e.CompleteReplica(r1, null, null, null);
        Assert.Equal(EngagementStatus.Svolta, r.Status);
        Assert.Null(r.Attendance);
        Assert.Null(r.Revenue);
        Assert.False(r.HasActuals);
        Assert.Null(r.ActualsRecordedAt);
        Assert.Equal(EngagementStatus.Confermata, e.Status);
    }

    [Fact]
    public void CompleteReplica_AllDone_ClosesEngagement_IgnoringCancelled()
    {
        var (e, r1, r2) = TwoReplicas();
        var r3 = e.AddReplica(DateTime.UtcNow, null, null, null, EngagementStatus.Annullata).Id;
        e.CompleteReplica(r1, 10, 99.999m, " ok ");
        Assert.NotEqual(EngagementStatus.Svolta, e.Status);
        var last = e.CompleteReplica(r2, null, null, null);
        Assert.Equal(EngagementStatus.Svolta, e.Status);
        Assert.Equal(EngagementStatus.Annullata, e.Replicas.Single(x => x.Id == r3).Status);
        Assert.Equal(100.00m, e.Replicas.Single(x => x.Id == r1).Revenue);
        Assert.Equal("ok", e.Replicas.Single(x => x.Id == r1).ActualsNotes);
        Assert.NotNull(last);
    }

    [Fact]
    public void Actuals_Validation()
    {
        var (e, r1, _) = TwoReplicas();
        Assert.Throws<DomainValidationException>(() => e.UpdateActuals(r1, 5, null, null)); // non ancora svolta
        Assert.Throws<DomainValidationException>(() => e.CompleteReplica(r1, -1, null, null));
        Assert.Throws<DomainValidationException>(() => e.CompleteReplica(r1, null, -0.01m, null));
        var cancelled = e.AddReplica(DateTime.UtcNow, null, null, null, EngagementStatus.Annullata).Id;
        Assert.Throws<DomainValidationException>(() => e.CompleteReplica(cancelled, null, null, null));
        Assert.Throws<DomainValidationException>(() => e.CompleteReplica(Guid.NewGuid(), null, null, null));
    }

    [Fact]
    public void Material_Versions_AreProgressive_AndApprovalIsUnique()
    {
        var m = Material.Create(Guid.NewGuid(), null, "Trailer", "https://example.org/a", MaterialKind.Video, null);
        Assert.Equal(MaterialVisibility.Interno, m.Visibility);
        var v1 = m.Versions.Single();
        Assert.Equal(1, v1.Number);
        var v2 = m.AddVersion("https://example.org/b", null);
        Assert.Equal(2, v2.Number);
        Assert.Equal("https://example.org/b", m.Url);
        m.ApproveVersion(v1.Id);
        m.ApproveVersion(v2.Id);
        Assert.Equal(v2.Id, m.ApprovedVersionId);
        Assert.Throws<DomainValidationException>(() => m.RemoveVersion(v2.Id));
        Assert.True(m.RemoveVersion(v1.Id));
        Assert.Throws<DomainValidationException>(() => m.RemoveVersion(v2.Id));
        Assert.Throws<DomainValidationException>(() => m.AddVersion("javascript:alert(1)", null));
        Assert.Throws<DomainValidationException>(() => m.ApproveVersion(Guid.NewGuid()));
        m.ClearApproval();
        Assert.Null(m.ApprovedVersionId);
        // Dopo la rimozione dell'ultima versione il numero continua (v2 resta la massima)
        Assert.Equal(3, m.AddVersion("https://example.org/c", null).Number);
    }

    [Fact]
    public void MergeLead_FillsOnlyEmptyFields()
    {
        var o = CrmOrganization.Create("Teatro", null, "Firenze", null, Reliability.Verificato);
        var changed = o.MergeLead("Roma", "FI", "Toscana", "https://t.example.org", "01234567890", "https://src", "fonte");
        Assert.True(changed);
        Assert.Equal("Firenze", o.City);      // non sovrascritto
        Assert.Equal("FI", o.Province);
        Assert.Equal("01234567890", o.CodiceFiscale);
        Assert.Equal(Reliability.Verificato, o.Reliability);
        Assert.False(o.MergeLead("Roma", "BO", "Lazio", "https://altro", "09876543210", "https://x", "y"));
        Assert.Equal("FI", o.Province);
    }
}
