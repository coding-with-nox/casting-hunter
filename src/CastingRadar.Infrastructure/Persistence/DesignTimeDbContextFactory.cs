using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CastingRadar.Infrastructure.Persistence;

/// <summary>
/// Solo per gli strumenti EF (dotnet ef migrations add): genera sempre contro Postgres con una connection
/// string fittizia, senza avviare l'host (che applicherebbe le migrazioni). Mai usata a runtime.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<CastingRadarDbContext>
{
    public CastingRadarDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CastingRadarDbContext>()
            .UseNpgsql("Host=design-time.invalid;Database=castingradar;Username=design;Password=design")
            .Options;
        return new CastingRadarDbContext(options);
    }
}
