using CastingRadar.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastingRadar.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(CastingRadarDbContext))]
    [Migration("20260706120000_FixEuInternationalBandoUrls")]
    public partial class FixEuInternationalBandoUrls : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE ""BandoSources"" SET ""BaseUrl"" = 'https://performeurope.eu/open-call' WHERE ""Id"" = 112;
UPDATE ""BandoSources"" SET ""BaseUrl"" = 'https://on-the-move.org/news' WHERE ""Id"" = 113;
UPDATE ""BandoSources"" SET ""BaseUrl"" = 'https://culture.ec.europa.eu/culture-moves-europe' WHERE ""Id"" = 115;
UPDATE ""BandoSources"" SET ""BaseUrl"" = 'https://www.ispa.org/networking/opening_search.asp' WHERE ""Id"" = 116;
UPDATE ""BandoSources"" SET ""BaseUrl"" = 'https://www.iti-worldwide.org/news/' WHERE ""Id"" = 117;
UPDATE ""BandoSources"" SET ""BaseUrl"" = 'https://www.eacea.ec.europa.eu/calls-proposals_en' WHERE ""Id"" = 118;
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE ""BandoSources"" SET ""BaseUrl"" = 'https://performeurope.eu/' WHERE ""Id"" = 112;
UPDATE ""BandoSources"" SET ""BaseUrl"" = 'https://on-the-move.org/' WHERE ""Id"" = 113;
UPDATE ""BandoSources"" SET ""BaseUrl"" = 'https://www.culturemoveseurope.eu/' WHERE ""Id"" = 115;
UPDATE ""BandoSources"" SET ""BaseUrl"" = 'https://www.ispa.org/' WHERE ""Id"" = 116;
UPDATE ""BandoSources"" SET ""BaseUrl"" = 'https://www.iti-worldwide.org/' WHERE ""Id"" = 117;
UPDATE ""BandoSources"" SET ""BaseUrl"" = 'https://www.eacea.ec.europa.eu/' WHERE ""Id"" = 118;
");
        }
    }
}
