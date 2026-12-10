using CastingRadar.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastingRadar.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Solo dati: disattiva "Teatro Animosi - Carrara", il cui dominio www.teatroanimosi.it non esiste più (DNS).
    /// Nessun sito ufficiale verificato con cui sostituirlo: la fonte resta riattivabile da /fonti.
    /// Tocca la riga solo se ha ancora l'URL originale (non sovrascrive correzioni manuali).
    /// </summary>
    [DbContext(typeof(CastingRadarDbContext))]
    [Migration("20261210140000_DisableDeadTeatroAnimosi")]
    public partial class DisableDeadTeatroAnimosi : Migration
    {
        private const string Where = @"WHERE ""Name"" = 'Teatro Animosi - Carrara' AND ""BaseUrl"" = 'https://www.teatroanimosi.it/'";

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE ""DataSources"" SET ""IsEnabled"" = FALSE,
    ""Notes"" = COALESCE(""Notes"" || ' | ', '') || 'Disattivata il 2026-12-10: dominio inesistente (DNS), sito ufficiale da verificare.'
" + Where + ";");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"UPDATE ""DataSources"" SET ""IsEnabled"" = TRUE " + Where + ";");
        }
    }
}
