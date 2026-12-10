using System.Net;
using System.Text.RegularExpressions;

namespace CastingRadar.Domain.Text;

/// <summary>
/// Pulizia testo scrapato: toglie HTML residuo, placeholder template (mustache/Jinja), blocchi CSS e JS evidenti.
/// Solo regex (il Domain non ha AngleSharp). Idempotente. Testo senza segnali di markup resta invariato.
/// </summary>
public static partial class TextSanitizer
{
    private const int TimeoutMs = 1000;

    private static readonly char[] TriggerChars = ['<', '{', '}', '&', ';', '\uFFFD'];

    /// <summary>True se il testo contiene segnali di markup/template/css/js/binario (evita riscritture inutili).</summary>
    public static bool NeedsCleaning(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        if (text.AsSpan().IndexOfAny(TriggerChars) >= 0) return true;
        if (text.StartsWith("%PDF-", StringComparison.Ordinal)) return true;
        foreach (var ch in text)
            if (IsControl(ch)) return true;
        return text.Contains("/*", StringComparison.Ordinal)
            || text.Contains("function", StringComparison.Ordinal)
            || text.Contains("document.", StringComparison.Ordinal)
            || text.Contains("window.", StringComparison.Ordinal);
    }

    private static bool IsControl(char c) => c < ' ' && c is not ('\t' or '\n' or '\r');

    public static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        if (!NeedsCleaning(text)) return text;
        try
        {
            if (text.StartsWith("%PDF-", StringComparison.Ordinal)) return string.Empty;
            var bad = 0;
            foreach (var ch in text) if (IsControl(ch) || ch == '\uFFFD') bad++;
            if (bad > 0)
            {
                if (bad * 20 > text.Length) return string.Empty; // prevalentemente binario (>5%)
                text = new string(text.Where(ch => !IsControl(ch) && ch != '\uFFFD').ToArray());
            }

            var s = WebUtility.HtmlDecode(text);
            // doppia codifica (&amp;lt;div&amp;gt;)
            if (s.Contains("&lt;", StringComparison.OrdinalIgnoreCase) || s.Contains("&#", StringComparison.Ordinal))
                s = WebUtility.HtmlDecode(s);

            s = s.Replace("<![CDATA[", " ", StringComparison.OrdinalIgnoreCase).Replace("]]>", " ");
            s = HtmlComment().Replace(s, " ");
            s = BlockComment().Replace(s, " ");
            s = NonContentBlock().Replace(s, " ");
            s = Template().Replace(s, " ");
            s = RemoveJsonObjects(s);
            s = Tag().Replace(s, " ");
            s = UnterminatedTagTail().Replace(s, " ");
            s = UnterminatedTemplateTail().Replace(s, " ");
            s = CssBlock().Replace(s, " ");
            s = JsFunction().Replace(s, " ");
            s = JsStatement().Replace(s, " ");
            s = StrayBraces().Replace(s, " ");

            return string.Join(' ', DropCodeTokens(Whitespace().Split(s).Where(t => t.Length > 0).ToArray()));
        }
        catch (RegexMatchTimeoutException)
        {
            return Whitespace().Replace(text, " ").Trim();
        }
    }

    private static IEnumerable<string> DropCodeTokens(string[] tokens)
    {
        var code = tokens.Select(IsCodeToken).ToArray();
        // propagazione ai vicini: token con almeno un simbolo accanto a codice, e frammenti brevissimi tra due blocchi di codice
        var weak = tokens.Select(t => !IsCodeToken(t) && (t.IndexOfAny(['(', ')', '=', '[', ']', '"']) >= 0 || t is "var" or "let" or "const" or "return" or "function" or "else" or "new" or "this")).ToArray();
        bool Mark(int i, bool prev, bool next)
        {
            if (code[i]) return false;
            if ((weak[i] && (prev || next))
                || (((prev && next && tokens[i].Length <= 2) || ((prev || next) && tokens[i].Length == 1)) && tokens[i].All(char.IsLetterOrDigit)))
            {
                code[i] = true;
                return true;
            }
            return false;
        }
        // due passate lineari (avanti e indietro) propagano la catena; poche ripetizioni bastano
        for (var round = 0; round < 3; round++)
        {
            var changed = false;
            for (var i = 0; i < tokens.Length; i++)
                changed |= Mark(i, i > 0 && code[i - 1], i < tokens.Length - 1 && code[i + 1]);
            for (var i = tokens.Length - 1; i >= 0; i--)
                changed |= Mark(i, i > 0 && code[i - 1], i < tokens.Length - 1 && code[i + 1]);
            if (!changed) break;
        }
        for (var i = 0; i < tokens.Length; i++)
            if (!code[i]) yield return tokens[i];
    }

    private static readonly char[] CodeSymbols = [';', '{', '}', '(', ')', '=', '&', '|', '[', ']', '"', '<', '>'];

    /// <summary>Euristica per token (testo di script/style gia' appiattito): densita' di simboli o parole chiave JS.</summary>
    private static bool IsCodeToken(string t)
    {
        if (t.Contains("://", StringComparison.Ordinal) || t.StartsWith("www.", StringComparison.OrdinalIgnoreCase) || t.Contains('@'))
            return false;
        var syms = 0;
        var letters = 0;
        foreach (var ch in t)
        {
            if (Array.IndexOf(CodeSymbols, ch) >= 0) syms++;
            else if (char.IsLetterOrDigit(ch)) letters++;
        }
        if (letters == 0) return t.Contains("=>", StringComparison.Ordinal) || t.IndexOfAny([';', '{', '}', '(', ')', '[', ']', '|', '"']) >= 0; // solo simboli di codice
        if (syms >= 3) return true;
        if (JsMember().IsMatch(t)) return true;
        return syms >= 1 && JsKeyword().IsMatch(t);
    }

    /// <summary>Rimuove oggetti JSON <c>{"chiave": ...}</c> (anche annidati o troncati a fine testo).</summary>
    private static string RemoveJsonObjects(string s)
    {
        if (!s.Contains('{')) return s;
        var sb = new System.Text.StringBuilder(s.Length);
        var i = 0;
        while (i < s.Length)
        {
            if (s[i] == '{' && StartsJsonObject(s, i))
            {
                i = SkipJsonObject(s, i);
                sb.Append(' ');
                continue;
            }
            sb.Append(s[i++]);
        }
        return sb.ToString();
    }

    private static bool StartsJsonObject(string s, int i)
    {
        var j = i + 1;
        while (j < s.Length && char.IsWhiteSpace(s[j])) j++;
        if (j >= s.Length || s[j] != '"') return false;
        var k = s.IndexOf('"', j + 1);
        if (k < 0) return false;
        k++;
        while (k < s.Length && char.IsWhiteSpace(s[k])) k++;
        return k < s.Length && s[k] == ':';
    }

    private static int SkipJsonObject(string s, int i)
    {
        var depth = 0;
        var inStr = false;
        for (; i < s.Length; i++)
        {
            var c = s[i];
            if (inStr)
            {
                if (c == '\\') i++;
                else if (c == '"') inStr = false;
            }
            else if (c == '"') inStr = true;
            else if (c == '{') depth++;
            else if (c == '}' && --depth == 0) return i + 1;
        }
        return s.Length; // troncato
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline, TimeoutMs)]
    private static partial Regex BlockComment();

    // residui di CSS svuotato: "} - } } - } }" (graffe isolate con eventuali separatori)
    [GeneratedRegex(@"[{}](?:\s*[-\u2013;|]?\s*[{}])*", RegexOptions.None, TimeoutMs)]
    private static partial Regex StrayBraces();

    // chiamate/assegnazioni su membro tipiche di JS: a.forEach( / el.innerHTML= / x.on('click'
    [GeneratedRegex(@"^[A-Za-z_$][\w$]*(?:\.[A-Za-z_$][\w$]*)+[(=]|\.(?:innerHTML|className|textContent|onerror|onclick)\b", RegexOptions.None, TimeoutMs)]
    private static partial Regex JsMember();

    [GeneratedRegex(@"\bfunction\b|\bvar\b|\blet\b|\bconst\b|\breturn\b|\bprototype\b|=>", RegexOptions.None, TimeoutMs)]
    private static partial Regex JsKeyword();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline, TimeoutMs)]
    private static partial Regex HtmlComment();

    [GeneratedRegex(@"<(script|style|noscript|template|svg)\b[^>]*>.*?</\1\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase, TimeoutMs)]
    private static partial Regex NonContentBlock();

    // {{ ... }} / {{#x}} / {{/x}} / {% ... %} / {# ... #}
    [GeneratedRegex(@"\{\{.*?\}\}|\{%.*?%\}|\{#.*?#\}", RegexOptions.Singleline, TimeoutMs)]
    private static partial Regex Template();

    // Il carattere dopo '<' deve essere lettera, '/' o '!': "<3" e "a < b" restano.
    [GeneratedRegex(@"</?[A-Za-z!][^<>]*>", RegexOptions.None, TimeoutMs)]
    private static partial Regex Tag();

    [GeneratedRegex(@"(?<![\w)\]])</?[A-Za-z!][^<>]*$", RegexOptions.None, TimeoutMs)]
    private static partial Regex UnterminatedTagTail();

    [GeneratedRegex(@"\{\{.*$|\{%.*$", RegexOptions.Singleline, TimeoutMs)]
    private static partial Regex UnterminatedTemplateTail();

    // selettore { prop: val; } oppure @media/@font-face { ... }
    [GeneratedRegex(@"(?:@[\w-]+[^{};]*|[*.#]?[\w-]+(?:\s*[,>+~]\s*[*.#]?[\w-]+)*(?::{1,2}[\w-]+)?)\s*\{(?=[^{}]*[\w-]\s*:\s*[^{}]*)[^{}]*\}", RegexOptions.None, TimeoutMs)]
    private static partial Regex CssBlock();

    [GeneratedRegex(@"\bfunction\s*\w*\s*\([^)]*\)\s*\{[^{}]*\}", RegexOptions.Singleline, TimeoutMs)]
    private static partial Regex JsFunction();

    [GeneratedRegex(@"\b(?:var|let|const)\s+[\w$]+\s*=[^;]*;|\b(?:document|window|console)\.\w+[^;]*;", RegexOptions.None, TimeoutMs)]
    private static partial Regex JsStatement();

    [GeneratedRegex(@"\s+", RegexOptions.None, TimeoutMs)]
    private static partial Regex Whitespace();
}
