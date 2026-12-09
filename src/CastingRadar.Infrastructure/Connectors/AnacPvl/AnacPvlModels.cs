using System.Globalization;
using System.Text.Json;
using CastingRadar.Application.Connectors;
using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.AnacPvl;

/// <summary>Stazione appaltante (SEZ. A). Il CF puo' essere assente.</summary>
internal sealed record PvlSoggetto(string? CodiceFiscale, string Denominazione);

/// <summary>Lotto/oggetto (SEZ. C). Tutti i campi opzionali: lo schema eForms e' variabile.</summary>
internal sealed record PvlLotto(
    string? Cig, string? Descrizione, string? CpvLabel, decimal? Valore,
    string? LuogoNuts, string? LuogoIstat, string? DocumentiLink, DateTime? Termine);

/// <summary>Avviso PVL normalizzato (nessun valore inventato: assente = null).</summary>
internal sealed record PvlNotice(
    string IdAvviso, string? Tipologia, string? CodiceScheda, string? Tipo,
    DateTime? Pubblicazione, DateTime? Scadenza,
    string? Titolo, string? Descrizione, string? Procedura, string? DocumentiLink, string? TedLink,
    IReadOnlyList<PvlSoggetto> Committenti, IReadOnlyList<PvlLotto> Lotti);

internal sealed record PvlPage(
    int? Count, string? LastPaginationToken, int RawCount,
    IReadOnlyList<PvlNotice> Notices, int Unrecognized, int Hidden);

/// <summary>
/// Parser difensivo della risposta di <c>avvisi-full-text-search</c> (API non documentata, schema variabile).
/// JSON non valido o forma di pagina inattesa = ConnectorException(Parse). Un singolo avviso non riconosciuto
/// non fa fallire la pagina: viene contato in <see cref="PvlPage.Unrecognized"/> (rilevamento deriva).
/// </summary>
internal static class AnacPvlParser
{
    public static PvlPage ParsePage(string? body)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(body ?? string.Empty);
        }
        catch (JsonException ex)
        {
            throw new ConnectorException(ConnectorFailureKind.Parse, "ANAC PVL: JSON non valido", ex);
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
                throw new ConnectorException(ConnectorFailureKind.Parse, "ANAC PVL: schema non riconosciuto (manca 'content')");

            int? count = root.TryGetProperty("count", out var c) && c.ValueKind == JsonValueKind.Number
                ? (int)Math.Min(int.MaxValue, c.GetDouble())
                : null;
            var lastToken = Str(root, "lastPaginationToken");

            var notices = new List<PvlNotice>();
            int unrecognized = 0, hidden = 0, raw = 0;
            foreach (var el in content.EnumerateArray())
            {
                raw++;
                if (el.ValueKind == JsonValueKind.Object && el.TryGetProperty("oscurato", out var o) && o.ValueKind == JsonValueKind.True)
                {
                    hidden++;
                    continue;
                }
                var n = ParseNotice(el);
                if (n is null) unrecognized++;
                else notices.Add(n);
            }
            return new PvlPage(count, lastToken, raw, notices, unrecognized, hidden);
        }
    }

    internal static PvlNotice? ParseNotice(JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        var id = Str(el, "idAvviso");
        if (string.IsNullOrWhiteSpace(id)) return null;
        if (!el.TryGetProperty("templates", out var templates) || templates.ValueKind != JsonValueKind.Array) return null;

        var template = PickTemplate(templates);
        if (template is not { } t) return null;

        string? titolo = null, descrizione = null, tedLink = null;
        if (t.TryGetProperty("metadata", out var md) && md.ValueKind == JsonValueKind.Object)
        {
            titolo = Clean(Str(md, "titolo"));
            descrizione = Clean(Str(md, "descrizione"));
            tedLink = AbsoluteUrl(Str(md, "link_eform_ted"));
        }

        var committenti = new List<PvlSoggetto>();
        var lotti = new List<PvlLotto>();
        string? procedura = null, docLink = null;

        if (t.TryGetProperty("sections", out var sections) && sections.ValueKind == JsonValueKind.Array)
        {
            foreach (var s in sections.EnumerateArray())
            {
                if (s.ValueKind != JsonValueKind.Object) continue;
                if (s.TryGetProperty("fields", out var f) && f.ValueKind == JsonValueKind.Object)
                {
                    ReadCommittenti(f, committenti);
                    procedura ??= Clean(Str(f, "tipo_procedura_aggiudicazione"));
                    docLink ??= AbsoluteUrl(Str(f, "documenti_di_gara_link"));
                }
                if (s.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
                    foreach (var it in items.EnumerateArray())
                        if (it.ValueKind == JsonValueKind.Object) lotti.Add(ParseLotto(it));
            }
        }

        // Senza alcun testo descrittivo l'avviso non e' utilizzabile: schema diverso dall'atteso.
        if (titolo is null && descrizione is null && lotti.All(l => l.Descrizione is null)) return null;

        return new PvlNotice(
            id, Str(el, "tipologia"), Str(el, "codiceScheda"), Str(el, "tipo"),
            Date(Str(el, "dataPubblicazione")), Date(Str(el, "dataScadenza")),
            titolo, descrizione, procedura, docLink ?? lotti.Select(l => l.DocumentiLink).FirstOrDefault(l => l is not null),
            tedLink, committenti, lotti);
    }

    private static JsonElement? PickTemplate(JsonElement templates)
    {
        JsonElement? first = null;
        foreach (var w in templates.EnumerateArray())
        {
            if (w.ValueKind != JsonValueKind.Object || !w.TryGetProperty("template", out var t) || t.ValueKind != JsonValueKind.Object)
                continue;
            first ??= t;
            if (string.Equals(Str(w, "lingua"), "it", StringComparison.OrdinalIgnoreCase)) return t;
        }
        return first;
    }

    private static void ReadCommittenti(JsonElement fields, List<PvlSoggetto> into)
    {
        if (fields.TryGetProperty("soggetti_sa", out var sa) && sa.ValueKind == JsonValueKind.Array)
        {
            foreach (var s in sa.EnumerateArray())
            {
                if (s.ValueKind != JsonValueKind.Object) continue;
                var den = Clean(Str(s, "denominazione_amministrazione"));
                if (den is not null) into.Add(new PvlSoggetto(Clean(Str(s, "codice_fiscale")), den));
            }
        }
        else if (Clean(Str(fields, "denominazione_sa")) is { } den)
        {
            // Variante di template piu' vecchia osservata nel front-end ANAC.
            into.Add(new PvlSoggetto(Clean(Str(fields, "codice_fiscale_sa")) ?? Clean(Str(fields, "codice_fiscale")), den));
        }
    }

    private static PvlLotto ParseLotto(JsonElement it)
    {
        var termine = Date(Str(it, "termine_ricezione")) ?? Date(Str(it, "termine_invito"));
        return new PvlLotto(
            Clean(Str(it, "cig")), Clean(Str(it, "descrizione")), Clean(Str(it, "cpv")),
            Num(it, "valore_complessivo_stimato") ?? Num(it, "valore_affidamento"),
            Clean(Str(it, "luogo_nuts")), Clean(Str(it, "luogo_istat")),
            AbsoluteUrl(Str(it, "documenti_di_gara_link")), termine);
    }

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;

    private static decimal? Num(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d) ? d : null;

    /// <summary>Decodifica le entita' HTML (i testi ANAC contengono "&amp;#8217;") e collassa gli spazi; vuoto = null.</summary>
    private static string? Clean(string? s)
    {
        var d = HtmlText.Decode(s);
        return d.Length == 0 ? null : d;
    }

    private static string? AbsoluteUrl(string? s) =>
        Uri.TryCreate(s?.Trim(), UriKind.Absolute, out var u) && u.Scheme is "http" or "https" ? u.ToString() : null;

    private static DateTime? Date(string? s) =>
        !string.IsNullOrWhiteSpace(s)
        && DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d)
            ? d.UtcDateTime
            : null;
}
