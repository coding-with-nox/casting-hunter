using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CastingRadar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSearchTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SearchTags",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Scope = table.Column<string>(type: "text", nullable: false),
                    Mode = table.Column<string>(type: "text", nullable: false),
                    Term = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    OwnerId = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SearchTags", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SearchTags_Scope_Mode_Term_OwnerId",
                table: "SearchTags",
                columns: new[] { "Scope", "Mode", "Term", "OwnerId" },
                unique: true);

            // Le esclusioni parola dei bandi diventano tag Scope=Bandi, Mode=Exclude (OwnerId null).
            // Il vecchio match era a sottostringa: la parola senza '*' finale riceve '*' (prefisso), cosi' "volon" copre "volontari".
            // La tabella BandoKeywordExclusions resta (non piu' letta) per permettere il rollback.
            migrationBuilder.Sql(@"
INSERT INTO ""SearchTags"" (""Scope"", ""Mode"", ""Term"", ""CreatedAt"", ""OwnerId"")
SELECT 'Bandi', 'Exclude', t.""Term"", MIN(t.""CreatedAt""), NULL
FROM (
    SELECT CASE WHEN lower(trim(""Word"")) LIKE '%*' THEN lower(trim(""Word"")) ELSE lower(trim(""Word"")) || '*' END AS ""Term"",
           ""CreatedAt""
    FROM ""BandoKeywordExclusions""
    WHERE length(trim(""Word"")) > 0 AND trim(""Word"") <> '*'
) t
WHERE length(t.""Term"") <= 60
GROUP BY t.""Term"";");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SearchTags");
        }
    }
}
