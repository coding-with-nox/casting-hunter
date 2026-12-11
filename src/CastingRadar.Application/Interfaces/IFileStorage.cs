namespace CastingRadar.Application.Interfaces;

/// <summary>
/// Storage dei file caricati (allegati dei materiali). La chiave e' un GUID generato dal server:
/// il nome originale del file non entra mai nel percorso. Nessuna esecuzione o anteprima lato server.
/// </summary>
public interface IFileStorage
{
    /// <summary>Salva il contenuto e restituisce la nuova chiave (GUID).</summary>
    Task<string> SaveAsync(Stream content, CancellationToken ct = default);

    /// <summary>Apre il file in lettura; null se la chiave non e' valida o il file non esiste.</summary>
    Task<Stream?> OpenReadAsync(string key, CancellationToken ct = default);

    /// <summary>Cancella il file (nessun errore se manca).</summary>
    Task DeleteAsync(string? key, CancellationToken ct = default);
}
