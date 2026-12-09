using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CastingRadar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDataSources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DataSourceId",
                table: "Bandi",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Destinatario",
                table: "Bandi",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalId",
                table: "Bandi",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FetchedAt",
                table: "Bandi",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerificationStatus",
                table: "Bandi",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VerifiedAt",
                table: "Bandi",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DataSources",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    ConnectorType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    BaseUrl = table.Column<string>(type: "text", nullable: true),
                    Region = table.Column<string>(type: "text", nullable: false),
                    Regione = table.Column<string>(type: "text", nullable: true),
                    Category = table.Column<string>(type: "text", nullable: true),
                    Priority = table.Column<int>(type: "integer", nullable: false),
                    IsOfficial = table.Column<bool>(type: "boolean", nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    ScheduleMode = table.Column<string>(type: "text", nullable: false),
                    IntervalMinutes = table.Column<int>(type: "integer", nullable: true),
                    CronExpression = table.Column<string>(type: "text", nullable: true),
                    NextRunAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ManualRunRequestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LicenseName = table.Column<string>(type: "text", nullable: true),
                    LicenseUrl = table.Column<string>(type: "text", nullable: true),
                    LicenseNotes = table.Column<string>(type: "text", nullable: true),
                    RobotsPolicy = table.Column<string>(type: "text", nullable: false),
                    RobotsExceptionReason = table.Column<string>(type: "text", nullable: true),
                    UserAgentPolicy = table.Column<string>(type: "text", nullable: false),
                    UserAgentExceptionReason = table.Column<string>(type: "text", nullable: true),
                    MinDelayMs = table.Column<int>(type: "integer", nullable: true),
                    OptionsJson = table.Column<string>(type: "text", nullable: true),
                    StateJson = table.Column<string>(type: "text", nullable: true),
                    LastRunAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastSuccessAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastRunStatus = table.Column<string>(type: "text", nullable: false),
                    LastRunTrigger = table.Column<string>(type: "text", nullable: true),
                    LastRunFound = table.Column<int>(type: "integer", nullable: false),
                    LastRunEligible = table.Column<int>(type: "integer", nullable: false),
                    LastRunNew = table.Column<int>(type: "integer", nullable: false),
                    LastRunDurationMs = table.Column<int>(type: "integer", nullable: true),
                    LastRunError = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ConsecutiveFailures = table.Column<int>(type: "integer", nullable: false),
                    RunningSince = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RunningBy = table.Column<string>(type: "text", nullable: true),
                    IsBuiltIn = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataSources", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CallRicorrenti",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Category = table.Column<string>(type: "text", nullable: false),
                    ApertureText = table.Column<string>(type: "text", nullable: false),
                    ApertureFromMonth = table.Column<int>(type: "integer", nullable: true),
                    ApertureToMonth = table.Column<int>(type: "integer", nullable: true),
                    Recurrence = table.Column<string>(type: "text", nullable: false),
                    IsEstimate = table.Column<bool>(type: "boolean", nullable: false),
                    Url = table.Column<string>(type: "text", nullable: true),
                    TargetProject = table.Column<string>(type: "text", nullable: false),
                    TargetNote = table.Column<string>(type: "text", nullable: true),
                    DataSourceId = table.Column<int>(type: "integer", nullable: true),
                    LastCheckedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastChangeDetectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Reliability = table.Column<string>(type: "text", nullable: false),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    Origin = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CallRicorrenti", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CallRicorrenti_DataSources_DataSourceId",
                        column: x => x.DataSourceId,
                        principalTable: "DataSources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "DataSourceRuns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DataSourceId = table.Column<int>(type: "integer", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FinishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Trigger = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    Found = table.Column<int>(type: "integer", nullable: false),
                    Eligible = table.Column<int>(type: "integer", nullable: false),
                    New = table.Column<int>(type: "integer", nullable: false),
                    Merged = table.Column<int>(type: "integer", nullable: false),
                    Skipped = table.Column<int>(type: "integer", nullable: false),
                    Error = table.Column<string>(type: "text", nullable: true),
                    DurationMs = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataSourceRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DataSourceRuns_DataSources_DataSourceId",
                        column: x => x.DataSourceId,
                        principalTable: "DataSources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PageChangeEvents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DataSourceId = table.Column<int>(type: "integer", nullable: false),
                    Url = table.Column<string>(type: "text", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: true),
                    PreviousHash = table.Column<string>(type: "text", nullable: true),
                    NewHash = table.Column<string>(type: "text", nullable: false),
                    DetectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReviewedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PageChangeEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PageChangeEvents_DataSources_DataSourceId",
                        column: x => x.DataSourceId,
                        principalTable: "DataSources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Bandi_DataSourceId_ExternalId",
                table: "Bandi",
                columns: new[] { "DataSourceId", "ExternalId" },
                unique: true,
                filter: "\"ExternalId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CallRicorrenti_DataSourceId",
                table: "CallRicorrenti",
                column: "DataSourceId");

            migrationBuilder.CreateIndex(
                name: "IX_CallRicorrenti_Name",
                table: "CallRicorrenti",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DataSourceRuns_DataSourceId_StartedAt",
                table: "DataSourceRuns",
                columns: new[] { "DataSourceId", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DataSources_Kind_Name",
                table: "DataSources",
                columns: new[] { "Kind", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DataSources_NextRunAt",
                table: "DataSources",
                column: "NextRunAt");

            migrationBuilder.CreateIndex(
                name: "IX_PageChangeEvents_DataSourceId_ReviewedAt",
                table: "PageChangeEvents",
                columns: new[] { "DataSourceId", "ReviewedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_Bandi_DataSources_DataSourceId",
                table: "Bandi",
                column: "DataSourceId",
                principalTable: "DataSources",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // ---- Migrazione dati (design §2.3/§2.4): SQL portabile SQLite/Postgres, nessuna perdita ----
            // 1) BandoSources -> DataSources, Id preservati.
            migrationBuilder.Sql(@"
INSERT INTO ""DataSources"" (""Id"", ""Name"", ""Kind"", ""ConnectorType"", ""BaseUrl"", ""Region"", ""Regione"", ""Category"",
    ""Priority"", ""IsOfficial"", ""IsEnabled"", ""ScheduleMode"", ""IntervalMinutes"", ""RobotsPolicy"", ""UserAgentPolicy"",
    ""UserAgentExceptionReason"", ""LastRunAt"", ""LastSuccessAt"", ""LastRunStatus"", ""LastRunFound"", ""LastRunEligible"",
    ""LastRunNew"", ""LastRunError"", ""ConsecutiveFailures"", ""IsBuiltIn"", ""CreatedAt"", ""UpdatedAt"")
SELECT ""Id"", ""Name"", 'Bando', 'legacy-bando', ""BaseUrl"",
    CASE ""Regione"" WHEN 'EU' THEN 'Europe' WHEN 'International' THEN 'International' ELSE 'Italy' END,
    ""Regione"", ""Category"", ""Priority"", ""IsOfficial"", ""IsEnabled"", 'Interval',
    CASE WHEN ""Category"" LIKE '%P1%' THEN 1440 ELSE 10080 END,
    'ReportOnly', 'Browser', 'Legacy: UA browser pre-esistente, da riesaminare per fonte',
    ""LastRunAt"",
    CASE WHEN ""LastRunError"" IS NULL THEN ""LastRunAt"" ELSE NULL END,
    CASE WHEN ""LastRunAt"" IS NULL THEN 'Never' WHEN ""LastRunError"" IS NOT NULL THEN 'Error' ELSE 'Success' END,
    ""LastRunFound"", ""LastRunEligible"", ""LastRunNew"", ""LastRunError"",
    CASE WHEN ""LastRunError"" IS NOT NULL THEN 1 ELSE 0 END,
    TRUE, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP
FROM ""BandoSources"";");

            // 2) Sources -> DataSources, Id dopo il massimo di BandoSources (gli Id casting non sono esposti dall'API).
            migrationBuilder.Sql(@"
INSERT INTO ""DataSources"" (""Id"", ""Name"", ""Kind"", ""ConnectorType"", ""BaseUrl"", ""Region"", ""Priority"", ""IsOfficial"",
    ""IsEnabled"", ""ScheduleMode"", ""IntervalMinutes"", ""RobotsPolicy"", ""UserAgentPolicy"", ""UserAgentExceptionReason"",
    ""LastRunAt"", ""LastSuccessAt"", ""LastRunStatus"", ""LastRunFound"", ""LastRunEligible"", ""LastRunNew"",
    ""ConsecutiveFailures"", ""IsBuiltIn"", ""CreatedAt"", ""UpdatedAt"")
SELECT (SELECT COALESCE(MAX(b.""Id""), 0) FROM ""BandoSources"" b) + ROW_NUMBER() OVER (ORDER BY s.""Id""),
    s.""Name"", 'Casting', 'legacy-casting', s.""Url"", s.""Region"", 100, FALSE,
    s.""IsEnabled"", 'Interval', 360, 'ReportOnly', 'Browser', 'Legacy: UA browser pre-esistente, da riesaminare per fonte',
    s.""LastScrapedAt"", s.""LastScrapedAt"",
    CASE WHEN s.""ErrorCount"" > 0 THEN 'Error' WHEN s.""LastScrapedAt"" IS NOT NULL THEN 'Success' ELSE 'Never' END,
    0, 0, 0, s.""ErrorCount"", FALSE, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP
FROM ""Sources"" s;");

            // 3) Postgres: riallinea la sequenza identity dopo gli Id espliciti.
            if (migrationBuilder.ActiveProvider != null && migrationBuilder.ActiveProvider.Contains("Npgsql"))
            {
                migrationBuilder.Sql(@"SELECT setval(pg_get_serial_sequence('""DataSources""', 'Id'),
    COALESCE((SELECT MAX(""Id"") FROM ""DataSources""), 1), (SELECT COUNT(*) > 0 FROM ""DataSources""));");
            }

            // 4) Provenienza dei bandi esistenti. Destinatario resta null (decisione Q1: nessun backfill).
            migrationBuilder.Sql(@"
UPDATE ""Bandi"" SET ""DataSourceId"" =
    (SELECT d.""Id"" FROM ""DataSources"" d WHERE d.""Kind"" = 'Bando' AND d.""Name"" = ""Bandi"".""SourceName"");");

            // 5) Vecchie tabelle conservate (rinominate): le elimina DropLegacySourceTables dopo la validazione.
            migrationBuilder.RenameTable(name: "BandoSources", newName: "BandoSources_legacy");
            migrationBuilder.RenameTable(name: "Sources", newName: "Sources_legacy");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Ripristina i nomi delle tabelle legacy e ricopia lo stato dalle righe Kind=Casting/Bando.
            // Le righe di altri Kind (Lead, PageMonitor) e i dati dei nuovi connettori si perdono.
            migrationBuilder.RenameTable(name: "BandoSources_legacy", newName: "BandoSources");
            migrationBuilder.RenameTable(name: "Sources_legacy", newName: "Sources");

            migrationBuilder.Sql(@"
UPDATE ""BandoSources"" SET
    ""IsEnabled"" = (SELECT d.""IsEnabled"" FROM ""DataSources"" d WHERE d.""Kind"" = 'Bando' AND d.""Name"" = ""BandoSources"".""Name""),
    ""BaseUrl"" = COALESCE((SELECT d.""BaseUrl"" FROM ""DataSources"" d WHERE d.""Kind"" = 'Bando' AND d.""Name"" = ""BandoSources"".""Name""), ""BaseUrl"")
WHERE EXISTS (SELECT 1 FROM ""DataSources"" d WHERE d.""Kind"" = 'Bando' AND d.""Name"" = ""BandoSources"".""Name"");");
            migrationBuilder.Sql(@"
UPDATE ""Sources"" SET
    ""IsEnabled"" = (SELECT d.""IsEnabled"" FROM ""DataSources"" d WHERE d.""Kind"" = 'Casting' AND d.""Name"" = ""Sources"".""Name""),
    ""Url"" = (SELECT d.""BaseUrl"" FROM ""DataSources"" d WHERE d.""Kind"" = 'Casting' AND d.""Name"" = ""Sources"".""Name""),
    ""ErrorCount"" = (SELECT d.""ConsecutiveFailures"" FROM ""DataSources"" d WHERE d.""Kind"" = 'Casting' AND d.""Name"" = ""Sources"".""Name"")
WHERE EXISTS (SELECT 1 FROM ""DataSources"" d WHERE d.""Kind"" = 'Casting' AND d.""Name"" = ""Sources"".""Name"");");

            migrationBuilder.DropForeignKey(
                name: "FK_Bandi_DataSources_DataSourceId",
                table: "Bandi");

            migrationBuilder.DropTable(
                name: "CallRicorrenti");

            migrationBuilder.DropTable(
                name: "DataSourceRuns");

            migrationBuilder.DropTable(
                name: "PageChangeEvents");

            migrationBuilder.DropTable(
                name: "DataSources");

            migrationBuilder.DropIndex(
                name: "IX_Bandi_DataSourceId_ExternalId",
                table: "Bandi");

            migrationBuilder.DropColumn(
                name: "DataSourceId",
                table: "Bandi");

            migrationBuilder.DropColumn(
                name: "Destinatario",
                table: "Bandi");

            migrationBuilder.DropColumn(
                name: "ExternalId",
                table: "Bandi");

            migrationBuilder.DropColumn(
                name: "FetchedAt",
                table: "Bandi");

            migrationBuilder.DropColumn(
                name: "VerificationStatus",
                table: "Bandi");

            migrationBuilder.DropColumn(
                name: "VerifiedAt",
                table: "Bandi");
        }
    }
}
