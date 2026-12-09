using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;

namespace CastingRadar.Application.Connectors.Runtime;

/// <summary>
/// Persiste i rilievi PageChange: il baseline aggiorna solo il controllo, un cambio crea un PageChangeEvent.
/// Aggiorna anche LastCheckedAt/LastChangeDetectedAt della CallRicorrente collegata alla fonte.
/// </summary>
public sealed class PageChangeStore(IPageChangeEventRepository events, ICallRicorrenteRepository calls)
{
    /// <summary>true = evento creato.</summary>
    public async Task<bool> StoreAsync(DataSource source, PageChange change, DateTime now, CancellationToken ct)
    {
        var created = false;
        var changed = !change.IsBaseline && change.PreviousHash != change.NewHash;
        if (changed)
        {
            await events.AddAsync(
                PageChangeEvent.Create(source.Id, change.Url, change.PreviousHash, change.NewHash, now, change.Title), ct);
            created = true;
        }

        var call = await calls.GetByDataSourceIdAsync(source.Id, ct);
        if (call is not null)
        {
            call.RecordCheck(now, changed);
            await calls.UpdateAsync(call, ct);
        }
        return created;
    }
}
