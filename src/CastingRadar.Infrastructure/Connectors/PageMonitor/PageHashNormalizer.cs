using System.Security.Cryptography;
using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using CastingRadar.Application.Connectors;
using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.PageMonitor;

public sealed record NormalizedPage(string Text, string? Title, string Hash);

/// <summary>
/// HTML -> testo visibile stabile -> SHA-256. Rimuove script/style/noscript/template/iframe/svg, i banner cookie
/// piu' comuni e i selettori configurati; i nodi di testo sono uniti da uno spazio, quindi la sola
/// riformattazione dell'HTML (indentazione, a capo) non cambia l'hash.
/// </summary>
public static class PageHashNormalizer
{
    private static readonly string[] NoiseSelectors =
    [
        "script", "style", "noscript", "template", "iframe", "svg",
        "[id*='cookie' i]", "[class*='cookie' i]", "[id*='consent' i]", "[class*='consent' i]",
    ];

    public static NormalizedPage Normalize(string html, PageMonitorOptions options)
    {
        var doc = new HtmlParser().ParseDocument(html);
        var title = string.IsNullOrWhiteSpace(doc.Title) ? null : HtmlText.Decode(doc.Title);

        foreach (var sel in NoiseSelectors.Concat(options.IgnoreSelectors ?? []))
            foreach (var el in QueryAll(doc, sel).ToList()) el.Remove();

        IElement? root;
        if (string.IsNullOrWhiteSpace(options.Selector))
            root = doc.Body ?? doc.DocumentElement;
        else
        {
            root = QueryFirst(doc, options.Selector);
            if (root is null)
                throw new ConnectorException(ConnectorFailureKind.Parse,
                    $"Selettore '{options.Selector}' non trovato nella pagina");
        }

        var parts = root?.Descendants().OfType<IText>()
            .Select(t => HtmlText.Collapse(t.Data))
            .Where(t => t.Length > 0) ?? [];
        var text = string.Join(' ', parts)
            .Replace("​", "").Replace("﻿", "")
            .Normalize(NormalizationForm.FormC);
        return new NormalizedPage(text, title, Sha256(text));
    }

    public static string Sha256(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    public static void ValidateSelector(string option, string selector)
    {
        if (string.IsNullOrWhiteSpace(selector))
            throw new ConnectorException(ConnectorFailureKind.Config, $"Opzione '{option}': selettore vuoto");
        try { new HtmlParser().ParseDocument("<html><body></body></html>").QuerySelector(selector); }
        catch (DomException ex)
        {
            throw new ConnectorException(ConnectorFailureKind.Config, $"Opzione '{option}': selettore CSS non valido ({selector})", ex);
        }
    }

    private static IEnumerable<IElement> QueryAll(IDocument doc, string selector)
    {
        try { return doc.QuerySelectorAll(selector); }
        catch (DomException ex) { throw InvalidSelector(selector, ex); }
    }

    private static IElement? QueryFirst(IDocument doc, string selector)
    {
        try { return doc.QuerySelector(selector); }
        catch (DomException ex) { throw InvalidSelector(selector, ex); }
    }

    private static ConnectorException InvalidSelector(string selector, Exception ex) =>
        new(ConnectorFailureKind.Config, $"Selettore CSS non valido ({selector})", ex);
}
