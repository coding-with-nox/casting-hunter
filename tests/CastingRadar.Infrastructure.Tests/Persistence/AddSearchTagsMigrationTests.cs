using CastingRadar.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CastingRadar.Infrastructure.Tests.Persistence;

/// <summary>Migrazione AddSearchTags su SQLite: copia BandoKeywordExclusions in SearchTags (Scope=Bandi, Mode=Exclude).
/// Postgres non e' disponibile nei test: il SQL e' comune ma non verificato su quel motore.</summary>
public sealed class AddSearchTagsMigrationTests : IDisposable
{
    private const string TargetMigration = "20261210181932_AddSearchTags";

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"tags-migration-{Guid.NewGuid():N}.db");
    private string ConnectionString => $"Data Source={_dbPath}";

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { File.Delete(_dbPath); } catch { /* best effort */ }
    }

    private CastingRadarDbContext NewContext() => new(
        new DbContextOptionsBuilder<CastingRadarDbContext>()
            .UseSqlite(ConnectionString)
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
            .Options);

    private static void Exec(SqliteConnection c, string sql, params (string, object)[] ps)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v);
        cmd.ExecuteNonQuery();
    }

    private async Task<List<(string Scope, string Mode, string Term, string? Owner)>> MigrateWithAsync(params string[] words)
    {
        string previous;
        await using (var db = NewContext())
        {
            var all = db.GetService<IMigrationsAssembly>().Migrations.Keys.OrderBy(k => k).ToList();
            previous = all[all.IndexOf(TargetMigration) - 1];
            await db.GetService<IMigrator>().MigrateAsync(previous);
        }

        using (var c = new SqliteConnection(ConnectionString))
        {
            c.Open();
            Exec(c, "DELETE FROM \"BandoKeywordExclusions\"");
            foreach (var w in words)
                Exec(c, "INSERT INTO \"BandoKeywordExclusions\" (\"Word\",\"CreatedAt\") VALUES ($w,'2026-12-01 10:00:00')", ("$w", w));
        }

        await using (var db = NewContext()) await db.Database.MigrateAsync();

        var rows = new List<(string, string, string, string?)>();
        using var c2 = new SqliteConnection(ConnectionString);
        c2.Open();
        using var cmd = c2.CreateCommand();
        cmd.CommandText = "SELECT \"Scope\",\"Mode\",\"Term\",\"OwnerId\" FROM \"SearchTags\" ORDER BY \"Term\"";
        using var r = cmd.ExecuteReader();
        while (r.Read()) rows.Add((r.GetString(0), r.GetString(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3)));
        return rows;
    }

    [Fact]
    public async Task Words_are_copied_as_Bandi_Exclude_with_trailing_star_added_only_when_missing()
    {
        var rows = await MigrateWithAsync("Stage", "  volon  ", "tirocin*", "attore stage");

        Assert.Equal(["attore stage*", "stage*", "tirocin*", "volon*"], rows.Select(r => r.Term).ToArray());
        Assert.All(rows, r =>
        {
            Assert.Equal("Bandi", r.Scope);
            Assert.Equal("Exclude", r.Mode);
            Assert.Null(r.Owner);
        });
    }

    [Fact]
    public async Task Empty_blank_star_only_and_overlong_words_are_dropped()
    {
        var rows = await MigrateWithAsync("", "   ", "*", " * ", new string('a', 61), new string('a', 60), new string('b', 59), new string('c', 60) + "*", "ok");

        // 60 caratteri + '*' = 61 (scartata); 59 + '*' = 60 (ok); 61 + '*' scartata; "c"*60 + '*' = 61 scartata.
        Assert.Equal([new string('b', 59) + "*", "ok*"], rows.Select(r => r.Term).OrderBy(t => t, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public async Task Duplicates_after_normalization_collapse_into_one_tag()
    {
        var rows = await MigrateWithAsync("Stage", "stage", "STAGE*", " stage ");
        Assert.Equal(["stage*"], rows.Select(r => r.Term).ToArray());
    }

    [Fact]
    public async Task Legacy_table_is_kept_untouched_for_rollback()
    {
        await MigrateWithAsync("stage");
        using var c = new SqliteConnection(ConnectionString);
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM \"BandoKeywordExclusions\"";
        Assert.Equal(1L, cmd.ExecuteScalar());
    }

    [Fact]
    public async Task Migrated_rows_materialize_through_the_EF_model()
    {
        await MigrateWithAsync("software");
        await using var db = NewContext();
        var tag = await db.SearchTags.AsNoTracking().SingleAsync();
        Assert.Equal(Domain.Enums.TagScope.Bandi, tag.Scope);
        Assert.Equal(Domain.Enums.TagMode.Exclude, tag.Mode);
        Assert.Equal("software*", tag.Term);
    }

    [Fact]
    public async Task Empty_legacy_table_creates_no_tags()
    {
        Assert.Empty(await MigrateWithAsync());
    }
}
