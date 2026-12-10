namespace CastingRadar.Application.Crm;

/// <summary>
/// Giorni lavorativi italiani: lunedi'-venerdi' esclusi i festivi nazionali (calcolati, nessun elenco hardcoded per anno):
/// 1/1, 6/1, Pasqua (domenica) e Pasquetta, 25/4, 1/5, 2/6, 15/8, 1/11, 8/12, 25/12, 26/12. I patroni locali non sono inclusi.
/// </summary>
public static class BusinessDays
{
    /// <summary>Domenica di Pasqua (calendario gregoriano, algoritmo di Meeus/Jones/Butcher).</summary>
    public static DateOnly Easter(int year)
    {
        var a = year % 19;
        var b = year / 100;
        var c = year % 100;
        var d = b / 4;
        var e = b % 4;
        var f = (b + 8) / 25;
        var g = (b - f + 1) / 3;
        var h = (19 * a + b - d - g + 15) % 30;
        var i = c / 4;
        var k = c % 4;
        var l = (32 + 2 * e + 2 * i - h - k) % 7;
        var m = (a + 11 * h + 22 * l) / 451;
        var month = (h + l - 7 * m + 114) / 31;
        var day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateOnly(year, month, day);
    }

    public static bool IsHoliday(DateOnly date)
    {
        var (m, d) = (date.Month, date.Day);
        if ((m, d) is (1, 1) or (1, 6) or (4, 25) or (5, 1) or (6, 2) or (8, 15) or (11, 1) or (12, 8) or (12, 25) or (12, 26))
            return true;
        var easter = Easter(date.Year);
        return date == easter || date == easter.AddDays(1);
    }

    public static bool IsBusinessDay(DateOnly date) =>
        date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !IsHoliday(date);

    /// <summary>Data dopo <paramref name="days"/> giorni lavorativi da <paramref name="from"/> (0 = il primo giorno lavorativo da <c>from</c> compreso).</summary>
    public static DateOnly Add(DateOnly from, int days)
    {
        var d = from;
        if (days <= 0)
        {
            while (!IsBusinessDay(d)) d = d.AddDays(1);
            return d;
        }
        var left = days;
        while (left > 0)
        {
            d = d.AddDays(1);
            if (IsBusinessDay(d)) left--;
        }
        return d;
    }
}
