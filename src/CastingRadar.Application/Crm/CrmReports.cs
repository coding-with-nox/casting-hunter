using System.Globalization;
using System.Text;
using CastingRadar.Application.DTOs;
using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Crm;

/// <summary>Report e KPI calcolati in memoria (volumi CRM contenuti). Nessun valore di default inventato.</summary>
public class CrmReportService(IOpportunityRepository opportunities, ICampaignRepository campaigns, IProposalRepository proposals)
{
    // Ordine di avanzamento delle fasi per la conversione "dalla fase precedente" (escluse le fasi laterali).
    private static readonly OpportunityStage[] Funnel =
    [
        OpportunityStage.DaQualificare, OpportunityStage.DaContattare, OpportunityStage.PrimoContattoEffettuato,
        OpportunityStage.InAttesaDiRisposta, OpportunityStage.RispostaRicevuta, OpportunityStage.ApprofondimentoRichiesto,
        OpportunityStage.Trattativa, OpportunityStage.PropostaInviata, OpportunityStage.Confermato,
    ];

    private static readonly OpportunityStage[] Responded =
        [OpportunityStage.RispostaRicevuta, OpportunityStage.ApprofondimentoRichiesto, OpportunityStage.Trattativa,
         OpportunityStage.PropostaInviata, OpportunityStage.Confermato];

    public async Task<ConversionReportDto> ConversionAsync(CrmOptions o, Guid? campaignId, DateTime? from, DateTime? to, CancellationToken ct)
    {
        var opps = Filter(await opportunities.GetAllWithHistoryAsync(campaignId, ct), from, to);
        var stages = new List<StageCountDto>();
        int? prevReached = null;
        foreach (var s in Enum.GetValues<OpportunityStage>())
        {
            var reached = opps.Count(x => x.StageChanges.Any(c => c.ToStage == s));
            var current = opps.Count(x => x.Stage == s);
            decimal? conv = null;
            if (Array.IndexOf(Funnel, s) > 0 && prevReached is > 0) conv = Math.Round((decimal)reached / prevReached.Value, 4);
            if (Array.IndexOf(Funnel, s) >= 0) prevReached = reached;
            stages.Add(new StageCountDto(s.ToString(), Kind(o, s), current, reached, conv));
        }

        var names = (await campaigns.GetAllAsync(ct)).ToDictionary(c => c.Id, c => c.Name);
        var byCampaign = opps.GroupBy(x => x.CampaignId).Select(g =>
        {
            var won = g.Count(x => Kind(o, x.Stage) == "won");
            var lost = g.Count(x => Kind(o, x.Stage) == "lost");
            var open = g.Count() - won - lost;
            return new CampaignConversionDto(g.Key, names.GetValueOrDefault(g.Key) ?? "", g.Count(), open, won, lost,
                g.Any() ? Math.Round((decimal)won / g.Count(), 4) : null);
        }).OrderBy(c => c.CampaignName).ToList();
        return new ConversionReportDto(stages, byCampaign);
    }

    public async Task<TimesReportDto> TimesAsync(CrmOptions o, Guid? campaignId, DateTime? from, DateTime? to,
        DateTime nowUtc, CancellationToken ct)
    {
        var opps = Filter(await opportunities.GetAllWithHistoryAsync(campaignId, ct), from, to);
        var perStage = Enum.GetValues<OpportunityStage>().ToDictionary(s => s, _ => new List<double>());
        var winDays = new List<double>();
        var respDays = new List<double>();
        foreach (var opp in opps)
        {
            var changes = opp.StageChanges.OrderBy(c => c.ChangedAt).ToList();
            for (var i = 0; i < changes.Count; i++)
            {
                var end = i + 1 < changes.Count ? changes[i + 1].ChangedAt : (Kind(o, changes[i].ToStage) == "open" ? nowUtc : (DateTime?)null);
                if (end is null) continue; // fase finale: nessuna permanenza
                perStage[changes[i].ToStage].Add((end.Value - changes[i].ChangedAt).TotalDays);
            }
            var won = changes.FirstOrDefault(c => Kind(o, c.ToStage) == "won");
            if (won is not null) winDays.Add((won.ChangedAt - opp.CreatedAt).TotalDays);
            var contacted = changes.FirstOrDefault(c => c.ToStage == OpportunityStage.PrimoContattoEffettuato);
            var response = changes.FirstOrDefault(c => Responded.Contains(c.ToStage) && contacted is not null && c.ChangedAt >= contacted.ChangedAt);
            if (contacted is not null && response is not null) respDays.Add((response.ChangedAt - contacted.ChangedAt).TotalDays);
        }
        return new TimesReportDto(
            perStage.Select(kv => new StageTimeDto(kv.Key.ToString(), kv.Value.Count, Avg(kv.Value))).ToList(),
            Avg(winDays), winDays.Count, Avg(respDays), respDays.Count);
    }

    public async Task<PipelineReportDto> PipelineAsync(CrmOptions o, Guid? campaignId, CancellationToken ct)
    {
        var opps = await opportunities.GetAllWithHistoryAsync(campaignId, ct);
        var rows = new List<PipelineStageValueDto>();
        decimal openTotal = 0, openWeighted = 0;
        int openNoValue = 0, openNoProb = 0;
        foreach (var s in Enum.GetValues<OpportunityStage>())
        {
            if (Kind(o, s) != "open") continue;
            var inStage = opps.Where(x => x.Stage == s).ToList();
            var total = inStage.Sum(x => x.ExpectedValue ?? 0m);
            // Pesato = valore x probabilita'; senza probabilita' il contributo e' 0 e viene conteggiato a parte.
            var weighted = inStage.Sum(x => x.ExpectedValue is { } v && x.Probability is { } p ? v * p / 100m : 0m);
            openTotal += total;
            openWeighted += weighted;
            openNoValue += inStage.Count(x => x.ExpectedValue is null);
            openNoProb += inStage.Count(x => x.ExpectedValue is not null && x.Probability is null);
            rows.Add(new PipelineStageValueDto(s.ToString(), inStage.Count, total, Math.Round(weighted, 2),
                inStage.Count(x => x.ExpectedValue is null)));
        }
        var wonTotal = opps.Where(x => Kind(o, x.Stage) == "won").Sum(x => x.ExpectedValue ?? 0m);
        return new PipelineReportDto(rows, openTotal, Math.Round(openWeighted, 2), wonTotal, openNoValue, openNoProb);
    }

    // -- Export CSV ------------------------------------------------------------

    public async Task<string> OpportunitiesCsvAsync(CrmOptions o, ICrmOrganizationRepository orgs, CancellationToken ct)
    {
        var list = await opportunities.SearchAsync(new OpportunityFilter(), ct);
        var proposalsByOpp = (await proposals.ListAllAsync(ct)).GroupBy(p => p.OpportunityId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.Version).First());
        var csv = new Csv("Id", "Campagna", "Organizzazione", "Affidabilita organizzazione", "Fase", "Tipo fase", "Priorita",
            "Probabilita %", "Valore previsto", "Costi previsti", "Margine", "Ultimo contatto", "Prossima azione",
            "Scadenza prossima azione", "Ultima proposta (versione)", "Ultima proposta (importo)", "Ultima proposta (stato)");
        foreach (var v in list)
        {
            var op = v.Opportunity;
            proposalsByOpp.TryGetValue(op.Id, out var pr);
            csv.Row(op.Id, v.CampaignName, v.OrganizationName, v.OrganizationReliability, op.Stage, Kind(o, op.Stage), op.Priority,
                op.Probability, op.ExpectedValue, op.ExpectedCosts, op.ExpectedMargin, op.LastContactDate, op.NextAction,
                op.NextActionDate, pr?.Version, pr?.Amount, pr?.Status);
        }
        return csv.ToString();
    }

    public async Task<string> OrganizationsCsvAsync(ICrmOrganizationRepository orgs, CancellationToken ct)
    {
        var csv = new Csv("Id", "Nome", "Categorie", "Indirizzo", "CAP", "Citta", "Provincia", "Regione", "Sito web", "Email",
            "Telefono", "Capienza", "Codice fiscale", "Affidabilita", "Verificata il", "Fonte", "Note");
        foreach (var x in await orgs.GetAllAsync(ct))
            csv.Row(x.Id, x.Name, string.Join(" | ", x.Categories), x.Address, x.PostalCode, x.City, x.Province, x.Region,
                x.Website, x.Email, x.Phone, x.Capacity, x.CodiceFiscale, x.Reliability, x.VerifiedAt, x.SourceUrl, x.Notes);
        return csv.ToString();
    }

    public async Task<string> ContactsCsvAsync(ICrmContactRepository contacts, ICrmOrganizationRepository orgs, CancellationToken ct)
    {
        var names = (await orgs.GetAllAsync(ct)).ToDictionary(x => x.Id, x => x.Name);
        var csv = new Csv("Id", "Nome", "Cognome", "Ruolo", "Organizzazione", "Email", "Telefono", "Fonte", "Note");
        foreach (var c in await contacts.GetAllAsync(ct))
            csv.Row(c.Id, c.FirstName, c.LastName, c.Role, names.GetValueOrDefault(c.OrganizationId), c.Email, c.Phone,
                c.SourceText, c.Notes);
        return csv.ToString();
    }

    // -- Utilita' --------------------------------------------------------------

    public static string Kind(CrmOptions o, OpportunityStage s)
    {
        var k = o.Stages.FirstOrDefault(c => c.Key == s.ToString())?.Kind?.Trim().ToLowerInvariant();
        if (k is "open" or "won" or "lost") return k;
        return s switch { OpportunityStage.Confermato => "won", OpportunityStage.Perso => "lost", _ => "open" };
    }

    private static IReadOnlyList<Opportunity> Filter(IReadOnlyList<Opportunity> list, DateTime? from, DateTime? to) =>
        list.Where(x => (from is null || x.CreatedAt >= from) && (to is null || x.CreatedAt < to)).ToList();

    private static double? Avg(List<double> v) => v.Count == 0 ? null : Math.Round(v.Average(), 1);
}

/// <summary>CSV per Excel italiano: separatore ';', UTF-8 con BOM (aggiunto dall'endpoint), protezione da formula injection.</summary>
public sealed class Csv(params string[] headers)
{
    private readonly StringBuilder _sb = new StringBuilder().Append(string.Join(';', headers.Select(Cell))).Append("\r\n");

    public void Row(params object?[] values) => _sb.Append(string.Join(';', values.Select(v => Cell(Format(v))))).Append("\r\n");

    private static string Format(object? v) => v switch
    {
        null => "",
        DateTime d => d.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        decimal m => m.ToString("0.##", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => v.ToString() ?? "",
    };

    public static string Cell(string s)
    {
        // Neutralizza celle che Excel interpreterebbe come formule.
        if (s.Length > 0 && s[0] is '=' or '+' or '-' or '@' or '\t' or '\r' && !decimal.TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out _))
            s = "'" + s;
        return s.Contains(';') || s.Contains('"') || s.Contains('\n') || s.Contains('\r') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }

    public override string ToString() => _sb.ToString();
}
