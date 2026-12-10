using System.Globalization;
using System.Text;

namespace CastingRadar.Application.Crm;

/// <summary>Evento iCalendar minimale (VEVENT). Date sempre in UTC.</summary>
public record IcsEvent(
    string Uid, string Summary, DateTime StartUtc, DateTime? EndUtc, bool AllDay, string? Location, string? Description,
    bool Cancelled = false, bool IsRecurring = false);

/// <summary>Parser e writer .ics scritti a mano (RFC 5545, sottoinsieme sufficiente per date e repliche): niente dipendenze.</summary>
public static class Ics
{
    // -- Scrittura -------------------------------------------------------------

    public static string Write(IEnumerable<IcsEvent> events, string calendarName, DateTime? nowUtc = null)
    {
        var stamp = Fmt(nowUtc ?? DateTime.UtcNow);
        var sb = new StringBuilder();
        Line(sb, "BEGIN:VCALENDAR");
        Line(sb, "VERSION:2.0");
        Line(sb, "PRODID:-//CastingRadar//CRM//IT");
        Line(sb, "CALSCALE:GREGORIAN");
        Line(sb, "METHOD:PUBLISH");
        Line(sb, "X-WR-CALNAME:" + Escape(calendarName));
        foreach (var e in events)
        {
            Line(sb, "BEGIN:VEVENT");
            Line(sb, "UID:" + e.Uid);
            Line(sb, "DTSTAMP:" + stamp);
            if (e.AllDay)
            {
                Line(sb, "DTSTART;VALUE=DATE:" + e.StartUtc.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
                if (e.EndUtc is { } ed)
                    Line(sb, "DTEND;VALUE=DATE:" + ed.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
            }
            else
            {
                Line(sb, "DTSTART:" + Fmt(e.StartUtc));
                if (e.EndUtc is { } end) Line(sb, "DTEND:" + Fmt(end));
            }
            Line(sb, "SUMMARY:" + Escape(e.Summary));
            if (!string.IsNullOrWhiteSpace(e.Location)) Line(sb, "LOCATION:" + Escape(e.Location));
            if (!string.IsNullOrWhiteSpace(e.Description)) Line(sb, "DESCRIPTION:" + Escape(e.Description));
            if (e.Cancelled) Line(sb, "STATUS:CANCELLED");
            Line(sb, "END:VEVENT");
        }
        Line(sb, "END:VCALENDAR");
        return sb.ToString();
    }

    private static string Fmt(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    public static string Escape(string s) =>
        s.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r\n", "\\n").Replace("\n", "\\n").Replace("\r", "\\n");

    /// <summary>Scrive una riga ripiegata a 75 ottetti (continuazione con uno spazio), terminata da CRLF.</summary>
    private static void Line(StringBuilder sb, string line)
    {
        var bytes = 0;
        foreach (var rune in line.EnumerateRunes())
        {
            var len = rune.Utf8SequenceLength;
            if (bytes + len > 75)
            {
                sb.Append("\r\n ");
                bytes = 1;
            }
            sb.Append(rune.ToString());
            bytes += len;
        }
        sb.Append("\r\n");
    }

    // -- Lettura ---------------------------------------------------------------

    /// <summary>
    /// Legge i VEVENT. Gli eventi senza UID o senza DTSTART vengono scartati (contati in <paramref name="skipped"/>).
    /// Le date "floating" (senza Z e senza TZID) sono interpretate nel fuso <paramref name="defaultTz"/>.
    /// </summary>
    public static List<IcsEvent> Parse(string text, TimeZoneInfo defaultTz, out int skipped)
    {
        skipped = 0;
        var result = new List<IcsEvent>();
        var lines = Unfold(text);
        List<(string Name, Dictionary<string, string> Params, string Value)>? current = null;
        foreach (var raw in lines)
        {
            var upper = raw.Trim();
            if (upper.Equals("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase)) { current = []; continue; }
            if (upper.Equals("END:VEVENT", StringComparison.OrdinalIgnoreCase))
            {
                if (current is not null)
                {
                    var ev = Build(current, defaultTz);
                    if (ev is null) skipped++; else result.Add(ev);
                }
                current = null;
                continue;
            }
            if (current is null) continue;
            var prop = ParseLine(raw);
            if (prop is not null) current.Add(prop.Value);
        }
        return result;
    }

    private static IEnumerable<string> Unfold(string text)
    {
        var sb = new StringBuilder();
        foreach (var l in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            if (l.Length > 0 && (l[0] == ' ' || l[0] == '\t')) { sb.Append(l, 1, l.Length - 1); continue; }
            if (sb.Length > 0) yield return sb.ToString();
            sb.Clear();
            sb.Append(l);
        }
        if (sb.Length > 0) yield return sb.ToString();
    }

    private static (string Name, Dictionary<string, string> Params, string Value)? ParseLine(string line)
    {
        // Il separatore nome/valore e' il primo ':' fuori dai parametri tra virgolette.
        var inQuote = false;
        var idx = -1;
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == '"') inQuote = !inQuote;
            else if (line[i] == ':' && !inQuote) { idx = i; break; }
        }
        if (idx <= 0) return null;
        var head = line[..idx];
        var value = line[(idx + 1)..];
        var parts = head.Split(';');
        var ps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in parts.Skip(1))
        {
            var eq = p.IndexOf('=');
            if (eq > 0) ps[p[..eq]] = p[(eq + 1)..].Trim('"');
        }
        return (parts[0].ToUpperInvariant(), ps, value);
    }

    private static IcsEvent? Build(List<(string Name, Dictionary<string, string> Params, string Value)> props, TimeZoneInfo defaultTz)
    {
        string? Get(string n) => props.FirstOrDefault(p => p.Name == n).Value;
        var uid = Get("UID")?.Trim();
        var dtStart = props.FirstOrDefault(p => p.Name == "DTSTART");
        if (string.IsNullOrEmpty(uid) || dtStart.Name is null) return null;

        if (!TryDate(dtStart.Value, dtStart.Params, defaultTz, out var start, out var allDay)) return null;
        DateTime? end = null;
        var dtEnd = props.FirstOrDefault(p => p.Name == "DTEND");
        if (dtEnd.Name is not null && TryDate(dtEnd.Value, dtEnd.Params, defaultTz, out var e, out _)) end = e;
        else if (Get("DURATION") is { } dur && TryDuration(dur, out var span)) end = start + span;

        return new IcsEvent(
            uid, Unescape(Get("SUMMARY") ?? "").Trim() is { Length: > 0 } s ? s : "(senza titolo)",
            start, end, allDay,
            Get("LOCATION") is { } loc ? Unescape(loc).Trim() : null,
            Get("DESCRIPTION") is { } d ? Unescape(d).Trim() : null,
            string.Equals(Get("STATUS")?.Trim(), "CANCELLED", StringComparison.OrdinalIgnoreCase),
            props.Any(p => p.Name is "RRULE" or "RDATE"));
    }

    private static bool TryDate(string v, Dictionary<string, string> ps, TimeZoneInfo defaultTz, out DateTime utc, out bool allDay)
    {
        utc = default;
        v = v.Trim();
        allDay = ps.TryGetValue("VALUE", out var vt) && vt.Equals("DATE", StringComparison.OrdinalIgnoreCase) || v.Length == 8;
        if (allDay)
        {
            if (!DateTime.TryParseExact(v[..Math.Min(8, v.Length)], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                return false;
            utc = DateTime.SpecifyKind(d, DateTimeKind.Utc);
            return true;
        }
        var isUtc = v.EndsWith('Z');
        var core = isUtc ? v[..^1] : v;
        if (!DateTime.TryParseExact(core, ["yyyyMMdd'T'HHmmss", "yyyyMMdd'T'HHmm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            return false;
        if (isUtc) { utc = DateTime.SpecifyKind(local, DateTimeKind.Utc); return true; }
        var tz = defaultTz;
        if (ps.TryGetValue("TZID", out var tzid))
        {
            try { tz = TimeZoneInfo.FindSystemTimeZoneById(tzid); } catch (Exception) { /* fuso sconosciuto: si usa quello di default */ }
        }
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (tz.IsInvalidTime(local)) local = local.AddHours(1);
        utc = TimeZoneInfo.ConvertTimeToUtc(local, tz);
        return true;
    }

    private static bool TryDuration(string v, out TimeSpan span)
    {
        span = default;
        v = v.Trim();
        var neg = v.StartsWith('-');
        v = v.TrimStart('+', '-');
        if (!v.StartsWith('P')) return false;
        var inTime = false;
        var num = "";
        double total = 0;
        foreach (var ch in v[1..])
        {
            if (ch == 'T') { inTime = true; continue; }
            if (char.IsDigit(ch)) { num += ch; continue; }
            if (num.Length == 0) return false;
            var n = double.Parse(num, CultureInfo.InvariantCulture);
            num = "";
            total += ch switch
            {
                'W' => n * 7 * 86400, 'D' => n * 86400,
                'H' when inTime => n * 3600, 'M' when inTime => n * 60, 'S' when inTime => n,
                _ => double.NaN,
            };
        }
        if (double.IsNaN(total)) return false;
        span = TimeSpan.FromSeconds(neg ? -total : total);
        return true;
    }

    public static string Unescape(string s)
    {
        var sb = new StringBuilder(s.Length);
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] == '\\' && i + 1 < s.Length)
            {
                var n = s[++i];
                sb.Append(n is 'n' or 'N' ? '\n' : n);
            }
            else sb.Append(s[i]);
        }
        return sb.ToString();
    }
}
