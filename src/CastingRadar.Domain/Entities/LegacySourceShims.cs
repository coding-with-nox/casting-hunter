using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Entities;

// Shim di compatibilita' (WP0, design §2.5). Source e BandoSource non sono piu' entita' EF:
// la fonte persistita e' sempre DataSource. Questi tipi esistono solo perche' i test esistenti
// (non modificabili da backend-dev) li usano come factory/tipo; i repository e gli handler
// ragionano su DataSource. Non usare in codice nuovo. Da eliminare quando test-engineer
// ripunta i test a DataSource.CreateBando/CreateCasting.

[Obsolete("Usare DataSource.CreateCasting")]
public sealed class Source : DataSource
{
    private Source() { }

    public static Source Create(string name, SourceRegion region, string? url = null, bool isEnabled = true)
    {
        var s = new Source();
        s.InitCasting(name, region, url, isEnabled, false);
        return s;
    }
}

[Obsolete("Usare DataSource.CreateBando")]
public sealed class BandoSource : DataSource
{
    private BandoSource() { }

    public static BandoSource Create(
        string name, string category, string baseUrl, int priority,
        bool isOfficial = true, bool isEnabled = true, string? regione = null)
    {
        var s = new BandoSource();
        s.InitBando(name, category, baseUrl, priority, isOfficial, isEnabled, regione);
        return s;
    }
}
