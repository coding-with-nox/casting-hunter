namespace CastingRadar.Application.Crm;

/// <summary>Confini di "oggi" e "settimana" nel fuso configurato, espressi in UTC.</summary>
public static class CrmTime
{
    public static TimeZoneInfo Resolve(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return TimeZoneInfo.Utc;
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (Exception) { return TimeZoneInfo.Utc; }
    }

    /// <summary>Inizio (UTC) del giorno locale che contiene <paramref name="nowUtc"/>.</summary>
    public static DateTime StartOfLocalDayUtc(DateTime nowUtc, TimeZoneInfo tz)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc), tz);
        var startLocal = DateTime.SpecifyKind(local.Date, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(startLocal, tz);
    }

    /// <summary>Inizio (UTC) del giorno locale dopo <paramref name="days"/> giorni da quello di <paramref name="nowUtc"/>.</summary>
    public static DateTime StartOfLocalDayUtc(DateTime nowUtc, TimeZoneInfo tz, int days)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc), tz);
        var startLocal = DateTime.SpecifyKind(local.Date.AddDays(days), DateTimeKind.Unspecified);
        if (tz.IsInvalidTime(startLocal)) startLocal = startLocal.AddHours(1);
        return TimeZoneInfo.ConvertTimeToUtc(startLocal, tz);
    }
}
