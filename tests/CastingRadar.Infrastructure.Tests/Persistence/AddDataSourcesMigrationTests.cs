using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CastingRadar.Infrastructure.Tests.Persistence;

/// <summary>
/// Migrazione AddDataSources su SQLite (design §2.3, §2.4): il database viene portato alla migrazione N-1
/// (AddCrmFase1), popolato con righe campione nelle tabelle legacy e poi migrato all'ultima.
/// Postgres non e' disponibile nei test: la riallineamento della sequenza identity resta non verificato (vedi report).
/// </summary>
public sealed class AddDataSourcesMigrationTests : IDisposable
{
    private const string PreviousMigration = "20261209193404_AddCrmFase1";
    private const string TargetMigration = "20261209210820_AddDataSources";

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ds-migration-{Guid.NewGuid():N}.db");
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

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(ConnectionString);
        c.Open();
        return c;
    }

    private static void Exec(SqliteConnection c, string sql)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static List<Dictionary<string, object?>> Query(SqliteConnection c, string sql)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        using var r = cmd.ExecuteReader();
        var rows = new List<Dictionary<string, object?>>();
        while (r.Read())
        {
            var row = new Dictionary<string, object?>();
            for (var i = 0; i < r.FieldCount; i++) row[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i);
            rows.Add(row);
        }
        return rows;
    }

    private static long Count(SqliteConnection c, string table) =>
        (long)Query(c, $"SELECT COUNT(*) AS n FROM \"{table}\"")[0]["n"]!;

    /// <summary>Porta il database a N-1, svuota le tabelle legacy dai seed e inserisce i campioni.</summary>
    private async Task SeedPreviousSchemaAsync()
    {
        await using (var db = NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(PreviousMigration);
        }

        using var c = Open();
        // Il database N-1 contiene le fonti bandi seedate dalle migrazioni: le sostituiamo con campioni controllati.
        Exec(c, "DELETE FROM \"Bandi\"");
        Exec(c, "DELETE FROM \"BandoSources\"");
        Exec(c, "DELETE FROM \"Sources\"");

        Exec(c, """
            INSERT INTO "BandoSources" ("Id","Name","Category","BaseUrl","Priority","IsOfficial","IsEnabled","Regione",
                                        "LastRunAt","LastRunFound","LastRunEligible","LastRunNew","LastRunError") VALUES
            (9001,'Teatro Alfa','P1 - Teatri','https://alfa.example.invalid/',1,1,1,'Toscana','2026-12-01 10:00:00',10,4,2,NULL),
            (9002,'Bando UE','P2 - Europa','https://ue.example.invalid/',12,1,0,'EU','2026-12-02 11:00:00',0,0,0,'HTTP 404'),
            (9003,'Intl Mai Eseguita','P3 - Internazionali','https://intl.example.invalid/',30,0,1,'International',NULL,0,0,0,NULL),
            (9004,'Omonima','P1 - Comuni','https://omonima-bando.example.invalid/',5,1,1,NULL,'2026-12-03 09:30:00',7,3,1,NULL)
            """);

        Exec(c, """
            INSERT INTO "Sources" ("Id","Name","Region","IsEnabled","LastScrapedAt","ErrorCount","Url") VALUES
            (5,'Omonima','Italy',1,'2026-12-02 08:00:00',0,NULL),
            (6,'Casting In Errore','Europe',0,NULL,3,'https://casting-err.example.invalid/'),
            (7,'Casting Mai Eseguito','International',1,NULL,0,NULL),
            (8,'Casting Errore Dopo Successo','Italy',1,'2026-12-04 07:00:00',2,'https://casting8.example.invalid/')
            """);

        Exec(c, """
            INSERT INTO "Bandi" ("Id","Title","IssuerName","IssuerType","SourceName","SourceUrl","BodyText","IsPublic",
                                 "ConfidenceScore","Status","CreatedAt","ContentHash") VALUES
            ('00000000-0000-0000-0000-000000000001','B1','Ente','Teatro','Teatro Alfa','https://a/1','t',1,0.9,'Nuovo','2026-12-01 10:00:00','h1'),
            ('00000000-0000-0000-0000-000000000002','B2','Ente','UE','Bando UE','https://a/2','t',1,0.8,'Nuovo','2026-12-01 10:00:00','h2'),
            ('00000000-0000-0000-0000-000000000003','B3','Ente','Comune','Omonima','https://a/3','t',1,0.7,'Nuovo','2026-12-01 10:00:00','h3'),
            ('00000000-0000-0000-0000-000000000004','B4','Ente','Altro','Fonte Cancellata','https://a/4','t',0,0.6,'Nuovo','2026-12-01 10:00:00','h4'),
            ('00000000-0000-0000-0000-000000000005','B5','Ente','Teatro','Teatro Alfa','https://a/5','t',1,0.9,'Nuovo','2026-12-01 10:00:00','h5')
            """);
    }

    private async Task MigrateToLatestAsync()
    {
        await using var db = NewContext();
        await db.Database.MigrateAsync();
    }

    private static Dictionary<string, object?> Row(SqliteConnection c, DataSourceKind kind, string name) =>
        Assert.Single(Query(c, $"SELECT * FROM \"DataSources\" WHERE \"Kind\"='{kind}' AND \"Name\"='{name}'"));

    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task Previous_migration_is_the_one_just_before_AddDataSources()
    {
        // Guardia: se qualcuno aggiunge una migrazione dopo AddDataSources, questa suite va riconsiderata.
        await using var db = NewContext();
        var all = db.GetService<IMigrationsAssembly>().Migrations.Keys.OrderBy(k => k).ToList();
        Assert.Equal(PreviousMigration, all[all.IndexOf(TargetMigration) - 1]);
    }

    [Fact]
    public async Task Migration_preserves_counts_and_keeps_legacy_tables_renamed()
    {
        await SeedPreviousSchemaAsync();
        await MigrateToLatestAsync();

        using var c = Open();
        Assert.Equal(8, Count(c, "DataSources"));
        Assert.Equal(4, Count(c, "DataSources") - Count(c, "Sources_legacy"));
        Assert.Equal(4, Count(c, "BandoSources_legacy"));
        Assert.Equal(4, Count(c, "Sources_legacy"));
        Assert.Empty(Query(c, "SELECT name FROM sqlite_master WHERE type='table' AND name IN ('Sources','BandoSources')"));
        Assert.Equal(5, Count(c, "Bandi"));
    }

    [Fact]
    public async Task BandoSources_are_mapped_field_by_field()
    {
        await SeedPreviousSchemaAsync();
        await MigrateToLatestAsync();
        using var c = Open();

        // Fonte con run riuscito, regione Toscana, P1.
        var alfa = Row(c, DataSourceKind.Bando, "Teatro Alfa");
        Assert.Equal(9001L, alfa["Id"]);
        Assert.Equal("legacy-bando", alfa["ConnectorType"]);
        Assert.Equal("P1 - Teatri", alfa["Category"]);
        Assert.Equal("https://alfa.example.invalid/", alfa["BaseUrl"]);
        Assert.Equal(1L, alfa["Priority"]);
        Assert.Equal(1L, alfa["IsOfficial"]);
        Assert.Equal(1L, alfa["IsEnabled"]);
        Assert.Equal("Toscana", alfa["Regione"]);
        Assert.Equal("Italy", alfa["Region"]);
        Assert.Equal("Interval", alfa["ScheduleMode"]);
        Assert.Equal(1440L, alfa["IntervalMinutes"]);
        Assert.Equal("ReportOnly", alfa["RobotsPolicy"]);
        Assert.Equal("Browser", alfa["UserAgentPolicy"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)alfa["UserAgentExceptionReason"]));
        Assert.StartsWith("2026-12-01 10:00:00", (string)alfa["LastRunAt"]!);
        Assert.StartsWith("2026-12-01 10:00:00", (string)alfa["LastSuccessAt"]!);
        Assert.Equal("Success", alfa["LastRunStatus"]);
        Assert.Equal(10L, alfa["LastRunFound"]);
        Assert.Equal(4L, alfa["LastRunEligible"]);
        Assert.Equal(2L, alfa["LastRunNew"]);
        Assert.Null(alfa["LastRunError"]);
        Assert.Equal(0L, alfa["ConsecutiveFailures"]);
        Assert.Equal(1L, alfa["IsBuiltIn"]);
        Assert.Null(alfa["LicenseName"]);
        Assert.NotNull(alfa["CreatedAt"]);
        Assert.NotNull(alfa["UpdatedAt"]);

        // Fonte con errore, UE, P2, disabilitata.
        var ue = Row(c, DataSourceKind.Bando, "Bando UE");
        Assert.Equal("Europe", ue["Region"]);
        Assert.Equal("EU", ue["Regione"]);
        Assert.Equal(0L, ue["IsEnabled"]);
        Assert.Equal(10080L, ue["IntervalMinutes"]);
        Assert.Equal("Error", ue["LastRunStatus"]);
        Assert.Equal("HTTP 404", ue["LastRunError"]);
        Assert.Null(ue["LastSuccessAt"]);
        Assert.StartsWith("2026-12-02 11:00:00", (string)ue["LastRunAt"]!);
        Assert.Equal(1L, ue["ConsecutiveFailures"]);

        // Mai eseguita, internazionale, P3.
        var intl = Row(c, DataSourceKind.Bando, "Intl Mai Eseguita");
        Assert.Equal("International", intl["Region"]);
        Assert.Equal(10080L, intl["IntervalMinutes"]);
        Assert.Equal("Never", intl["LastRunStatus"]);
        Assert.Null(intl["LastRunAt"]);
        Assert.Null(intl["LastSuccessAt"]);
        Assert.Equal(0L, intl["ConsecutiveFailures"]);
        Assert.Equal(0L, intl["IsOfficial"]);

        // Regione nulla = Italy.
        var omonimaBando = Row(c, DataSourceKind.Bando, "Omonima");
        Assert.Equal(9004L, omonimaBando["Id"]);
        Assert.Equal("Italy", omonimaBando["Region"]);
        Assert.Null(omonimaBando["Regione"]);
        Assert.Equal(1440L, omonimaBando["IntervalMinutes"]);
    }

    [Fact]
    public async Task Sources_are_mapped_field_by_field_with_ids_after_the_max_bando_id()
    {
        await SeedPreviousSchemaAsync();
        await MigrateToLatestAsync();
        using var c = Open();

        var omonima = Row(c, DataSourceKind.Casting, "Omonima");
        Assert.Equal(9005L, omonima["Id"]); // MAX(BandoSources.Id)=9004 + ROW_NUMBER ordinato per Id
        Assert.Equal("legacy-casting", omonima["ConnectorType"]);
        Assert.Equal("Italy", omonima["Region"]);
        Assert.Null(omonima["BaseUrl"]);
        Assert.Equal(1L, omonima["IsEnabled"]);
        Assert.StartsWith("2026-12-02 08:00:00", (string)omonima["LastRunAt"]!);
        Assert.StartsWith("2026-12-02 08:00:00", (string)omonima["LastSuccessAt"]!);
        Assert.Equal("Success", omonima["LastRunStatus"]);
        Assert.Equal(0L, omonima["ConsecutiveFailures"]);
        Assert.Null(omonima["Category"]);
        Assert.Null(omonima["Regione"]);
        Assert.Equal(0L, omonima["IsOfficial"]);
        Assert.Equal(100L, omonima["Priority"]);
        Assert.Equal(0L, omonima["LastRunFound"]);
        Assert.Equal(0L, omonima["LastRunEligible"]);
        Assert.Equal(0L, omonima["LastRunNew"]);
        Assert.Equal("Interval", omonima["ScheduleMode"]);
        Assert.Equal(360L, omonima["IntervalMinutes"]);
        Assert.Equal("ReportOnly", omonima["RobotsPolicy"]);
        Assert.Equal("Browser", omonima["UserAgentPolicy"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)omonima["UserAgentExceptionReason"]));
        Assert.Equal(0L, omonima["IsBuiltIn"]); // il seeder lo imposta a true per gli scraper registrati

        var err = Row(c, DataSourceKind.Casting, "Casting In Errore");
        Assert.Equal(9006L, err["Id"]);
        Assert.Equal("Europe", err["Region"]);
        Assert.Equal("https://casting-err.example.invalid/", err["BaseUrl"]);
        Assert.Equal(0L, err["IsEnabled"]);
        Assert.Equal("Error", err["LastRunStatus"]);
        Assert.Equal(3L, err["ConsecutiveFailures"]);
        Assert.Null(err["LastRunAt"]);
        Assert.Null(err["LastSuccessAt"]);

        var mai = Row(c, DataSourceKind.Casting, "Casting Mai Eseguito");
        Assert.Equal(9007L, mai["Id"]);
        Assert.Equal("International", mai["Region"]);
        Assert.Equal("Never", mai["LastRunStatus"]);

        // ErrorCount>0 prevale su LastScrapedAt valorizzato (design §2.4).
        var misto = Row(c, DataSourceKind.Casting, "Casting Errore Dopo Successo");
        Assert.Equal(9008L, misto["Id"]);
        Assert.Equal("Error", misto["LastRunStatus"]);
        Assert.Equal(2L, misto["ConsecutiveFailures"]);
        Assert.StartsWith("2026-12-04 07:00:00", (string)misto["LastSuccessAt"]!);
    }

    [Fact]
    public async Task Homonymous_Source_and_BandoSource_coexist_as_distinct_rows()
    {
        await SeedPreviousSchemaAsync();
        await MigrateToLatestAsync();
        using var c = Open();

        var rows = Query(c, "SELECT \"Id\",\"Kind\",\"ConnectorType\" FROM \"DataSources\" WHERE \"Name\"='Omonima' ORDER BY \"Kind\"");
        Assert.Equal(2, rows.Count);
        Assert.Equal("Bando", rows[0]["Kind"]);
        Assert.Equal(9004L, rows[0]["Id"]);
        Assert.Equal("Casting", rows[1]["Kind"]);
        Assert.Equal(9005L, rows[1]["Id"]);
    }

    [Fact]
    public async Task Legacy_policies_and_frequencies_apply_to_every_migrated_row()
    {
        await SeedPreviousSchemaAsync();
        await MigrateToLatestAsync();
        using var c = Open();

        foreach (var row in Query(c, "SELECT * FROM \"DataSources\""))
        {
            Assert.Equal("ReportOnly", row["RobotsPolicy"]);
            Assert.Equal("Browser", row["UserAgentPolicy"]);
            Assert.False(string.IsNullOrWhiteSpace((string?)row["UserAgentExceptionReason"]));
            Assert.Equal("Interval", row["ScheduleMode"]);
        }

        // P1 = 1440, P2/P3 = 10080 (bandi); casting = 360.
        var freq = Query(c, "SELECT \"Category\", \"IntervalMinutes\" FROM \"DataSources\" WHERE \"Kind\"='Bando'")
            .GroupBy(r => ((string)r["Category"]!)[..2], r => (long)r["IntervalMinutes"]!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Distinct().ToList(), StringComparer.Ordinal);
        Assert.Equal([1440L], freq["P1"]);
        Assert.Equal([10080L], freq["P2"]);
        Assert.Equal([10080L], freq["P3"]);
        Assert.All(Query(c, "SELECT \"IntervalMinutes\" FROM \"DataSources\" WHERE \"Kind\"='Casting'"),
            r => Assert.Equal(360L, r["IntervalMinutes"]));
    }

    [Fact]
    public async Task Bandi_DataSourceId_is_backfilled_by_name_of_Bando_kind_sources_only()
    {
        await SeedPreviousSchemaAsync();
        await MigrateToLatestAsync();
        using var c = Open();

        var byTitle = Query(c, "SELECT \"Title\",\"DataSourceId\",\"Destinatario\",\"ExternalId\",\"FetchedAt\",\"VerificationStatus\",\"VerifiedAt\" FROM \"Bandi\"")
            .ToDictionary(r => (string)r["Title"]!);

        Assert.Equal(9001L, byTitle["B1"]["DataSourceId"]);
        Assert.Equal(9002L, byTitle["B2"]["DataSourceId"]);
        // Omonima: deve puntare alla fonte Bando (9004), non a quella Casting (9005).
        Assert.Equal(9004L, byTitle["B3"]["DataSourceId"]);
        Assert.Null(byTitle["B4"]["DataSourceId"]); // fonte non piu' presente
        Assert.Equal(9001L, byTitle["B5"]["DataSourceId"]);

        // Nessun backfill dei nuovi campi di provenienza (decisione Q1: Destinatario resta null).
        Assert.All(byTitle.Values, r =>
        {
            Assert.Null(r["Destinatario"]);
            Assert.Null(r["ExternalId"]);
            Assert.Null(r["FetchedAt"]);
            Assert.Null(r["VerificationStatus"]);
            Assert.Null(r["VerifiedAt"]);
        });
    }

    [Fact]
    public async Task Bandi_content_is_untouched()
    {
        await SeedPreviousSchemaAsync();
        await MigrateToLatestAsync();
        using var c = Open();
        var row = Query(c, "SELECT * FROM \"Bandi\" WHERE \"Title\"='B3'").Single();
        Assert.Equal("Omonima", row["SourceName"]); // SourceName resta denormalizzato
        Assert.Equal("h3", row["ContentHash"]);
        Assert.Equal("https://a/3", row["SourceUrl"]);
    }

    [Fact]
    public async Task Migrated_rows_materialize_through_the_EF_model()
    {
        await SeedPreviousSchemaAsync();
        await MigrateToLatestAsync();

        await using var db = NewContext();
        var sources = await db.DataSources.AsNoTracking().OrderBy(s => s.Id).ToListAsync();
        Assert.Equal(8, sources.Count);

        var alfa = sources.Single(s => s.Name == "Teatro Alfa");
        Assert.Equal(DataSourceKind.Bando, alfa.Kind);
        Assert.Equal(ScheduleMode.Interval, alfa.ScheduleMode);
        Assert.Equal(RobotsPolicy.ReportOnly, alfa.RobotsPolicy);
        Assert.Equal(UserAgentPolicy.Browser, alfa.UserAgentPolicy);
        Assert.Equal(RunStatus.Success, alfa.LastRunStatus);
        Assert.Equal(SourceRegion.Italy, alfa.Region);
        Assert.Equal(new DateTime(2026, 12, 1, 10, 0, 0), alfa.LastRunAt!.Value.Date + alfa.LastRunAt.Value.TimeOfDay);
        Assert.Equal(SourceRegion.Europe, sources.Single(s => s.Name == "Bando UE").Region);
        Assert.Equal(RunStatus.Error, sources.Single(s => s.Name == "Bando UE").LastRunStatus);
        Assert.Equal(RunStatus.Never, sources.Single(s => s.Name == "Intl Mai Eseguita").LastRunStatus);

        var bando = await db.Bandi.AsNoTracking().SingleAsync(b => b.Title == "B3");
        Assert.Equal(9004, bando.DataSourceId);
    }

    [Fact]
    public async Task New_DataSource_inserted_after_migration_gets_a_fresh_id_and_respects_unique_kind_name()
    {
        await SeedPreviousSchemaAsync();
        await MigrateToLatestAsync();

        await using (var db = NewContext())
        {
            var fresh = DataSource.Create("Nuova Fonte", DataSourceKind.Lead, "anac-bulk-cig", scheduleMode: ScheduleMode.Manual);
            db.DataSources.Add(fresh);
            await db.SaveChangesAsync();
            Assert.True(fresh.Id > 9008, $"Id {fresh.Id} collide con quelli migrati");
        }

        // (Kind, Name) unico: stessa coppia rifiutata...
        await using (var db = NewContext())
        {
            db.DataSources.Add(DataSource.CreateBando("Teatro Alfa", "P1 - X", "https://x.example.invalid/", 1));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        // ...mentre stesso nome con Kind diverso e' ammesso (omonimi cross-tabella).
        await using (var db = NewContext())
        {
            db.DataSources.Add(DataSource.Create("Teatro Alfa", DataSourceKind.Lead, "anac-bulk-cig", scheduleMode: ScheduleMode.Manual));
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Deleting_a_DataSource_sets_Bandi_DataSourceId_to_null_and_cascades_runs()
    {
        await SeedPreviousSchemaAsync();
        await MigrateToLatestAsync();

        using (var c = Open())
        {
            Exec(c, "PRAGMA foreign_keys = ON");
            Exec(c, "INSERT INTO \"DataSourceRuns\" (\"DataSourceId\",\"StartedAt\",\"Trigger\",\"Status\",\"Found\",\"Eligible\",\"New\",\"Merged\",\"Skipped\") VALUES (9001,'2026-12-01 10:00:00','Manual','Success',1,1,1,0,0)");
            Exec(c, "DELETE FROM \"DataSources\" WHERE \"Id\" = 9001");
            Assert.Equal(0, Count(c, "DataSourceRuns"));
            Assert.All(Query(c, "SELECT \"DataSourceId\" FROM \"Bandi\" WHERE \"Title\" IN ('B1','B5')"),
                r => Assert.Null(r["DataSourceId"]));
        }
    }

    [Fact]
    public async Task Unique_index_on_DataSourceId_ExternalId_ignores_null_external_ids()
    {
        await SeedPreviousSchemaAsync();
        await MigrateToLatestAsync();
        using var c = Open();

        // Piu' bandi con ExternalId NULL sulla stessa fonte (B1 e B5): gia' ammessi dal filtro dell'indice.
        Exec(c, "UPDATE \"Bandi\" SET \"ExternalId\"='X-1' WHERE \"Title\"='B1'");
        var ex = Assert.Throws<SqliteException>(() =>
            Exec(c, "UPDATE \"Bandi\" SET \"ExternalId\"='X-1' WHERE \"Title\"='B5'"));
        Assert.Contains("UNIQUE", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Migration_on_empty_legacy_tables_creates_no_rows_and_does_not_fail()
    {
        await using (var db = NewContext())
            await db.GetService<IMigrator>().MigrateAsync(PreviousMigration);
        using (var c = Open())
        {
            Exec(c, "DELETE FROM \"Bandi\"");
            Exec(c, "DELETE FROM \"BandoSources\"");
            Exec(c, "DELETE FROM \"Sources\"");
        }

        await MigrateToLatestAsync();

        using var c2 = Open();
        Assert.Equal(0, Count(c2, "DataSources"));
    }

    [Fact]
    public async Task Full_migration_chain_from_scratch_applies_on_sqlite_and_migrates_seeded_bando_sources()
    {
        await MigrateToLatestAsync();

        await using var db = NewContext();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        var bandoSources = await db.DataSources.AsNoTracking().Where(s => s.Kind == DataSourceKind.Bando).ToListAsync();
        Assert.NotEmpty(bandoSources); // le migrazioni storiche seedano BandoSources
        Assert.All(bandoSources, s =>
        {
            Assert.Equal("legacy-bando", s.ConnectorType);
            Assert.Equal(ScheduleMode.Interval, s.ScheduleMode);
            Assert.Equal(s.Category!.Contains("P1") ? 1440 : 10080, s.IntervalMinutes);
        });
        // Nessun duplicato di (Kind, Name) tra le righe seedate.
        Assert.Equal(bandoSources.Count, bandoSources.Select(s => s.Name).Distinct().Count());
    }
}
