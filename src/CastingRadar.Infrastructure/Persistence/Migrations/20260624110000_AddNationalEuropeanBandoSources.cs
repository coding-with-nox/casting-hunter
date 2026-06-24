using CastingRadar.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastingRadar.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(CastingRadarDbContext))]
    [Migration("20260624110000_AddNationalEuropeanBandoSources")]
    public partial class AddNationalEuropeanBandoSources : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Bandi nazionali italiani
            migrationBuilder.Sql(@"
INSERT INTO ""BandoSources"" (""Id"", ""Name"", ""Category"", ""BaseUrl"", ""Priority"", ""IsOfficial"", ""IsEnabled"", ""Regione"", ""LastRunFound"", ""LastRunEligible"", ""LastRunNew"")
VALUES
(105, 'SIAE - Per Chi Crea',                    'P1 - Fonti nazionali',                     'https://www.siae.it/it/perchicrea/',                                                    2,  true,  true, null,              0, 0, 0),
(106, 'Regione Toscana - Spettacolo dal Vivo',  'P1 - Bandi regionali',                     'https://www.regione.toscana.it/bandi',                                                  20, true,  true, 'Toscana',         0, 0, 0),
(107, 'Regione Lazio - Bandi Cultura',          'P1 - Bandi regionali',                     'https://progetti.regione.lazio.it/bandi-cultura/',                                      20, true,  true, 'Lazio',           0, 0, 0),
(108, 'Regione Lombardia - Cultura',            'P1 - Bandi regionali',                     'https://www.bandi.regione.lombardia.it/servizi/servizio/bandi/cultura/attivita-culturali-spettacolo', 20, true, true, 'Lombardia', 0, 0, 0),
(109, 'Regione Emilia-Romagna - Cultura',       'P1 - Bandi regionali',                     'https://www.regione.emilia-romagna.it/cultura/bandi',                                   20, true,  true, 'Emilia-Romagna',  0, 0, 0),
(110, 'Fondazione Cariplo - Bandi Cultura',     'P3 - Associazioni e organismi curati',     'https://www.fondazionecariplo.it/contributi/bandi/',                                    20, false, true, 'Lombardia',       0, 0, 0),
(111, 'Fondazione con il Sud',                  'P3 - Associazioni e organismi curati',     'https://www.fondazioneconilsud.it/bando/',                                              20, false, true, 'Sud',             0, 0, 0)
ON CONFLICT (""Id"") DO NOTHING;
");

            // Bandi europei e internazionali
            migrationBuilder.Sql(@"
INSERT INTO ""BandoSources"" (""Id"", ""Name"", ""Category"", ""BaseUrl"", ""Priority"", ""IsOfficial"", ""IsEnabled"", ""Regione"", ""LastRunFound"", ""LastRunEligible"", ""LastRunNew"")
VALUES
(112, 'Perform Europe',                         'P3 - Associazioni e organismi curati',     'https://performeurope.eu/',                                                             20, false, true, 'EU',              0, 0, 0),
(113, 'On the Move - Cultura',                  'P3 - Associazioni e organismi curati',     'https://on-the-move.org/',                                                             20, false, true, 'EU',              0, 0, 0),
(114, 'European Theatre Convention',            'P3 - Associazioni e organismi curati',     'https://www.europeantheatre.eu/page/activities/announcements-calls-grants',             20, false, true, 'EU',              0, 0, 0),
(115, 'Culture Moves Europe',                   'P3 - Associazioni e organismi curati',     'https://www.culturemoveseurope.eu/',                                                    20, false, true, 'EU',              0, 0, 0),
(116, 'ISPA - Performing Arts',                 'P3 - Associazioni e organismi curati',     'https://www.ispa.org/',                                                                20, false, true, 'International',   0, 0, 0),
(117, 'ITI - International Theatre Institute',  'P3 - Associazioni e organismi curati',     'https://www.iti-worldwide.org/',                                                       20, false, true, 'International',   0, 0, 0),
(118, 'EACEA - Education Audiovisual Culture',  'P3 - Associazioni e organismi curati',     'https://www.eacea.ec.europa.eu/',                                                      20, false, true, 'EU',              0, 0, 0)
ON CONFLICT (""Id"") DO NOTHING;
");

            // Nuovi siti casting internazionali (Sources, auto-ID)
            migrationBuilder.Sql(@"
INSERT INTO ""Sources"" (""Name"", ""Region"", ""Url"", ""IsEnabled"", ""ErrorCount"")
VALUES
('StarNow',          'International', 'https://www.starnow.com/',              true, 0),
('Spotlight',        'International', 'https://www.spotlight.com/',            true, 0),
('Casting Networks', 'International', 'https://www.castingnetworks.com/',      true, 0),
('Actors Access',    'International', 'https://actorsaccess.com/',             true, 0)
ON CONFLICT (""Name"") DO NOTHING;
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DELETE FROM ""BandoSources"" WHERE ""Id"" BETWEEN 105 AND 118;");
            migrationBuilder.Sql(@"DELETE FROM ""Sources"" WHERE ""Name"" IN ('StarNow','Spotlight','Casting Networks','Actors Access');");
        }
    }
}
