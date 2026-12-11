using CastingRadar.Application.Crm;
using CastingRadar.Application.DTOs;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Tests;

/// <summary>Candidati allegato (solo Condivisibile, Kind richiesto, versione approvata) e rendering di {{materiali}}.</summary>
public class MaterialCandidatesTests
{
    private static Material Mat(string title, MaterialKind kind = MaterialKind.Documento,
        MaterialVisibility vis = MaterialVisibility.Condivisibile, bool approve = true, string url = "https://example.org/x",
        bool file = false)
    {
        var m = Material.Create(Guid.NewGuid(), null, title, url, kind, null, null, vis);
        var v = m.Versions.Single();
        if (file) m.AttachFile(v.Id, "f.pdf", "application/pdf", 100, Guid.NewGuid().ToString("N"));
        if (approve) m.ApproveVersion(v.Id);
        return m;
    }

    private static readonly MaterialKind[] Docs = [MaterialKind.Documento];

    [Fact]
    public void Only_shared_materials_of_requested_kinds_with_approved_version_are_candidates()
    {
        var ok = Mat("Ok");
        var internal_ = Mat("Interno", vis: MaterialVisibility.Interno);
        var otherKind = Mat("Video", MaterialKind.Video);
        var warnings = new List<string>();

        var res = MaterialCandidates.Select([ok, internal_, otherKind], Docs, warnings);

        Assert.Equal(ok.Id, Assert.Single(res).Material.Id);
        Assert.Empty(warnings); // interni e altri tipi sono scartati in silenzio
    }

    [Fact]
    public void Unapproved_shared_material_produces_warning_and_is_skipped()
    {
        var warnings = new List<string>();
        var res = MaterialCandidates.Select([Mat("Bozza", approve: false)], Docs, warnings);
        Assert.Empty(res);
        Assert.Equal(["«Bozza»: nessuna versione approvata"], warnings);
    }

    [Fact]
    public void Approved_version_is_the_one_returned_even_when_a_newer_exists()
    {
        var m = Mat("Doc");
        var approved = m.Versions.Single();
        m.AddVersion("https://example.org/v2", null);
        var res = MaterialCandidates.Select([m], Docs, []);
        Assert.Equal(approved.Id, Assert.Single(res).Version.Id);
    }

    [Fact]
    public void Candidates_are_sorted_by_title_ignoring_case()
    {
        var res = MaterialCandidates.Select([Mat("b"), Mat("C"), Mat("A")], Docs, []);
        Assert.Equal(["A", "b", "C"], res.Select(c => c.Material.Title));
    }

    [Fact]
    public void Dto_exposes_url_and_file_only_when_present()
    {
        var link = MaterialCandidates.ToDto(MaterialCandidates.Select([Mat("L")], Docs, []).Single());
        Assert.Equal("https://example.org/x", link.Url);
        Assert.Null(link.File);

        var fileOnly = MaterialCandidates.ToDto(MaterialCandidates.Select([Mat("F", url: "", file: true)], Docs, []).Single());
        Assert.Null(fileOnly.Url);
        Assert.Equal(new RenderedFileDto("f.pdf", 100), fileOnly.File);
    }

    // -- Renderer ----------------------------------------------------------------

    private static RenderedMaterialDto Link(string title, string url) =>
        new(Guid.NewGuid(), title, MaterialKind.Documento, Guid.NewGuid(), 1, url, null);

    private static RenderedMaterialDto FileOnly(string title) =>
        new(Guid.NewGuid(), title, MaterialKind.Documento, Guid.NewGuid(), 1, null, new RenderedFileDto("f.pdf", 10));

    private static EmailTemplate Tpl(string body) => EmailTemplate.Create("T", "Per {organizzazione}", body, null);

    [Fact]
    public void Placeholder_is_replaced_with_links_and_attachment_markers()
    {
        var d = EmailTemplateRenderer.Render(Tpl("Ciao.\n{{materiali}}\nGrazie"), "Org", "Camp", "Prod", null,
            [Link("Trailer", "https://y/t"), FileOnly("Locandina")]);
        Assert.Equal("Ciao.\n- Trailer: https://y/t\n- Locandina (in allegato)\nGrazie", d.Body);
        Assert.Equal(2, d.Materials.Count);
    }

    [Fact]
    public void Placeholder_is_case_insensitive()
    {
        var d = EmailTemplateRenderer.Render(Tpl("A {{MATERIALI}} B"), "Org", "Camp", "Prod", null, [Link("T", "https://y")]);
        Assert.Equal("A - T: https://y B", d.Body);
    }

    [Fact]
    public void List_is_appended_at_the_end_when_placeholder_is_missing()
    {
        var d = EmailTemplateRenderer.Render(Tpl("Corpo   \n"), "Org", "Camp", "Prod", null, [Link("T", "https://y")]);
        Assert.Equal("Corpo\n\n- T: https://y", d.Body);
    }

    [Fact]
    public void Body_is_untouched_without_materials_and_no_placeholder()
    {
        var d = EmailTemplateRenderer.Render(Tpl("Corpo"), "Org", "Camp", "Prod", null, []);
        Assert.Equal("Corpo", d.Body);
        Assert.Empty(d.Materials);
    }

    [Fact]
    public void Placeholder_without_materials_is_removed()
    {
        var d = EmailTemplateRenderer.Render(Tpl("A{{materiali}}B"), "Org", "Camp", "Prod", null, []);
        Assert.Equal("AB", d.Body);
    }

    [Fact]
    public void Braces_inside_material_titles_are_not_interpreted_as_placeholders()
    {
        var d = EmailTemplateRenderer.Render(Tpl("{{materiali}}"), "Org", "Camp", "Prod", null, [FileOnly("Per {organizzazione}")]);
        Assert.Equal("- Per {organizzazione} (in allegato)", d.Body);
    }

    [Fact]
    public void Warnings_are_passed_through_and_other_placeholders_still_filled()
    {
        var d = EmailTemplateRenderer.Render(Tpl("{organizzazione} {{materiali}}"), "Org", "Camp", "Prod", null, [],
            ["«X»: nessuna versione approvata"]);
        Assert.Equal("Per Org", d.Subject);
        Assert.Equal(["«X»: nessuna versione approvata"], d.Warnings);
    }

    [Fact]
    public void Template_attachment_kinds_are_deduplicated_and_validated()
    {
        var t = EmailTemplate.Create("T", "", "b", null, null, [MaterialKind.Video, MaterialKind.Video]);
        Assert.Equal([MaterialKind.Video], t.AttachmentKinds);
        t.Update("T", "", "b", null); // null = invariati
        Assert.Equal([MaterialKind.Video], t.AttachmentKinds);
        t.Update("T", "", "b", null, []);
        Assert.Empty(t.AttachmentKinds);
        Assert.Throws<DomainValidationException>(() => t.Update("T", "", "b", null, [(MaterialKind)99]));
    }
}
