using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Interfaces;

/// <summary>Accesso unificato a DataSources (tutti i Kind). I repository legacy filtrano per Kind.</summary>
public interface IDataSourceRepository
{
    Task<IReadOnlyList<DataSource>> ListAsync(DataSourceKind? kind = null, bool? enabled = null, CancellationToken ct = default);
    Task<DataSource?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<DataSource?> GetByNameAsync(DataSourceKind kind, string name, CancellationToken ct = default);
    Task<bool> ExistsAsync(DataSourceKind kind, string name, CancellationToken ct = default);
    Task AddAsync(DataSource source, CancellationToken ct = default);
    /// <summary>Inserisce se manca (Kind, Name); un conflitto sull'indice unico (altro processo) e' ignorato. Per il seeder.</summary>
    Task<bool> TryAddAsync(DataSource source, CancellationToken ct = default);
    Task UpdateAsync(DataSource source, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);

    /// <summary>Fonti abilitate pronte: richiesta manuale pendente, oppure (non Manual) con NextRunAt &lt;= now. Ordinate per Priority. Esclude quelle con lease valido.</summary>
    Task<IReadOnlyList<DataSource>> GetDueAsync(DateTime now, TimeSpan leaseTimeout, CancellationToken ct = default);
    /// <summary>Fonti abilitate Interval/Cron senza NextRunAt (prima schedulazione).</summary>
    Task<IReadOnlyList<DataSource>> GetUnscheduledAsync(CancellationToken ct = default);
    /// <summary>UPDATE condizionato (portabile SQLite/Postgres). true = lease ottenuto.</summary>
    Task<bool> TryAcquireLeaseAsync(int id, string owner, DateTime now, TimeSpan leaseTimeout, CancellationToken ct = default);
    Task ReleaseLeaseAsync(int id, CancellationToken ct = default);

    /// <summary>Eventi PageChange non rivisti per fonte (solo fonti con almeno un evento).</summary>
    Task<IReadOnlyDictionary<int, int>> CountPendingPageChangesAsync(CancellationToken ct = default);
    /// <summary>DataSourceId -> CallRicorrente.Id per le call collegate a una fonte.</summary>
    Task<IReadOnlyDictionary<int, int>> GetCallRicorrenteIdsAsync(CancellationToken ct = default);
}

public interface IDataSourceRunRepository
{
    /// <summary>Persiste il run e valorizza l'Id.</summary>
    Task AddAsync(DataSourceRun run, CancellationToken ct = default);
    Task UpdateAsync(DataSourceRun run, CancellationToken ct = default);
    Task<IReadOnlyList<DataSourceRun>> ListAsync(int dataSourceId, int take = 20, CancellationToken ct = default);
    /// <summary>Mantiene solo gli ultimi <paramref name="keep"/> run della fonte.</summary>
    Task PurgeAsync(int dataSourceId, int keep = 50, CancellationToken ct = default);
}

public sealed record PageChangeEventView(PageChangeEvent Event, string SourceName);

public interface IPageChangeEventRepository
{
    Task AddAsync(PageChangeEvent evt, CancellationToken ct = default);
    Task<PageChangeEvent?> GetByIdAsync(int id, CancellationToken ct = default);
    Task UpdateAsync(PageChangeEvent evt, CancellationToken ct = default);
    /// <summary>reviewed: null = tutti, false = solo da rivedere, true = solo rivisti. dataSourceId null = globale.</summary>
    Task<IReadOnlyList<PageChangeEventView>> ListAsync(int? dataSourceId = null, bool? reviewed = null, int take = 100, CancellationToken ct = default);
    Task<string?> GetSourceNameAsync(int dataSourceId, CancellationToken ct = default);
}
