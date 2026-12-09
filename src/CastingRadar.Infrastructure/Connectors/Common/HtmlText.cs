using System.Net;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;

namespace CastingRadar.Infrastructure.Connectors.Common;

/// <summary>HTML -> testo per i connettori (Application non ha AngleSharp).</summary>
public static partial class HtmlText
{
    /// <summary>Testo visibile: rimuove script/style/noscript/template, spazi collassati.</summary>
    public static string ToPlainText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;
        var doc = new HtmlParser().ParseDocument(html);
        foreach (var el in doc.QuerySelectorAll("script,style,noscript,template").ToList()) el.Remove();
        var text = (doc.Body ?? doc.DocumentElement)?.TextContent ?? string.Empty;
        return Collapse(text);
    }

    /// <summary>Decodifica entita' HTML (es. "&amp;#8217;" , "&amp;amp;") e collassa gli spazi.</summary>
    public static string Decode(string? text) =>
        string.IsNullOrEmpty(text) ? string.Empty : Collapse(WebUtility.HtmlDecode(text));

    public static string Collapse(string? text) =>
        string.IsNullOrEmpty(text) ? string.Empty : Whitespace().Replace(text, " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
