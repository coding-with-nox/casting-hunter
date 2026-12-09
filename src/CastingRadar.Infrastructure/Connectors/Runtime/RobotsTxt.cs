namespace CastingRadar.Infrastructure.Connectors.Runtime;

/// <summary>
/// Parser robots.txt (RFC 9309): gruppi per User-agent, Allow/Disallow con '*' e '$', vince la regola piu' lunga
/// (a parita' Allow), Crawl-delay. Parser proprio: nessuna dipendenza aggiuntiva.
/// </summary>
public sealed class RobotsTxt
{
    public const int MaxBytes = 500 * 1024;

    private sealed record Rule(bool Allow, string Pattern);
    private sealed class Group { public List<string> Agents = []; public List<Rule> Rules = []; public double? CrawlDelay; }

    private readonly List<Group> _groups;

    private RobotsTxt(List<Group> groups) => _groups = groups;

    /// <summary>Nessuna restrizione (robots.txt assente: 4xx).</summary>
    public static RobotsTxt AllowAll { get; } = new([]);

    /// <summary>Divieto totale (robots.txt irraggiungibile: 5xx, timeout).</summary>
    public static RobotsTxt DisallowAll { get; } = new([new Group { Agents = ["*"], Rules = [new Rule(false, "/")] }]);

    public static RobotsTxt Parse(string content)
    {
        if (content.Length > MaxBytes) content = content[..MaxBytes];
        var groups = new List<Group>();
        Group? current = null;
        var lastWasAgent = false;

        foreach (var rawLine in content.Split('\n'))
        {
            var line = rawLine;
            var hash = line.IndexOf('#');
            if (hash >= 0) line = line[..hash];
            line = line.Trim().TrimStart('\uFEFF');
            if (line.Length == 0) continue;
            var colon = line.IndexOf(':');
            if (colon <= 0) continue;
            var field = line[..colon].Trim().ToLowerInvariant();
            var value = line[(colon + 1)..].Trim();

            switch (field)
            {
                case "user-agent":
                    if (!lastWasAgent || current is null)
                    {
                        current = new Group();
                        groups.Add(current);
                    }
                    current.Agents.Add(value.ToLowerInvariant());
                    lastWasAgent = true;
                    continue;
                case "allow":
                case "disallow":
                    // Disallow vuoto = nessuna restrizione: regola ignorata.
                    if (current is not null && value.Length > 0) current.Rules.Add(new Rule(field == "allow", value));
                    break;
                case "crawl-delay":
                    if (current is not null && double.TryParse(value, System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out var d) && d >= 0)
                        current.CrawlDelay = d;
                    break;
            }
            lastWasAgent = false;
        }
        return new RobotsTxt(groups);
    }

    /// <summary>Path + query (es. "/api/x?y=1") per il token di prodotto dato (es. "CastingRadar").</summary>
    public bool IsAllowed(string pathAndQuery, string agentToken)
    {
        var rules = RulesFor(agentToken).ToList();
        if (rules.Count == 0) return true;
        var path = string.IsNullOrEmpty(pathAndQuery) ? "/" : pathAndQuery;

        Rule? best = null;
        foreach (var r in rules)
        {
            if (!Matches(r.Pattern, path)) continue;
            if (best is null || r.Pattern.Length > best.Pattern.Length
                || (r.Pattern.Length == best.Pattern.Length && r.Allow && !best.Allow))
                best = r;
        }
        return best?.Allow ?? true;
    }

    public double? CrawlDelaySeconds(string agentToken) => SelectGroups(agentToken).Select(g => g.CrawlDelay).FirstOrDefault(d => d is not null);

    private IEnumerable<Rule> RulesFor(string agentToken) => SelectGroups(agentToken).SelectMany(g => g.Rules);

    /// <summary>Gruppi dell'agente piu' specifico; se nessuno, quelli "*".</summary>
    private IEnumerable<Group> SelectGroups(string agentToken)
    {
        var token = agentToken.ToLowerInvariant();
        var specific = _groups.Where(g => g.Agents.Any(a => a != "*" && token.Contains(a))).ToList();
        return specific.Count > 0 ? specific : _groups.Where(g => g.Agents.Contains("*")).ToList();
    }

    /// <summary>Prefisso del path con '*' (qualunque sequenza) e '$' finale (ancora).</summary>
    internal static bool Matches(string pattern, string path)
    {
        var anchored = pattern.EndsWith('$');
        if (anchored) pattern = pattern[..^1];
        var regex = "^" + string.Join(".*", pattern.Split('*').Select(System.Text.RegularExpressions.Regex.Escape)) + (anchored ? "$" : "");
        return System.Text.RegularExpressions.Regex.IsMatch(path, regex,
            System.Text.RegularExpressions.RegexOptions.CultureInvariant | System.Text.RegularExpressions.RegexOptions.Singleline,
            TimeSpan.FromMilliseconds(200));
    }
}
