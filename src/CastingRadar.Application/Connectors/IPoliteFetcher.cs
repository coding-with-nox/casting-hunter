namespace CastingRadar.Application.Connectors;

/// <summary>
/// Unico accesso alla rete per i connettori. Impone robots.txt, rate limit per host, User-Agent,
/// limiti di dimensione/redirect e blocco di destinazioni private. Mai disattivare la validazione TLS:
/// un errore TLS diventa <see cref="ConnectorException"/>(Tls), non ritentato.
/// </summary>
public interface IPoliteFetcher
{
    Task<FetchResponse> GetAsync(Uri url, FetchOptions? options = null, CancellationToken ct = default);
    /// <summary>POST json/multipart o richieste con header particolari.</summary>
    Task<FetchResponse> SendAsync(HttpRequestMessage request, FetchOptions? options = null, CancellationToken ct = default);
    /// <summary>Lettura in streaming (ResponseHeadersRead). Il chiamante dispone lo stream.</summary>
    Task<Stream> OpenReadAsync(Uri url, FetchOptions? options = null, CancellationToken ct = default);
    /// <summary>Scarica in un file temporaneo con tetto di byte; restituisce il percorso (il chiamante lo cancella).</summary>
    Task<string> DownloadToTempFileAsync(Uri url, long maxBytes, CancellationToken ct = default);
}

/// <summary>Opzioni per singola richiesta. Tutte facoltative.</summary>
public sealed record FetchOptions
{
    public string? Accept { get; init; }
    /// <summary>Header aggiuntivi (non User-Agent: lo decide la policy della fonte).</summary>
    public IReadOnlyDictionary<string, string>? Headers { get; init; }
    /// <summary>Tetto alla dimensione della risposta (default del fetcher se null).</summary>
    public long? MaxResponseBytes { get; init; }
    /// <summary>GET condizionale (valori ETag / Last-Modified precedenti).</summary>
    public string? IfNoneMatch { get; init; }
    public string? IfModifiedSince { get; init; }
}

/// <summary>Risposta bufferizzata. Header con nomi case-insensitive. 304 = Body null.</summary>
public sealed record FetchResponse(int StatusCode, string? Body, IReadOnlyDictionary<string, string> Headers)
{
    public bool IsSuccess => StatusCode is >= 200 and < 300;
    public bool IsNotModified => StatusCode == 304;

    public string? GetHeader(string name) =>
        Headers.TryGetValue(name, out var v) ? v
        : Headers.FirstOrDefault(h => string.Equals(h.Key, name, StringComparison.OrdinalIgnoreCase)).Value;
}
