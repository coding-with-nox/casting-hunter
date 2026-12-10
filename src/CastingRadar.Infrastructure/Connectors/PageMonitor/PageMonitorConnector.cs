using System.Runtime.CompilerServices;
using System.Text.Json;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Infrastructure.Connectors.PageMonitor;

/// <summary>Checkpoint (DataSource.StateJson) di una fonte PageMonitor.</summary>
public sealed record PageMonitorState(string Hash, string? ETag, string? LastModified, string? Fingerprint)
{
    public static PageMonitorState? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var s = JsonSerializer.Deserialize<PageMonitorState>(json, ConnectorOptionsJson.Options);
            return s is { Hash.Length: > 0 } ? s : null;
        }
        catch (JsonException) { return null; }
    }

    public string ToJson() => JsonSerializer.Serialize(this, ConnectorOptionsJson.Options);
}

/// <summary>
/// WP10: una DataSource per URL. Scarica la pagina, normalizza (testo visibile, ignoreSelectors), calcola
/// SHA-256 e lo confronta con StateJson. Primo rilievo = PageChange(IsBaseline) senza evento; cambio = PageChange.
/// Nessun item se la pagina e' invariata (o 304). Un cambio non significa "bando aperto": e' un segnale da verificare.
/// </summary>
public sealed class PageMonitorConnector : IDataSourceConnector
{
    public const string Type = "page-monitor";

    public string ConnectorType => Type;
    public DataSourceKind Kind => DataSourceKind.PageMonitor;
    public ConnectorOutputs Outputs => ConnectorOutputs.PageChange;
    public IReadOnlyList<DataSourceSeed> Seeds => CallRicorrenteSeedData.MonitorSeeds;

    public void ValidateOptions(string? optionsJson) =>
        ConnectorOptionsJson.Parse<PageMonitorOptions>(optionsJson).Validate();

    public async IAsyncEnumerable<ConnectorItem> FetchAsync(
        ConnectorContext ctx, [EnumeratorCancellation] CancellationToken ct)
    {
        if (!Uri.TryCreate(ctx.Source.BaseUrl, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https"))
            throw new ConnectorException(ConnectorFailureKind.Config, "BaseUrl assente o non valido (http/https assoluto)");

        var options = ctx.GetOptions<PageMonitorOptions>();
        options.Validate();
        var fingerprint = options.Fingerprint();

        // Cambio di selettori/ignoreSelectors: l'hash non e' piu' confrontabile, si riparte da una baseline.
        var state = PageMonitorState.Parse(ctx.StateJson);
        if (state is not null && state.Fingerprint != fingerprint) state = null;

        var fetchOptions = state is null ? null : new FetchOptions
        {
            IfNoneMatch = state.ETag, IfModifiedSince = state.LastModified,
        };
        var response = await ctx.Http.GetAsync(uri, fetchOptions, ct);

        if (response.IsNotModified && state is not null)
        {
            ctx.Logger.LogDebug("PageMonitor {Url}: 304 Not Modified", uri);
            yield break;
        }
        if (!response.IsSuccess)
            throw new ConnectorException(ConnectorFailureKind.Http, $"HTTP {response.StatusCode}");
        if (string.IsNullOrWhiteSpace(response.Body))
            throw new ConnectorException(ConnectorFailureKind.Parse, "Risposta vuota");

        var page = PageHashNormalizer.Normalize(response.Body, options);
        if (page.Text.Length < options.EffectiveMinTextLength)
            throw new ConnectorException(ConnectorFailureKind.Parse,
                $"Testo della pagina troppo corto ({page.Text.Length} < {options.EffectiveMinTextLength}): " +
                "possibile pagina renderizzata via JavaScript, non monitorabile");

        var url = uri.ToString();
        if (state is null)
            yield return new PageChange(url, null, page.Hash, page.Title, IsBaseline: true);
        else if (!string.Equals(state.Hash, page.Hash, StringComparison.Ordinal))
            yield return new PageChange(url, state.Hash, page.Hash, page.Title, IsBaseline: false);

        yield return new ConnectorCheckpoint(new PageMonitorState(
            page.Hash, response.GetHeader("ETag"), response.GetHeader("Last-Modified"), fingerprint).ToJson());
    }
}
