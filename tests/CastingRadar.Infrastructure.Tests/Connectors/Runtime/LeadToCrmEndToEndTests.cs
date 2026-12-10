using CastingRadar.Application.Connectors;
using CastingRadar.Application.Connectors.Runtime;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static CastingRadar.Infrastructure.Tests.Connectors.Runtime.RuntimeTestHost;

namespace CastingRadar.Infrastructure.Tests.Connectors.Runtime;

/// <summary>Dal connettore finto fino a CrmOrganization, con il vero CrmLeadSink (nessun sink in memoria).</summary>
public class LeadToCrmEndToEndTests
{
    private static async Task<RuntimeTestHost> HostAsync()
    {
        var host = await CreateAsync(s =>
        {
            s.RemoveAll<ILeadSink>();
            s.AddScoped<ILeadSink, CrmLeadSink>();
        });
        await using var db = host.NewDb();
        await db.CrmOrganizations.ExecuteDeleteAsync();   // via le organizzazioni seed delle migrazioni
        return host;
    }

    private static async Task<DataSourceRunResult> RunAsync(RuntimeTestHost host, int id)
    {
        using var scope = host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<DataSourceRunner>().RunAsync(id, RunTrigger.Schedule, default);
    }

    [Fact]
    public async Task Leads_BecomeOrganizations_DaVerificare_WithSource_AndDedupOnCodiceFiscale()
    {
        await using var host = await HostAsync();
        var id = await host.AddSourceAsync("ANAC test", customize: s => { });
        host.Connector.Script = (_, _) => ScriptedConnector.Items(
            Lead("Teatro Uno", "01234567890", "Firenze", signal: "gara 1"),
            Lead("Teatro Due", "09876543210", "Pisa"),
            Lead("Mario Rossi", "RSSMRA80A01H501U", "Roma"));   // persona fisica: scartata

        var first = await RunAsync(host, id);
        Assert.Equal(RunStatus.Success, first.Status);
        Assert.Equal(2, first.New);
        Assert.Equal(1, first.Skipped);

        await using var db = host.NewDb();
        var orgs = await db.CrmOrganizations.AsNoTracking().OrderBy(o => o.Name).ToListAsync();
        Assert.Equal(["Teatro Due", "Teatro Uno"], orgs.Select(o => o.Name));
        var uno = orgs.Single(o => o.Name == "Teatro Uno");
        Assert.Equal(Reliability.DaVerificare, uno.Reliability);
        Assert.Null(uno.VerifiedAt);
        Assert.Equal("01234567890", uno.CodiceFiscale);
        Assert.Equal("FI", uno.Province);
        Assert.Contains("ANAC test", uno.SourceText);
        Assert.Contains($"rilevato il {host.Clock.GetUtcNow():yyyy-MM-dd}", uno.SourceText);
        Assert.Contains("GaraSpettacolo CIG123", uno.SourceText);
        Assert.Equal("https://example.org/gare", uno.SourceUrl);
        // Nessun dato commerciale inventato.
        Assert.All(orgs, o => { Assert.Null(o.Email); Assert.Null(o.Phone); Assert.Null(o.OwnerId); });
        // La persona fisica non e' stata salvata ne' come CF ne' come nome.
        Assert.DoesNotContain(await db.CrmOrganizations.ToListAsync(), o => o.Name == "Mario Rossi" || o.CodiceFiscale == "RSSMRA80A01H501U");

        // Secondo run: stesso CF -> nessun duplicato.
        host.Clock.Advance(TimeSpan.FromHours(2));
        var second = await RunAsync(host, id);
        Assert.Equal(0, second.New);
        Assert.Equal(2, second.Merged);
        Assert.Equal(2, await db.CrmOrganizations.CountAsync());
    }

    [Fact]
    public async Task Merge_DoesNotOverwriteHumanData_AndConflictsOnDifferentCf()
    {
        await using var host = await HostAsync();
        var id = await host.AddSourceAsync();
        await using (var seed = host.NewDb())
        {
            var o = Domain.Entities.CrmOrganization.Create("Teatro Uno", null, "Firenze", null, Reliability.Verificato);
            seed.CrmOrganizations.Add(o);
            await seed.SaveChangesAsync();
        }

        host.Connector.Script = (_, _) => ScriptedConnector.Items(
            Lead("Teatro Uno", "01234567890", "Firenze"),     // fonde su nome+comune e completa il CF
            Lead("Teatro  UNO", "11111111111", "Firenze"));   // stesso nome+comune, CF diverso (nel run e' lo stesso ente per chiave: vedi sotto)
        var r = await RunAsync(host, id);
        Assert.Equal(RunStatus.Success, r.Status);

        await using var db = host.NewDb();
        var all = await db.CrmOrganizations.AsNoTracking().ToListAsync();
        var uno = all.Single(o => o.Name == "Teatro Uno" && o.CodiceFiscale is not null);
        Assert.Equal(Reliability.Verificato, uno.Reliability);     // mai degradata ne' toccata
        Assert.Equal("01234567890", uno.CodiceFiscale);
        Assert.Equal("Toscana", uno.Region);                       // campo vuoto completato
        Assert.Equal("Firenze", uno.City);
        Assert.DoesNotContain(all, o => o.CodiceFiscale == "11111111111" && o.Id == uno.Id);
    }

    [Fact]
    public async Task NaturalPersonCf_IsDropped_EvenWhenSourceAllowsNaturalPersons()
    {
        await using var host = await HostAsync();
        var id = await host.AddSourceAsync(optionsJson: "{\"allowNaturalPersons\":true}");
        host.Connector.Script = (_, _) => ScriptedConnector.Items(Lead("Mario Rossi", "RSSMRA80A01H501U"));

        await RunAsync(host, id);

        await using var db = host.NewDb();
        Assert.Equal(0, await db.CrmOrganizations.CountAsync());
    }
}
