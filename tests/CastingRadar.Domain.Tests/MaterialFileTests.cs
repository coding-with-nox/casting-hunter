using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Tests;

/// <summary>Materiali: ogni versione ha link e/o file, mai nessuno dei due quando serve (approvazione, modifica, rimozione file).</summary>
public class MaterialFileTests
{
    private static readonly Guid Prod = Guid.NewGuid();

    private static Material WithUrl(string url = "https://example.org/a") =>
        Material.Create(Prod, null, "Locandina", url, MaterialKind.Documento, null);

    private static Material Empty() => Material.Create(Prod, null, "Locandina", "", MaterialKind.Documento, null);

    private static MaterialVersion Latest(Material m) => m.Versions.OrderByDescending(v => v.Number).First();

    [Fact]
    public void Create_with_url_only_has_link_and_no_file()
    {
        var m = WithUrl();
        var v = Assert.Single(m.Versions);
        Assert.Equal("https://example.org/a", v.Url);
        Assert.False(v.HasFile);
    }

    [Fact]
    public void Create_without_url_is_allowed_waiting_for_a_file()
    {
        var m = Empty();
        var v = Assert.Single(m.Versions);
        Assert.Equal("", v.Url);
        Assert.False(v.HasFile);
    }

    [Fact]
    public void Version_without_url_and_file_cannot_be_approved()
    {
        var m = Empty();
        Assert.Throws<DomainValidationException>(() => m.ApproveVersion(Latest(m).Id));
        Assert.Null(m.ApprovedVersionId);
    }

    [Fact]
    public void Version_with_only_file_can_be_approved()
    {
        var m = Empty();
        var v = Latest(m);
        m.AttachFile(v.Id, "locandina.pdf", "application/pdf", 10, Guid.NewGuid().ToString("N"));
        m.ApproveVersion(v.Id);
        Assert.Equal(v.Id, m.ApprovedVersionId);
        Assert.True(v.HasFile);
    }

    [Fact]
    public void Version_with_only_url_can_be_approved()
    {
        var m = WithUrl();
        m.ApproveVersion(Latest(m).Id);
        Assert.NotNull(m.ApprovedVersionId);
    }

    [Fact]
    public void AddVersion_without_url_is_empty_and_not_approvable_until_a_file_is_attached()
    {
        var m = WithUrl();
        var v2 = m.AddVersion("", null);
        Assert.Equal(2, v2.Number);
        Assert.Throws<DomainValidationException>(() => m.ApproveVersion(v2.Id));
        m.AttachFile(v2.Id, "b.png", "image/png", 5, Guid.NewGuid().ToString("N"));
        m.ApproveVersion(v2.Id);
        Assert.Equal(v2.Id, m.ApprovedVersionId);
    }

    [Fact]
    public void Update_removing_the_url_is_rejected_when_latest_version_has_no_file()
    {
        var m = WithUrl();
        var ex = Assert.Throws<DomainValidationException>(() => m.Update("Locandina", "", MaterialKind.Documento, null));
        Assert.Contains("link o un file", ex.Message);
        Assert.Equal("https://example.org/a", m.Url);
        Assert.Equal("https://example.org/a", Latest(m).Url);
    }

    [Fact]
    public void Update_removing_the_url_is_allowed_when_latest_version_has_a_file()
    {
        var m = WithUrl();
        m.AttachFile(Latest(m).Id, "a.pdf", "application/pdf", 1, Guid.NewGuid().ToString("N"));
        m.Update("Locandina", "", MaterialKind.Documento, null);
        Assert.Equal("", m.Url);
        Assert.Equal("", Latest(m).Url);
        Assert.True(Latest(m).HasFile);
    }

    [Fact]
    public void Update_rejects_non_http_urls()
    {
        var m = WithUrl();
        Assert.Throws<DomainValidationException>(() => m.Update("x", "file:///c:/a", MaterialKind.Documento, null));
    }

    [Fact]
    public void DetachFile_is_rejected_when_version_would_be_left_empty()
    {
        var m = Empty();
        var v = Latest(m);
        m.AttachFile(v.Id, "a.pdf", "application/pdf", 1, "k1");
        var ex = Assert.Throws<DomainValidationException>(() => m.DetachFile(v.Id));
        Assert.Contains("senza link e senza file", ex.Message);
        Assert.True(v.HasFile);
        Assert.Equal("k1", v.StorageKey);
    }

    [Fact]
    public void DetachFile_with_url_clears_file_metadata_and_returns_the_old_key()
    {
        var m = WithUrl();
        var v = Latest(m);
        m.AttachFile(v.Id, "a.pdf", "application/pdf", 1, "k1");
        Assert.Equal("k1", m.DetachFile(v.Id));
        Assert.False(v.HasFile);
        Assert.Null(v.FileName);
        Assert.Null(v.ContentType);
        Assert.Null(v.SizeBytes);
        Assert.Equal("https://example.org/a", v.Url);
    }

    [Fact]
    public void DetachFile_without_file_returns_null()
    {
        var m = WithUrl();
        Assert.Null(m.DetachFile(Latest(m).Id));
    }

    [Fact]
    public void AttachFile_replaces_the_previous_file_and_returns_its_key()
    {
        var m = WithUrl();
        var v = Latest(m);
        Assert.Null(m.AttachFile(v.Id, "a.pdf", "application/pdf", 1, "k1"));
        Assert.Equal("k1", m.AttachFile(v.Id, "b.png", "image/png", 2, "k2"));
        Assert.Equal("k2", v.StorageKey);
        Assert.Equal("b.png", v.FileName);
        Assert.Equal(2, v.SizeBytes);
    }

    [Fact]
    public void AttachFile_requires_known_version_and_storage_key()
    {
        var m = WithUrl();
        Assert.Throws<DomainValidationException>(() => m.AttachFile(Guid.NewGuid(), "a.pdf", "application/pdf", 1, "k"));
        Assert.Throws<DomainValidationException>(() => m.AttachFile(Latest(m).Id, "a.pdf", "application/pdf", 1, " "));
    }

    [Fact]
    public void DetachFile_unknown_version_is_rejected()
    {
        Assert.Throws<DomainValidationException>(() => WithUrl().DetachFile(Guid.NewGuid()));
    }
}
