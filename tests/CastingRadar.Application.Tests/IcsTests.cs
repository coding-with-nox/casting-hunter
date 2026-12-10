using CastingRadar.Application.Crm;

namespace CastingRadar.Application.Tests;

public class IcsTests
{
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

    [Fact]
    public void WriteThenParse_RoundTrips_WithEscapingAndFolding()
    {
        var longTitle = new string('x', 120) + ", con; virgole\nriga";
        var ev = new IcsEvent("uid-1@castingradar", longTitle, new DateTime(2027, 3, 4, 20, 30, 0, DateTimeKind.Utc),
            new DateTime(2027, 3, 4, 22, 0, 0, DateTimeKind.Utc), false, "Teatro Città", "Note", false);
        var text = Ics.Write([ev], "Test");

        Assert.All(text.Split("\r\n"), l => Assert.True(System.Text.Encoding.UTF8.GetByteCount(l) <= 75, l));
        var parsed = Assert.Single(Ics.Parse(text, Utc, out var skipped));
        Assert.Equal(0, skipped);
        Assert.Equal(ev.Uid, parsed.Uid);
        Assert.Equal(longTitle, parsed.Summary);
        Assert.Equal(ev.StartUtc, parsed.StartUtc);
        Assert.Equal(ev.EndUtc, parsed.EndUtc);
        Assert.Equal("Teatro Città", parsed.Location);
    }

    [Fact]
    public void Parse_HandlesTzidFloatingAllDayDurationAndRecurrence()
    {
        const string ics = "BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nUID:a\r\nDTSTART;TZID=Europe/Rome:20270110T210000\r\nDURATION:PT2H\r\nSUMMARY:Rome\r\nRRULE:FREQ=WEEKLY\r\nEND:VEVENT\r\n" +
                           "BEGIN:VEVENT\r\nUID:b\r\nDTSTART;VALUE=DATE:20270201\r\nSUMMARY:Giorno\r\nSTATUS:CANCELLED\r\nEND:VEVENT\r\n" +
                           "BEGIN:VEVENT\r\nSUMMARY:SenzaUid\r\nDTSTART:20270101T100000Z\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n";
        var list = Ics.Parse(ics, Utc, out var skipped);
        Assert.Equal(1, skipped);
        Assert.Equal(2, list.Count);
        var a = list[0];
        Assert.True(a.IsRecurring);
        Assert.Equal(new DateTime(2027, 1, 10, 20, 0, 0, DateTimeKind.Utc), a.StartUtc); // CET = UTC+1
        Assert.Equal(a.StartUtc.AddHours(2), a.EndUtc);
        var b = list[1];
        Assert.True(b.AllDay);
        Assert.True(b.Cancelled);
    }
}
