# Analisi struttura progetto — CastingRadar (actoring-app)
**Generato da:** software-architect (agente) · **Data analisi:** 2026-12-09
**Versione analisi:** 1.0 · **Stato:** Parziale (gap — vedi §7)

> Stato del working tree al momento dell'analisi: `ScrapeAllSourcesHandler.cs` e `DependencyInjection.cs` modificati (backend-dev al lavoro), `BeCastingScraper.cs`, `.claude/`, `CLAUDE.md`, `docs/ux/` non tracciati. I numeri di riga riferiti a `ScrapeAllSourcesHandler.cs` possono spostarsi. Branch corrente `master`, branch principale `main`.

## 1. Panoramica

### 1.1 Cosa fa il progetto
Secondo `README.md:3`: aggregatore automatico di bandi di casting per attrici italiane; aggrega da fonti italiane e internazionali, deduplica, filtra per profilo e notifica via Telegram. Dal codice risultano **due flussi distinti**:

| Flusso | Entità | Fonti | Trigger |
|---|---|---|---|
| Casting | `CastingCall`, `Source` | 8 scraper registrati (`DependencyInjection.cs:86-95`): Ticonsiglio, AttoriCasting, iMoviez, iCasting, CastingEProvini, BeCasting, Mandy, Backstage + fonti generiche solo-DB con URL | Worker ogni N ore (`ScrapeJob.cs:17-27`), `POST /api/sources/scrape-all`, scrape singolo |
| Bandi (concorsi/audizioni artistiche) | `Bando`, `BandoSource`, `BandoKeywordExclusion`, `TeatroContact` | 9 scraper dedicati (`DependencyInjection.cs:75-83`) + fonti curate/generiche dalla tabella `BandoSources` (seed nelle migrazioni) | Solo manuale: `POST /api/bandi/scrape-p1/p2/p3`. Il Worker NON lancia lo scrape bandi (`ScrapeJob.cs:38-40` invoca solo `ScrapeAllSourcesHandler`) |

Frontend: SPA con 4 tab (Bandi, Dashboard casting, Preferiti, Impostazioni). Obiettivi di business, utenti target, KPI, stakeholder: `[GAP — vedi sezione 7]` (domanda 1).

Decisioni di prodotto già approvate (`CLAUDE.md:91-100`) e non ancora implementate: rifacimento UX, modulo CRM "Distribuzione", livello connettori `DataSource`. Verificato: nessuna entità, endpoint o pagina CRM / `DataSource` esiste oggi.

### 1.2 Stack tecnologico

| Componente | Tecnologia | Versione |
|---|---|---|
| Runtime backend | .NET / ASP.NET Core Minimal API | net9.0 (tutti i csproj) |
| ORM | EF Core (Sqlite + Npgsql) | 9.* |
| DB | SQLite (dev, default `castingradar.db`) / PostgreSQL (prod, flag `UsePostgres`) | PostgreSQL 16-alpine (`docker-compose.yml`) |
| Scraping | AngleSharp, HttpClient + Polly (retry x3, circuit breaker 5/30s) | AngleSharp 1.4.0, Polly 8.*, Http.Polly 9.* |
| Notifiche | Telegram.Bot | 22.* |
| Log | Serilog (console + file rolling) | 9.* (Sinks.File 7.0.0) |
| Auth | Keycloak JWT Bearer (disabilitato di default) | JwtBearer 9.*; keycloak-js ^26.0.0 |
| Worker | `BackgroundService` + `PeriodicTimer` | Hosting 9.0.14 |
| Frontend | React + TypeScript + Vite + Tailwind | react 19.2.4 (installato), TS ~6.0.2, vite ^8.0.4, tailwind ^4.2.2 |
| Test | xUnit, Moq, coverlet, Mvc.Testing | xunit 2.9.2, Moq 4.20.72, Test.Sdk 17.12.0 |
| Container | Docker Compose (api, worker, db; override debug con adminer/vsdbg) | — |

Discrepanze documentali: `README.md:12` dichiara "React 18", `package.json` usa ^19.2.4; `README.md:3` dice "7 fonti", il DI ne registra 8 per i casting (BeCasting assente da README e da `appsettings.json` `EnabledSources`).

### 1.3 Architettura adottata
Clean Architecture a 4 livelli + Worker (`CODEX_CONTEXT.md:4`; ruolo del team: Api → Application → Domain ← Infrastructure). Minimal API a gruppi (`MapGroup`), use case come classi handler concrete senza mediator, repository per aggregato, Strategy per gli scraper (`ICastingScraperStrategy`, `IBandoScraperStrategy`), DI manuale in `Infrastructure/DependencyInjection.cs`. Frontend: SPA senza router, stato locale con hook, un unico modulo API (`frontend/src/api/castingApi.ts`).

## 2. Struttura dei progetti

### 2.1 Mappa della solution
`CastingRadar.slnx` (5 progetti src + 3 test):

| Progetto | Contenuto | File .cs (circa) |
|---|---|---|
| `src/CastingRadar.Domain` | 7 entità, 3 enum, 1 record (`ScraperFilter`) | 11 |
| `src/CastingRadar.Application` | 8 handler, 12 interfacce, 7 file DTO | 27 |
| `src/CastingRadar.Infrastructure` | DbContext, 7 repository, 15 migrazioni + snapshot, 11 file scraper bandi (base, generic, 9 dedicati), 8 scraper casting + base, `TeatroContactScraper`, Telegram, HttpClient factory | ~32 + migrazioni |
| `src/CastingRadar.Api` | `Program.cs` + 6 file endpoint | 7 |
| `src/CastingRadar.Worker` | `ScrapeJob` (BackgroundService) + `Program.cs` | 2 |
| `tests/*` (Application, Domain, Infrastructure) | 6 file di test, 22 attributi `[Fact]`/`[Theory]` | 6 |
| `frontend/` | 5 pagine, 5 componenti, 3 hook, 1 modulo API, 1 modulo auth | 3215 righe in `src/` (ts/tsx/css) |

### 2.2 Grafo delle dipendenze (da `ProjectReference`)
```
Api            -> Application, Domain, Infrastructure
Worker         -> Application, Domain, Infrastructure
Infrastructure -> Application, Domain
Application    -> Domain
Domain         -> (nessuna)
Application.Tests    -> Application, Domain
Domain.Tests         -> Domain
Infrastructure.Tests -> Infrastructure, Application, Domain
```
Nessuna dipendenza ciclica. Api e Worker referenziano Infrastructure solo come composition root (`AddInfrastructure`, `MigrateAsync`); gli endpoint usano solo interfacce di Application (unico `using CastingRadar.Infrastructure` in `Program.cs:2`).

### 2.3 Deviazioni dall'architettura dichiarata

| # | Deviazione | Evidenza |
|---|---|---|
| D1 | Application esegue HTTP diretto con `new HttpClient()`, bypassando factory/Polly di Infrastructure | `ScrapeBandiPhaseOneHandler.cs:438`; `ScrapeAllSourcesHandler.cs:130` |
| D2 | Scoring/inferenza (pesi keyword, ruolo, disciplina, stato) dentro l'handler Application anziché in Domain; costanti hardcoded | `ScrapeBandiPhaseOneHandler.cs:17-93` (598 righe totali) |
| D3 | Endpoint usano direttamente i repository e filtrano in memoria (nessun use case) per bandi, fonti, contatti | `BandiEndpoints.cs:15-33` (carica tutti i bandi, poi filtra in LINQ-to-Objects), `TeatroEndpoints.cs:66-130`, `SourceEndpoints.cs:18-37` |
| D4 | Handler istanziato con `new` dentro un endpoint, fuori dal DI | `SourceEndpoints.cs:141-143` |
| D5 | DTO/request definiti nei file endpoint invece che in `Application/DTOs` | `TeatroEndpoints.cs:154-182`, `BandiEndpoints.cs:271-280`, `SourceEndpoints.cs:153-154` |
| D6 | Due concetti di "fonte" paralleli e simili: `Source` (casting) e `BandoSource` (bandi) | `Source.cs`, `BandoSource.cs` |
| D7 | Un solo use case per l'intero flusso bandi (`ScrapeBandiPhaseOneHandler`); lettura, user-status, fonti, esclusioni vivono negli endpoint | `UseCases/` (8 handler, 6 sui casting) |
| D8 | Nessun Options pattern: configurazione letta con chiavi stringa | `ScrapeJob.cs:17,51`; `TelegramNotificationService.cs:20-21` |
| D9 | `ScrapeBandiPhaseOneHandler` registrato con factory manuale a 6 argomenti (ultimi due parametri opzionali `= null`) | `DependencyInjection.cs:98-105`; `ScrapeBandiPhaseOneHandler.cs:14-15` |

## 3. Modello di dominio

### 3.1 Entità principali

| Entità | Chiave | Campi rilevanti | Comportamento | Indici (`CastingRadarDbContext.cs`) |
|---|---|---|---|---|
| `CastingCall` | Guid | Title, SourceUrl, SourceName, Type, Region, Deadline, IsPaid, IsFavorite/IsApplied/IsHidden, ContentHash | factory `Create`, toggle favorite/hidden, `ComputeHash(title, sourceUrl)` SHA-256 | ContentHash unico; Type/Region come stringa |
| `Bando` | Guid | Title, IssuerName/Type, SourceName/Url, Deadline, Discipline, Role, ConfidenceScore, Status (stringa: Pubblicato/Da rivedere/Scaduto), UserStatus (stringa: Considerato/Escluso/null) | `Create`, `SetUserStatus`, normalizzazione UTC, hash `(title, issuer, sourceUrl)` | ContentHash unico |
| `BandoSource` | int | Name, Category ("P1 - …"), BaseUrl, Priority, IsOfficial, IsEnabled, Regione, LastRun* | `RecordRun`, `SetEnabled`, `SetBaseUrl`, `SetRegione` | Name unico |
| `Source` | int | Name, Region, Url, IsEnabled, LastScrapedAt, ErrorCount | `RecordSuccess/Error`, `SetEnabled` | Name unico |
| `TeatroContact` | int | TeatroName (= `BandoSource.Name` per convenzione, `TeatroContact.cs:268`), Regione, Website, Email, Phone, Address, Notes | `UpdateScrapeResult`, `ManualUpdate` | TeatroName unico, Regione |
| `BandoKeywordExclusion` | int | Word | `Create` normalizza in minuscolo | Word unico |
| `UserProfile` | int (fisso 1) | PreferredTypes[], PreferredRegions[], ScenicAge, Gender (default "female"), TelegramChatId | `CreateDefault` -> `Id = 1` (`UserProfile.cs:355`) | — |

Pattern uniforme: costruttore privato + factory statica + setter privati (es. `Bando.cs:29-31`). Nessuna classe base `Entity`, nessun `OwnerId`/`UserId` su alcuna entità.

### 3.2 Value Objects
Unico: `ScraperFilter` (record, `Domain/ValueObjects/ScraperFilter.cs`), usato sia come filtro di query sia come filtro di scraping. Enum: `CastingType`, `SourceRegion`, `NotificationChannel` (un solo valore `Telegram`; non referenziato dalle entità).

### 3.3 Domain Events
Nessuno nel codice.

### 3.4 Regole di business tracciate

| Regola | Dove |
|---|---|
| Dedup casting per `ContentHash(title, url)`; max 10 notifiche Telegram per run | `ScrapeAllSourcesHandler.cs:20,43-44,59` |
| Scraper disabilitato (a livello strategy o DB) viene saltato | `ScrapeAllSourcesHandler.cs:25,31` |
| Bando "artistico" se punteggio keyword positive meno penalità >= 0.10 e nessuna keyword hard-excluded | `ScrapeBandiPhaseOneHandler.cs:89-93`, `IsArtistic` |
| Dedup bandi per `ContentHash(title, issuer, url)`; esclusioni utente applicate su titolo+corpo | `Bando.cs:48,86-91`; `ScrapeBandiPhaseOneHandler.cs:135,170` |
| `isPublic` = categoria fonte contiene "P1" | `ScrapeBandiPhaseOneHandler.cs:160` (stringa magica) |
| `UserStatus` ammesso: null / Considerato / Escluso | `BandiEndpoints.cs:35-50` (validato nell'endpoint, non nel Domain) |
| I bandi scaduti restano in archivio (stato `Scaduto`) | `CODEX_CONTEXT.md:32` (regola dichiarata) |
| Fonti casting built-in non eliminabili, solo disattivabili | `SourceEndpoints.cs:70-71` |

Origine e approvazione di soglie e pesi: `[GAP — vedi sezione 7]` (domanda 6).

## 4. Funzionalità implementate

### 4.1 Use Cases/Commands/Queries

| ID | Nome | Tipo | Stato | Test |
|---|---|---|---|---|
| UC-01 | `GetCastingCallsHandler` | Query | Implementato | nessuno |
| UC-02 | `MarkAsFavoriteHandler` | Command | Implementato | nessuno |
| UC-03 | `MarkAsAppliedHandler` / `UnmarkAsAppliedHandler` | Command | Implementato | nessuno |
| UC-04 | `ToggleHiddenHandler` | Command | Implementato | nessuno |
| UC-05 | `UpdateUserProfileHandler` | Command | Implementato | nessuno |
| UC-06 | `ScrapeAllSourcesHandler` | Command | Implementato (in modifica da backend-dev) | 4 test; `HandleAsync_DisabledScraper_Skipped` FALLISCE (noto, non indagato) |
| UC-07 | `ScrapeBandiPhaseOneHandler` (P1/P2/P3 via range priorità) | Command | Implementato | 4 test su metodi privati via reflection (`ScrapeBandiPhaseOneHandlerCuratedTests.cs:10-19`) |
| — | Funzioni bandi senza use case (lista, user-status, fonti, esclusioni, plan, contatti teatri, stats) | Query/Command nell'endpoint | Implementato | nessuno |

### 4.2 Endpoint API esposti
Auth: con `Keycloak:Enabled=true` un middleware impone utente autenticato su tutto `/api` (`Program.cs:96-111`); non esiste `RequireAuthorization`, ruolo o claim usato negli endpoint. Con i default (`appsettings.json`, `Enabled=false`) tutto è anonimo. "Globale" = solo il gate globale quando Keycloak è attivo.

| Metodo | Path | Use Case / logica | Auth |
|---|---|---|---|
| GET | `/api/castings` | UC-01 | Globale |
| GET | `/api/castings/{id}` | repo diretto | Globale |
| POST | `/api/castings/{id}/favorite` | UC-02 | Globale |
| POST / DELETE | `/api/castings/{id}/applied` | UC-03 | Globale |
| POST | `/api/castings/{id}/hidden` | UC-04 | Globale |
| GET | `/api/sources` | repo + scraper | Globale |
| POST | `/api/sources/scrape-all` | UC-06 (rate limit "scrape") | Globale |
| POST | `/api/sources` | repo | Globale |
| DELETE | `/api/sources/{name}` | repo | Globale |
| PATCH | `/api/sources/{name}/enabled` | repo | Globale |
| PUT | `/api/sources/{name}` | repo | Globale |
| POST | `/api/sources/{name}/scrape` | UC-06 istanziato a mano (rate limit "scrape") | Globale |
| GET / PUT | `/api/profile` | repo / UC-05 | Globale |
| GET | `/api/stats` | repo | Globale |
| GET | `/api/bandi` (`userStatus`, `applyExclusions`) | repo diretto, filtro in memoria | Globale |
| GET | `/api/bandi/{id}` | repo | Globale |
| PATCH | `/api/bandi/{id}/user-status` | repo | Globale |
| GET | `/api/bandi/sources` | repo | Globale |
| PATCH | `/api/bandi/sources/{name}/enabled` | repo | Globale |
| PUT | `/api/bandi/sources/{name}` | repo | Globale |
| DELETE | `/api/bandi/sources/{id:int}` | repo | Globale |
| POST | `/api/bandi/sources/curated` | repo | Globale |
| POST | `/api/bandi/scrape-p1`, `scrape-p2`, `scrape-p3` | UC-07 (nessun rate limit) | Globale |
| GET / POST / DELETE | `/api/bandi/exclusions[/{word}]` | repo | Globale |
| GET | `/api/bandi/plan` | testo statico hardcoded (`BandiEndpoints.cs:210-265`) | Globale |
| GET / PUT / DELETE | `/api/teatri/contatti[/{name}]` | repo | Globale |
| POST | `/api/teatri/contatti/scrape` | `ITeatroContactScraper` (rate limit "scrape") | Globale |
| GET | `/api/teatri/regioni` | repo | Globale |
| GET | `/health` | HealthChecks | Anonimo (fuori da `/api`) |

Consistenza contratto src/ e frontend: ogni chiamata di `castingApi.ts` ha un endpoint corrispondente; i campi di `types.ts` (`Bando`, `BandoSource`, `CastingCall`, `TeatroContact`) coincidono con i DTO letti. Incongruenze minori: `castingApi.ts:98` non applica `encodeURIComponent` al nome fonte (gli altri sì); CORS ammette solo `GET, POST, PUT, DELETE` (`Program.cs:29`) mentre l'API espone PATCH (irrilevante con il proxy Vite same-origin; rilevante se SPA e API fossero su origini diverse: non verificato a runtime).

### 4.3 Funzionalità mancanti o stub

| Elemento | Stato | Evidenza |
|---|---|---|
| Scheduling scrape bandi | Assente (solo manuale) | `ScrapeJob.cs:38-40` |
| Rate limiter "api" (60/min) | Definito, mai applicato (nessun `RequireRateLimiting("api")`) | `Program.cs:44-50`; il commento `Program.cs:113` suggerisce il contrario |
| `CastingRadar:EnabledSources` | Config morta, mai letta | `appsettings.json`; grep su `src/` senza risultati |
| `UserProfile.TelegramChatId` | Salvato e validato ma mai usato: `TelegramNotificationService` legge ChatId e token da configurazione | `TelegramNotificationService.cs:20-21` |
| Parsing PDF / OCR dei bandi | Solo dichiarato nel "plan" statico; nessuna libreria PDF nei csproj | `BandiEndpoints.cs:219,230` |
| `GET /api/bandi/plan` | Stub (`Status: "Planning + API base"`) | `BandiEndpoints.cs:213` |
| `NotificationChannel` | Enum non usato | — |
| `frontend/src/pages/Bandi.tsx` (339 righe) | Codice morto: nessun import (`App.tsx` usa `BandiPhase3`) | grep import vuoto |
| Blocco `{false && (...)}` in `CastingCard.tsx:135` | Codice disattivato (stessa riga dell'errore lint noto) | — |
| Paginazione API | Assente: `GetAllAsync` carica tutto | `BandoRepository.cs:9-13`, `CastingRepository.cs:11-43` |
| Modulo CRM, `DataSource`, router, tema, sidebar | Non iniziati (previsti) | — |

## 5. Stato dei test

### 5.1 Copertura stimata
Non misurata (nessun report coverlet eseguito). Stima qualitativa dal conteggio: 22 attributi di test in 6 file.

| Progetto test | File (n. test) | Cosa copre |
|---|---|---|
| Domain.Tests | `BandoTests.cs` (1), `CastingCallTests.cs` (6) | factory/hash/toggle di 2 entità su 7 |
| Application.Tests | `ScrapeAllSourcesHandlerTests.cs` (4), `ScrapeBandiPhaseOneHandlerCuratedTests.cs` (4) | UC-06 (1 test rosso noto); helper privati di UC-07 via reflection |
| Infrastructure.Tests | `BaseBandoScraperDateTests.cs` (2), `TiconsiglioScraperTests.cs` (5: hash e `ScraperFilter`) | parsing date, hash, filtro |

Handler Application testati: 2 su 8. Endpoint Api testati: 0. Repository: 0. Frontend: 0 test (nessun framework di test in `package.json`). `Microsoft.AspNetCore.Mvc.Testing` è referenziato da `CastingRadar.Infrastructure.Tests.csproj` ma nessun file di test usa `WebApplicationFactory`.

### 5.2 Gap di test critici

| # | Gap | Rischio |
|---|---|---|
| T1 | Nessun test sugli endpoint (contratto, validazione, 4xx) | Rifacimento frontend e CRM poggiano sul contratto API |
| T2 | Nessun test su repository/DbContext (né SQLite in-memory né Postgres) | Nuove migrazioni CRM non verificate; doppio provider |
| T3 | `ScrapeBandiPhaseOneHandler` (598 righe) coperto solo su 2 metodi privati via reflection | Refactor verso connettori senza rete di sicurezza |
| T4 | Nessun test su UC-01..05 | Basso rischio per semplicità, ma nessuna rete |
| T5 | Nessun test frontend | Rifacimento completo senza regressione automatica |
| T6 | Test rosso `ScrapeAllSourcesHandlerTests.HandleAsync_DisabledScraper_Skipped` | In carico a backend-dev; non analizzato qui |

## 6. Valutazione di salute del progetto

### 6.1 Punti di forza ✅
1. Layering rispettato nei riferimenti: nessun ciclo, Domain senza dipendenze, endpoint che parlano solo con interfacce di Application (§2.2).
2. Entità con incapsulamento coerente (ctor privato + factory + setter privati, `Bando.cs:29-31`) e dedup via `ContentHash` con indice unico (`CastingRadarDbContext.cs:25,50`).
3. HTTP resiliente per gli scraper: retry/circuit breaker/rotazione UA (`ScraperHttpClientFactory.cs:25-47`); le classi base isolano gli errori (`BaseScraper.cs:37-48`).
4. Sicurezza di base presente: security headers (`Program.cs:78-90`), CORS con origini esplicite (`Program.cs:22-29`), rate limit sugli endpoint di scrape casting/contatti, escaping Markdown Telegram, nessuna disattivazione della validazione TLS (grep `DangerousAccept|ServerCertificate` senza risultati; conforme a `CLAUDE.md:111`).
5. Astrazione scraper già estendibile: `IBandoScraperStrategy.ScrapeAsync(BandoSource)` restituisce `Items + Error` (`IBandoScraperStrategy.cs:6-17`) e `BandoSource.RecordRun` traccia l'esito (`BandoSource.cs:149-156`).

### 6.2 Problemi critici 🔴
Nessun problema di sicurezza dimostrato dal codice letto. Problemi da risolvere o decidere prima dei prossimi cicli:

| # | Problema | Evidenza | Impatto |
|---|---|---|---|
| C1 | Dipendenze con advisory noti: AngleSharp 1.4.0 (moderata, GHSA-pgww-w46g-26qg; anche transitiva in Worker e Infrastructure.Tests); frontend `npm audit --omit=dev`: 4 high (vite 8.0.0-8.1.5 bypass `server.fs.deny` su Windows, postcss, nanoid, source-map-js; fix proposto da `npm audit fix`) | `dotnet list package --vulnerable`, `npm audit` (eseguiti il 2026-12-09) | AngleSharp parsa contenuti esterni non fidati; sfruttabilità non valutata. **PROBLEMA: coinvolgere security-guardian** |
| C2 | Nessuna identità utente nel modello dati; `UserProfile` singleton `Id=1`; Keycloak solo come gate globale | `UserProfile.cs:355`; nessun `OwnerId` nelle entità; `Program.cs:96-111` | Il CRM "predisposto per Keycloak multiutente" (`CLAUDE.md:92`) richiede una decisione di schema prima di creare le tabelle (§7 domanda 4) |
| C3 | Spec CRM (12 fasi) ed elenco fonti open data "verificate" citati in CLAUDE.md ma assenti dal repo | `docs/` contiene solo `superpowers/`, `ux/` | Impossibile derivare dominio CRM e contratto connettori senza inventare (§7 domanda 2) |

### 6.3 Miglioramenti consigliati 🟡

| # | Miglioramento | Evidenza |
|---|---|---|
| M1 | Estrarre da `ScrapeBandiPhaseOneHandler` scoring/inferenza (policy configurabile) e rimuovere `new HttpClient()` | `ScrapeBandiPhaseOneHandler.cs:17-93,438`; `ScrapeAllSourcesHandler.cs:130` |
| M2 | Portare la logica degli endpoint bandi/fonti/contatti in use case; filtri nel DB con paginazione | `BandiEndpoints.cs:22-31` |
| M3 | Options pattern per Telegram, intervallo, filtro default; rimuovere `EnabledSources` morto | `ScrapeJob.cs:17,51`, `appsettings.json` |
| M4 | Applicare il rate limiter "api" (definito, inutilizzato) e limitare `scrape-p1/p2/p3` | `Program.cs:44-50`, `BandiEndpoints.cs:149-177` |
| M5 | Allineare CORS (PATCH) e README (fonti, React 19, endpoint mancanti) | `Program.cs:29`, `README.md:3,12,159-173` |
| M6 | Usare `TelegramChatId` del profilo oppure rimuoverlo | `TelegramNotificationService.cs:20-21` |
| M7 | Spostare DTO/request degli endpoint in `Application/DTOs` | §2.3 D5 |
| M8 | Rimuovere `Bandi.tsx` e il blocco `{false && ...}` | §4.3 |
| M9 | Test: endpoint con `WebApplicationFactory`, repository su SQLite in-memory, eliminare la reflection sui metodi privati | §5.2 |

### 6.4 Debito tecnico noto 🟢

| # | Debito | Evidenza |
|---|---|---|
| L1 | `PendingModelChangesWarning` soppresso globalmente: nasconde derive modello/migrazione | `DependencyInjection.cs:33-36` |
| L2 | Migrazione automatica all'avvio sia in Api sia in Worker (possibile concorrenza); workaround per `42P07` con SQL concatenato (valore = ID migrazione, non input utente) | `Program.cs:75`, `Worker/Program.cs:19`, `DependencyInjection.cs:117-138` |
| L3 | Stringhe magiche: Category "P1/P2/P3", range priorità 1-4/10-19/20-99, Status/UserStatus come stringhe | `BandiEndpoints.cs:151,161,171`, `ScrapeBandiPhaseOneHandler.cs:96,160`, `Bando.cs:23,27` |
| L4 | `TeatroContact` collegato a `BandoSource` solo per nome (nessuna FK) | `TeatroContact.cs:268-269` |
| L5 | `SaveChanges` per ogni operazione di repository (nessuna Unit of Work); lo scrape bandi salva un record alla volta | `BandoRepository.cs:20-24`, `ScrapeBandiPhaseOneHandler.cs:175` |
| L6 | Abbinamento scraper e fonte per nome stringa | `ScrapeBandiPhaseOneHandler.cs:109`, `ScrapeAllSourcesHandler.cs:27,83` |
| L7 | Frontend: `BandiPhase3.tsx` 1079 righe con 42 `useState`; 354 righe con colori esadecimali in 11 file; `useCastingCalls` usato in 3 punti (App, Dashboard, Favorites) con fetch indipendenti; icone emoji | `BandiPhase3.tsx`, `App.tsx:23`, `Dashboard.tsx:41`, `Favorites.tsx:5` |
| L8 | Lint frontend: 2 errori noti (`App.tsx:27`, `CastingCard.tsx:135`); non indagati, in carico a backend-dev per indicazione dell'orchestratore | — |
| L9 | `keycloak-js` in `dependencies` ma caricato con import dinamico via variabile e vari `eslint-disable` | `keycloak.ts:28-30`, `package.json` |

## 7. Domande per il product owner

| # | Sezione in attesa | Domanda | Impatto se non risposta |
|---|---|---|---|
| 1 | §1.1 | Qual è l'obiettivo di business e chi sono gli utenti? Il README parla di "attrici italiane" (profilo di default `gender=female`), CLAUDE.md introduce il CRM di distribuzione per Penelope / Le mani. Radar e Distribuzione restano un unico prodotto? | Descrizione di progetto e priorità restano non verificate |
| 2 | §3.1, §6.2 C3 | Dove si trovano la spec del CRM (12 fasi, attività, referenti) e l'elenco delle fonti open data "verificate" citati in CLAUDE.md? Non sono nel repository. | Impossibile modellare dominio CRM e contratto connettori senza inventare |
| 3 | §4.3 | Lo scrape dei bandi (P1/P2/P3) deve essere schedulato dal Worker? Oggi è solo manuale via API. | Il livello connettori non può definire frequenze e scheduler |
| 4 | §3.1, §6.2 C2 | "Mono-utente ma predisposto per Keycloak multiutente": le nuove tabelle CRM devono avere subito una colonna proprietario (es. id utente Keycloak)? I dati esistenti (`UserProfile`, `IsFavorite`, `UserStatus`) vanno associati a un utente? | Decisione di schema costosa da correggere poi |
| 5 | §4.2, §6.4 | Come è distribuito in produzione (solo `docker-compose.yml`? host, reverse proxy/TLS)? Keycloak sarà attivo con quale realm/ruoli (nei config `myrealm` è un placeholder)? Esiste una CI/CD? Non c'è `.github` né altra pipeline nel repo. | Sicurezza di deploy non valutabile; security-guardian pre-deploy senza contesto |
| 6 | §3.4 | Chi ha definito e approva pesi, soglia 0.10 e parole hard-excluded dello scoring bandi (`ScrapeBandiPhaseOneHandler.cs:17-93`)? Sono tarati su dati reali? | Il refactor verso configurazione/connettori può alterare i risultati senza criterio di accettazione |
| 7 | §4.3 | Esiste una policy su ToS/robots.txt delle fonti scrapate (il client ruota gli User-Agent, `ScraperHttpClientFactory.cs:11-27`) e sulle licenze delle fonti open data da registrare nei connettori? | Rischio legale/operativo non quantificabile |
| 8 | §3.1 | I dati esistenti di `TeatroContacts` e `BandoSources` devono diventare Organizzazioni/Referenti del CRM (dedup per codice fiscale) o restano separati? Esistono dati di produzione da preservare? | Strategia di migrazione dati non definibile |
| 9 | §4.3 | Il Telegram ChatId deve venire dal profilo (UI Impostazioni) o dalla configurazione/ambiente? Oggi la UI lo salva ma le notifiche lo ignorano. | Comportamento atteso delle notifiche ambiguo |

Totale domande: 9.

## 8. Prossimi passi consigliati (lista ordinata per priorità)

Secondo il flusso di `CLAUDE.md` le 9 domande di §7 vanno portate al product owner prima di assegnare task di sviluppo. Le domande 2, 4 e 8 bloccano il CRM; 3, 6 e 7 i connettori; il rifacimento frontend dipende solo dalla 1.

1. **Sicurezza:** security-guardian valuta C1 (AngleSharp, vite/postcss/nanoid/source-map-js). `npm audit fix` modifica `frontend/` (proprietà frontend-dev), l'aggiornamento di AngleSharp `src/` (backend-dev).
2. **Chiudere i gap di §7** (priorità: 2, 4, 8, 3, 6) prima di progettare CRM e connettori.
3. **Rifacimento frontend** (primo nell'ordine approvato, `CLAUDE.md:100`):

| Esito | Evidenza |
|---|---|
| Agevola: tutte le chiamate HTTP passano da `request()` con token centralizzato | `castingApi.ts:6-32` |
| Agevola: contratto tipizzato separato dalla UI | `api/types.ts` |
| Agevola: componenti piccoli (<190 righe), pagine già separate per area | `components/*`, `pages/*` |
| Agevola: Tailwind 4 già installato; un solo file di variabili CSS da sostituire con i token | `package.json`, `index.css:5` |
| Agevola: riferimento visivo e palette approvati | `docs/ux/design-direction.md`, `docs/ux/mockup-teatrale.html` |
| Ostacola: navigazione a `useState`, nessun router, un solo URL | `App.tsx:12-22,85-88` |
| Ostacola: stile hardcodato (354 righe con esadecimali: BandiPhase3 169, Bandi 72, Settings 50, CastingCard 22, FilterPanel 12, index.css 8, Dashboard 8, App 5, Favorites 4, TimerButton 3, NotificationBadge 1); solo tema scuro; `index.css` ha 1 sola variabile (`--gold-dark`) | `App.tsx:47-65`, `index.css:5` |
| Ostacola: `BandiPhase3.tsx` 1079 righe / 42 `useState`, da decomporre durante il porting | `BandiPhase3.tsx` |
| Ostacola: stato duplicato: `useCastingCalls` in App (solo per i badge) + Dashboard + Favorites, 3 fetch indipendenti | `App.tsx:23-37`, `Dashboard.tsx:41`, `Favorites.tsx:5` |
| Ostacola: icone emoji, in contrasto con la direzione UX (lucide, niente emoji) | `App.tsx:15-18,52` |
| Ostacola: nessuna delle dipendenze approvate è installata (react-router, lucide-react, Radix, cmdk, @fontsource) | `package.json` |
| Ostacola: `Bandi.tsx` è codice morto (339 righe, 72 esadecimali): non portarlo | §4.3 |
| Ostacola: auto-refresh e `scrapeAll` accoppiati nel componente radice; intervallo in localStorage | `App.tsx:39-44`, `useAutoRefresh.ts:7-13,48` |
| Ostacola: top-level await di `initAuth()` prima del render | `main.tsx:7` |
| Ostacola: nessun test frontend, 2 errori lint pre-esistenti | `App.tsx:27`, `CastingCard.tsx:135` |

4. **Modulo CRM "Distribuzione"** (CRM Fase 1):

| Esito | Evidenza |
|---|---|
| Agevola: pattern entità (ctor privato, factory, setter privati) replicabile per Organizzazione/Referente/Trattativa/Attività | `Bando.cs:29-70` |
| Agevola: un solo `DbContext`, repository per aggregato, registrazione DI lineare | `CastingRadarDbContext.cs:11-17`, `DependencyInjection.cs:55-63` |
| Agevola: handler come classi semplici, endpoint per `MapGroup`, esempio con validazione | `UpdateUserProfileHandler.cs`, `ProfileEndpoints.cs:11-33` |
| Agevola: Keycloak già cablato lato API e client | `Program.cs:55-68`, `keycloak.ts` |
| Agevola: enum persistiti come stringa (adatto alle 12 fasi) | `CastingRadarDbContext.cs:51-52,59` |
| Ostacola: nessun concetto di utente/proprietario; `UserProfile` singleton | `UserProfile.cs:355`; §7 domanda 4 |
| Ostacola: Keycloak solo gate globale, nessun claim/ruolo usato, nessun `RequireAuthorization` | `Program.cs:96-111` |
| Ostacola: `TeatroContact` sovrappone Organizzazioni/Referenti (email, telefono, indirizzo, note) ed è legato a `BandoSource` solo per nome | `TeatroContact.cs:268-280`, `CastingRadarDbContext.cs:40-45` |
| Ostacola: nessuna base `Entity`/Domain Event (utile per storico fasi) né Unit of Work | §3.3, `BandoRepository.cs:20-24` |
| Ostacola: Status e UserStatus sono stringhe libere validate negli endpoint; le 12 fasi vanno modellate con enum/transizioni nel Domain per non replicare il pattern | `Bando.cs:23,27`, `BandiEndpoints.cs:46-47` |
| Ostacola: nessun client IMAP/email né supporto `.ics` nei csproj; invio automatico di email vietato | `*.csproj`, `CLAUDE.md:110` |
| Ostacola: `PendingModelChangesWarning` soppresso: nuove migrazioni CRM mancanti non verrebbero segnalate | `DependencyInjection.cs:33-36` |
| Ostacola: validazione input solo manuale, nessuna libreria di validazione | `ProfileEndpoints.cs:21-26`, `BandiEndpoints.cs:120-128` |
| Ostacola: Api e Worker migrano entrambi all'avvio | `Program.cs:75`, `Worker/Program.cs:19` |
| Ostacola: nessun test endpoint/repository (T1, T2) | §5.2 |

5. **Livello connettori / tabella `DataSource`**:

| Esito | Evidenza |
|---|---|
| Agevola: Strategy con risultato `Items + Error` e telemetria di run sul record fonte | `IBandoScraperStrategy.cs:6-17`, `BandoSource.cs:149-156` |
| Agevola: HttpClient nominato con Polly, rotazione UA, classe base riusabile | `ScraperHttpClientFactory.cs:42-47`, `BaseBandoScraper.cs:45-55` |
| Agevola: precedente di fonti guidate da DB senza codice dedicato (generiche/curate) | `ScrapeBandiPhaseOneHandler.cs:184-228` |
| Agevola: dedup per hash con indice unico | `Bando.cs:86-91`, `CastingRadarDbContext.cs:25` |
| Ostacola: già due tabelle-fonte (`Source`, `BandoSource`); `DataSource` sarebbe la terza, serve decidere se unificare | `Source.cs`, `BandoSource.cs`, `DependencyInjection.cs:56-62` |
| Ostacola: output specifico dei bandi (`ScrapedBandoItem`), senza provenienza né stato di verifica per dato; `Bando` ha solo SourceName/SourceUrl/CreatedAt | `IBandoScraperStrategy.cs:19-27`, `Bando.cs:12-24` |
| Ostacola: abbinamento scraper e fonte per nome stringa, nessuna chiave/tipo di connettore | `ScrapeBandiPhaseOneHandler.cs:109`, `ScrapeAllSourcesHandler.cs:27,83` |
| Ostacola: categorie e range di priorità come stringhe/costanti sparse; `isPublic` dedotto da `Category.Contains("P1")` | `BandiEndpoints.cs:151,161,171`, `ScrapeBandiPhaseOneHandler.cs:96,160` |
| Ostacola: handler monolitico (598 righe: orchestrazione, scoring, inferenza, fetch) con `new HttpClient()` senza Polly | `ScrapeBandiPhaseOneHandler.cs:17-93,438` |
| Ostacola: elenco fonti seminato dentro 15 migrazioni invece di dati gestibili | `Migrations/20260408153000_AddBandiPhase1.cs` e successive |
| Ostacola: Worker senza scrape bandi né scheduling per fonte; configurazione senza Options | `ScrapeJob.cs:17,38-40` |
| Ostacola: nessuna chiave naturale (codice fiscale) in alcuna entità per la dedup delle organizzazioni | `Domain/Entities/*` |
| Ostacola: scraper quasi non testati, handler testato via reflection | §5.2 T3 |
| Vincolo: "Never do" su dati commerciali inventati; i seed attuali sono solo `BandoSources` (nome, categoria, URL) | `CLAUDE.md:108-111`, migrazioni |

6. **Ordine tecnico suggerito** (coerente con `CLAUDE.md:100`): (a) prima del porting, rimuovere `Bandi.tsx` e sistemare i 2 errori lint; (b) test di contratto sugli endpoint esistenti (T1) a protezione del rifacimento; (c) prima del CRM, decisione sullo schema utente (domanda 4) e spec CRM (domanda 2); (d) prima dei connettori, decisione sull'unificazione `Source` / `BandoSource` / `DataSource`: è un cambiamento architetturale significativo, da presentare al product owner come opzione tramite l'orchestratore.
7. **Interventi backend a basso rischio** (backend-dev): M3, M4, M5, M6, M7 (§6.3).
8. **Rieseguire questa analisi (v1.1)** dopo la correzione del test rosso, la chiusura delle modifiche in corso su `ScrapeAllSourcesHandler.cs` e `BeCastingScraper.cs` e le risposte a §7.
