# CastingRadar - contesto per Codex

## Architettura
- Soluzione .NET in `CastingRadar.slnx` con API Minimal API, Application, Domain, Infrastructure, Worker e test.
- Frontend React/Vite in `frontend`, entrypoint `frontend/src/App.tsx`.
- La tab `Bandi` renderizza `frontend/src/pages/BandiPhase3.tsx`.
- Persistenza EF Core in `src/CastingRadar.Infrastructure/Persistence`, con repository e migrations.

## Flusso bandi
- Endpoint principali in `src/CastingRadar.Api/Endpoints/BandiEndpoints.cs`.
- DTO in `src/CastingRadar.Application/DTOs/BandoDto.cs`.
- Repository in `src/CastingRadar.Infrastructure/Persistence/Repositories/BandoRepository.cs`.
- Handler scrape in `src/CastingRadar.Application/UseCases/ScrapeBandiPhaseOne/ScrapeBandiPhaseOneHandler.cs`.
- Scraper registrati in `src/CastingRadar.Infrastructure/DependencyInjection.cs`.
- Fonti seed iniziali in migration `20260408153000_AddBandiPhase1.cs`.

## Stato bandi
- `Bando.Status` indica stato del bando: `Pubblicato`, `Da rivedere`, `Scaduto`.
- `Bando.UserStatus` indica valutazione utente: `null`, `Considerato`, `Escluso`.
- API filtro archivio: `GET /api/bandi?userStatus=Considerato|Escluso`.
- API valutazione: `PATCH /api/bandi/{id}/user-status`.

## Frontend bandi
- `BandiPhase3.tsx` carica piano, bandi, fonti, esclusioni e contatti.
- I filtri principali sono ricerca, fonte, tipo ente, disciplina, stato bando, considerazione, confidenza, pubblici.
- Il dettaglio bando e un popup aperto cliccando una card.
- Le azioni `Considera` e `Escludi` aggiornano `UserStatus` e la lista locale.

## Note operative
- Lo scrape P1/P2/P3 usa lo stesso handler con range priorita.
- inPA usa API pubblica paginata e deduplica per `SourceUrl`.
- I bandi scaduti vanno mantenuti in archivio: lo stato `Scaduto` deve essere visibile e filtrabile.
- Evitare refactor globali: intervenire sui file del flusso richiesto.