using CastingRadar.Domain.Entities;

namespace CastingRadar.Application.Interfaces;

public interface ICallRicorrenteRepository
{
    Task<IReadOnlyList<CallRicorrente>> ListAsync(CancellationToken ct = default);
    Task<CallRicorrente?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<CallRicorrente?> GetByNameAsync(string name, CancellationToken ct = default);
    /// <summary>Call collegata a una fonte PageMonitor (la prima per Id).</summary>
    Task<CallRicorrente?> GetByDataSourceIdAsync(int dataSourceId, CancellationToken ct = default);
    Task AddAsync(CallRicorrente call, CancellationToken ct = default);
    /// <summary>Inserisce se manca il nome; conflitto sull'indice unico (altro processo) ignorato. true = inserita.</summary>
    Task<bool> TryAddAsync(CallRicorrente call, CancellationToken ct = default);
    Task UpdateAsync(CallRicorrente call, CancellationToken ct = default);
    /// <summary>Id delle call la cui fonte collegata ha eventi PageChange non rivisti.</summary>
    Task<IReadOnlySet<int>> GetIdsWithUnreviewedChangeAsync(CancellationToken ct = default);
    /// <summary>DataSourceId che hanno almeno un PageChangeEvent non rivisto.</summary>
    Task<IReadOnlySet<int>> GetDataSourceIdsWithUnreviewedChangesAsync(CancellationToken ct = default);
}
