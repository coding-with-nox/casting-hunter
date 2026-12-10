using CastingRadar.Api.Auth;
using CastingRadar.Application.DTOs;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using CastingRadar.Application.Interfaces;

namespace CastingRadar.Api.Endpoints;

/// <summary>Registro delle call ricorrenti (design §6.10, UX fonti-spec §8).</summary>
public static class CallRicorrentiEndpoints
{
    public static IEndpointRouteBuilder MapCallRicorrentiEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/calls-ricorrenti").RequireWriterOnWrites();

        group.AddEndpointFilter(async (ctx, next) =>
        {
            try { return await next(ctx); }
            catch (DomainValidationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });

        // Filtri (tutti facoltativi, combinati in AND):
        //   mese=1..12        call la cui finestra di apertura contiene il mese (gestisce ott->apr); call senza mesi escluse
        //   cat=testo         sottostringa della categoria ("contributo" trova anche "rassegna/contributo")
        //   prog=a,b          elenco di penelope|lemani|entrambi|nd (appartenenza esatta a TargetProject)
        //   ric=a,b           elenco di annuale|alterni|triennale|nd
        //   q=testo           sottostringa in nome / note / "adatta a"
        //   cambi=1           solo call con cambio pagina da rivedere
        group.MapGet("/", async (
            ICallRicorrenteRepository repo,
            int? mese, string? cat, string? prog, string? ric, string? q, bool? cambi,
            CancellationToken ct) =>
        {
            if (mese is < 1 or > 12) return Results.BadRequest(new { error = "mese deve essere tra 1 e 12" });
            var targets = ParseSet(prog, ParseTarget);
            if (targets is null && prog is not null) return Results.BadRequest(new { error = "prog non valido (penelope, lemani, entrambi, nd)" });
            var recurrences = ParseSet(ric, ParseRecurrence);
            if (recurrences is null && ric is not null) return Results.BadRequest(new { error = "ric non valido (annuale, alterni, triennale, nd)" });

            var unreviewed = await repo.GetDataSourceIdsWithUnreviewedChangesAsync(ct);
            IEnumerable<CallRicorrente> items = await repo.ListAsync(ct);

            if (mese is { } m) items = items.Where(c => OpensIn(c, m));
            if (!string.IsNullOrWhiteSpace(cat))
                items = items.Where(c => c.Category.Contains(cat.Trim(), StringComparison.OrdinalIgnoreCase));
            if (targets is not null) items = items.Where(c => targets.Contains(c.TargetProject));
            if (recurrences is not null) items = items.Where(c => recurrences.Contains(c.Recurrence));
            if (!string.IsNullOrWhiteSpace(q))
                items = items.Where(c => Contains(c.Name, q) || Contains(c.Notes, q) || Contains(c.TargetNote, q));
            if (cambi == true) items = items.Where(c => HasUnreviewed(c, unreviewed));

            return Results.Ok(items.Select(c => CallRicorrenteDto.FromEntity(c, HasUnreviewed(c, unreviewed))).ToList());
        });

        group.MapGet("/{id:int}", async (int id, ICallRicorrenteRepository repo, CancellationToken ct) =>
        {
            var call = await repo.GetByIdAsync(id, ct);
            if (call is null) return Results.NotFound();
            var unreviewed = await repo.GetDataSourceIdsWithUnreviewedChangesAsync(ct);
            return Results.Ok(CallRicorrenteDto.FromEntity(call, HasUnreviewed(call, unreviewed)));
        });

        // Campi null = invariati. Nome, categoria, URL e mesi parsati non sono modificabili.
        group.MapPut("/{id:int}", async (
            int id, UpdateCallRicorrenteRequest req, ICallRicorrenteRepository repo, CancellationToken ct) =>
        {
            var call = await repo.GetByIdAsync(id, ct);
            if (call is null) return Results.NotFound();
            if (req.ApertureText is not null && string.IsNullOrWhiteSpace(req.ApertureText))
                return Results.BadRequest(new { error = "ApertureText non puo' essere vuoto" });

            call.Update(req.ApertureText?.Trim(), req.Notes, req.Reliability, req.VerifiedAt);
            await repo.UpdateAsync(call, ct);
            var unreviewed = await repo.GetDataSourceIdsWithUnreviewedChangesAsync(ct);
            return Results.Ok(CallRicorrenteDto.FromEntity(call, HasUnreviewed(call, unreviewed)));
        });

        return app;
    }

    private static bool HasUnreviewed(CallRicorrente c, IReadOnlySet<int> unreviewed) =>
        c.DataSourceId is { } id && unreviewed.Contains(id);

    private static bool Contains(string? haystack, string needle) =>
        haystack?.Contains(needle.Trim(), StringComparison.OrdinalIgnoreCase) == true;

    private static bool OpensIn(CallRicorrente c, int month) => (c.ApertureFromMonth, c.ApertureToMonth) switch
    {
        (int from, int to) when from <= to => month >= from && month <= to,
        (int from, int to) => month >= from || month <= to, // finestra a cavallo d'anno (ott->apr)
        _ => false,
    };

    private static HashSet<T>? ParseSet<T>(string? csv, Func<string, T?> parse) where T : struct
    {
        if (string.IsNullOrWhiteSpace(csv)) return null;
        var set = new HashSet<T>();
        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (parse(part.ToLowerInvariant()) is not { } v) return null;
            set.Add(v);
        }
        return set;
    }

    private static ProgettoTarget? ParseTarget(string s) => s switch
    {
        "penelope" => ProgettoTarget.Penelope,
        "lemani" => ProgettoTarget.LeMani,
        "entrambi" => ProgettoTarget.Entrambi,
        "nd" => ProgettoTarget.NonSpecificato,
        _ => null,
    };

    private static Ricorrenza? ParseRecurrence(string s) => s switch
    {
        "annuale" => Ricorrenza.Annuale,
        "alterni" => Ricorrenza.AnniAlterni,
        "triennale" => Ricorrenza.Triennale,
        "nd" => Ricorrenza.NonDefinita,
        _ => null,
    };
}
