using System.Net;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using CastingRadar.Domain.Text;

namespace CastingRadar.Infrastructure.Connectors.Common;

/// <summary>HTML -> testo per i connettori (Application non ha AngleSharp).</summary>
public static partial class HtmlText
{
    private const string BlockSelector =
        "p,div,h1,h2,h3,h4,h5,h6,li,ul,ol,dl,dt,dd,tr,td,th,table,thead,tbody,tfoot,section,article,aside,header,footer,nav,main," +
        "blockquote,pre,figure,figcaption,form,fieldset,address,hr,br,details,summary";

    /// <summary>Testo visibile: rimuove script/style/noscript/template, spazi collassati.</summary>
    public static string ToPlainText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;
        var doc = new HtmlParser().ParseDocument(html);
        foreach (var el in doc.QuerySelectorAll("script,style,noscript,template").ToList()) el.Remove();
        // TextContent non separa gli elementi di blocco adiacenti ("</p><p>" -> "ab"): inserisco uno spazio attorno.
        foreach (var el in doc.QuerySelectorAll(BlockSelector).ToList())
        {
            el.Before(doc.CreateTextNode(" "));
            el.After(doc.CreateTextNode(" "));
        }
        var text = (doc.Body ?? doc.DocumentElement)?.TextContent ?? string.Empty;
        return Collapse(text);
    }

    /// <summary>Decodifica entita' HTML (es. "&amp;#8217;" , "&amp;amp;") e collassa gli spazi.</summary>
    public static string Decode(string? text) =>
        string.IsNullOrEmpty(text) ? string.Empty : Collapse(WebUtility.HtmlDecode(text));

    /// <summary>Selettore dei nodi non testuali rimossi dal DOM prima della lettura di TextContent (i link <c>a</c> restano).</summary>
    public const string NonContentSelector =
        "script,style,noscript,template,svg,img,picture,video,audio,iframe,object,embed,canvas,link,meta";

    /// <summary>Rimuove dal documento i nodi non testuali (script, style, immagini, media...).</summary>
    public static void StripNonContent(IDocument doc)
    {
        foreach (var el in doc.QuerySelectorAll(NonContentSelector).ToList()) el.Remove();
    }

    /// <summary>Sanifica testo gia' estratto: toglie markup, template, CSS/JS residui e collassa gli spazi.</summary>
    public static string Clean(string? text) => TextSanitizer.Clean(text);

    public static string Collapse(string? text) =>
        string.IsNullOrEmpty(text) ? string.Empty : Whitespace().Replace(text, " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
