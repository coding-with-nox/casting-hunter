using CastingRadar.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastingRadar.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(CastingRadarDbContext))]
    [Migration("20260624100000_AddInternationalBandoSources")]
    public partial class AddInternationalBandoSources : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
INSERT INTO ""BandoSources"" (""Id"", ""Name"", ""Category"", ""BaseUrl"", ""Priority"", ""IsOfficial"", ""IsEnabled"", ""Regione"", ""LastRunFound"", ""LastRunEligible"", ""LastRunNew"")
VALUES
(101, 'Creative Europe MEDIA',  'P3 - Associazioni e organismi curati', 'https://culture.ec.europa.eu/calls',                   20, false, true, 'International', 0, 0, 0),
(102, 'ResArtis',               'P3 - Associazioni e organismi curati', 'https://resartis.org/opportunities/',                  20, false, true, 'International', 0, 0, 0),
(103, 'IETM',                   'P3 - Associazioni e organismi curati', 'https://www.ietm.org/en/opportunities',                20, false, true, 'International', 0, 0, 0),
(104, 'Eurimages',              'P3 - Associazioni e organismi curati', 'https://www.coe.int/en/web/eurimages/calls-for-proposals', 20, false, true, 'International', 0, 0, 0)
ON CONFLICT (""Id"") DO NOTHING;
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DELETE FROM ""BandoSources"" WHERE ""Id"" IN (101, 102, 103, 104);");
        }
    }
}
