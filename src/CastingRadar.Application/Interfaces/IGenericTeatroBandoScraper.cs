using CastingRadar.Domain.Entities;

namespace CastingRadar.Application.Interfaces;

public interface IGenericTeatroBandoScraper
{
    Task<IEnumerable<ScrapedBandoItem>> ScrapeForSourceAsync(DataSource source, CancellationToken ct = default);
}
