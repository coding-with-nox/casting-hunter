using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CastingRadar.Infrastructure.Tests.Persistence;

/// <summary>Smoke su SQLite della migrazione AddMaterialFilesAndTemplateAttachments (colonne file e AttachmentKinds).</summary>
public sealed class AddMaterialFilesMigrationTests : IDisposable
{
    private const string Previous = "20261210181932_AddSearchTags";
    private const string Target = "20261210235316_AddMaterialFilesAndTemplateAttachments";

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"matfiles-migration-{Guid.NewGuid():N}.db");
    private string Cs => $"Data Source={_dbPath}";

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { File.Delete(_dbPath); } catch { /* best effort */ }
    }

    private CastingRadarDbContext NewContext() => new(new DbContextOptionsBuilder<CastingRadarDbContext>()
        .UseSqlite(Cs).ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning)).Options);

    private HashSet<string> Columns(string table)
    {
        using var c = new SqliteConnection(Cs);
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"SELECT name FROM pragma_table_info('{table}')";
        using var r = cmd.ExecuteReader();
        var set = new HashSet<string>();
        while (r.Read()) set.Add(r.GetString(0));
        return set;
    }

    [Fact]
    public async Task Migration_is_the_one_right_after_AddSearchTags()
    {
        await using var db = NewContext();
        var all = db.GetService<IMigrationsAssembly>().Migrations.Keys.OrderBy(k => k).ToList();
        Assert.Equal(Previous, all[all.IndexOf(Target) - 1]);
    }

    [Fact]
    public async Task Adds_file_columns_and_attachment_kinds_and_keeps_existing_templates_readable()
    {
        await using (var db = NewContext()) await db.GetService<IMigrator>().MigrateAsync(Previous);
        Assert.DoesNotContain("StorageKey", Columns("MaterialVersions"));
        Assert.DoesNotContain("AttachmentKinds", Columns("EmailTemplates"));

        var legacyId = Guid.NewGuid();
        using (var c = new SqliteConnection(Cs))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "INSERT INTO \"EmailTemplates\" (\"Id\",\"Name\",\"Subject\",\"Body\",\"CreatedAt\",\"UpdatedAt\") " +
                              $"VALUES ('{legacyId.ToString().ToUpperInvariant()}','Vecchio','S','B','2026-12-01 10:00:00','2026-12-01 10:00:00')";
            cmd.ExecuteNonQuery();
        }

        await using (var db = NewContext()) await db.Database.MigrateAsync();

        var mv = Columns("MaterialVersions");
        foreach (var col in new[] { "FileName", "ContentType", "SizeBytes", "StorageKey" }) Assert.Contains(col, mv);
        Assert.Contains("AttachmentKinds", Columns("EmailTemplates"));

        await using var db2 = NewContext();
        var legacy = await db2.EmailTemplates.AsNoTracking().SingleAsync(t => t.Id == legacyId);
        Assert.Empty(legacy.AttachmentKinds);

        var t2 = EmailTemplate.Create("Nuovo", "S", "B", null, null, [MaterialKind.Video, MaterialKind.Documento]);
        db2.EmailTemplates.Add(t2);
        await db2.SaveChangesAsync();
        await using var db3 = NewContext();
        var back = await db3.EmailTemplates.AsNoTracking().SingleAsync(t => t.Id == t2.Id);
        Assert.Equal([MaterialKind.Video, MaterialKind.Documento], back.AttachmentKinds);
    }

    [Fact]
    public async Task Material_version_file_metadata_roundtrips()
    {
        await using (var db = NewContext()) await db.Database.MigrateAsync();
        var prod = Production.Create("P", "Attiva");
        var m = Material.Create(prod.Id, null, "Doc", "https://example.org/a", MaterialKind.Documento, null);
        var vid = m.Versions.Single().Id;
        m.AttachFile(vid, "a.pdf", "application/pdf", 123, Guid.NewGuid().ToString("N"));
        await using (var db = NewContext())
        {
            db.Productions.Add(prod);
            db.Materials.Add(m);
            await db.SaveChangesAsync();
        }
        await using var db2 = NewContext();
        var back = await db2.Materials.Include(x => x.Versions).AsNoTracking().SingleAsync(x => x.Id == m.Id);
        var v = back.Versions.Single();
        Assert.Equal("a.pdf", v.FileName);
        Assert.Equal("application/pdf", v.ContentType);
        Assert.Equal(123, v.SizeBytes);
        Assert.True(v.HasFile);
    }
}
