using CastingRadar.Application.Crm;

namespace CastingRadar.Application.Tests;

public class BusinessDaysTests
{
    [Theory]
    [InlineData(2024, 3, 31)]
    [InlineData(2025, 4, 20)]
    [InlineData(2026, 4, 5)]
    [InlineData(2027, 3, 28)]
    [InlineData(2028, 4, 16)]
    public void Easter_IsComputed(int year, int month, int day) =>
        Assert.Equal(new DateOnly(year, month, day), BusinessDays.Easter(year));

    [Theory]
    [InlineData(2026, 4, 6)]    // Pasquetta
    [InlineData(2027, 3, 29)]   // Pasquetta
    [InlineData(2026, 1, 1)]
    [InlineData(2026, 1, 6)]
    [InlineData(2026, 4, 25)]
    [InlineData(2026, 5, 1)]
    [InlineData(2026, 6, 2)]
    [InlineData(2026, 8, 15)]
    [InlineData(2026, 11, 1)]
    [InlineData(2026, 12, 8)]
    [InlineData(2026, 12, 25)]
    [InlineData(2026, 12, 26)]
    public void NationalHolidays_AreHolidays(int y, int m, int d) =>
        Assert.True(BusinessDays.IsHoliday(new DateOnly(y, m, d)));

    [Fact]
    public void OrdinaryDays_AreNotHolidays()
    {
        Assert.False(BusinessDays.IsHoliday(new DateOnly(2026, 4, 3)));    // Venerdi' Santo: lavorativo
        Assert.False(BusinessDays.IsHoliday(new DateOnly(2026, 12, 24)));
        Assert.False(BusinessDays.IsBusinessDay(new DateOnly(2026, 12, 12))); // sabato
        Assert.True(BusinessDays.IsBusinessDay(new DateOnly(2026, 12, 11)));  // venerdi'
    }

    [Fact]
    public void Add_SkipsWeekendsAndHolidays()
    {
        // Mer 23 dic 2026 + 1 = gio 24; + 2 = lun 28 (25 e 26 festivi, 27 domenica)
        Assert.Equal(new DateOnly(2026, 12, 24), BusinessDays.Add(new DateOnly(2026, 12, 23), 1));
        Assert.Equal(new DateOnly(2026, 12, 28), BusinessDays.Add(new DateOnly(2026, 12, 23), 2));
        // Pasquetta 2026: ven 3 apr + 1 = mar 7 apr
        Assert.Equal(new DateOnly(2026, 4, 7), BusinessDays.Add(new DateOnly(2026, 4, 3), 1));
        // 0 giorni: il primo giorno lavorativo da oggi compreso
        Assert.Equal(new DateOnly(2026, 12, 14), BusinessDays.Add(new DateOnly(2026, 12, 12), 0));
        Assert.Equal(new DateOnly(2026, 12, 11), BusinessDays.Add(new DateOnly(2026, 12, 11), 0));
    }
}
