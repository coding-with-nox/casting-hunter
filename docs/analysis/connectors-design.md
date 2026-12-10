# Progetto tecnico — livello connettori fonti dati (`DataSource`)
**Generato da:** software-architect (agente) · **Data:** 2026-12-09 · **Versione:** 1.0 · **Stato:** Completo, con domande aperte (vedi §11)

**Input letti:** `docs/specs/2026-12-08-fonti-dati-ricerca.md`, `CLAUDE.md` (decisioni 2026-12-08, risposte §7 punti 3, 4, 6, 7, 8), codice in `src/` (Domain `Source`, `BandoSource`, `Bando`, `TeatroContact`; Application `ICastingScraperStrategy`, `IBandoScraperStrategy`, `ScrapeAllSourcesHandler`, `ScrapeBandiPhaseOneHandler`; Infrastructure `BaseScraper`, `BaseBandoScraper`, `ScraperHttpClientFactory`, `DependencyInjection`, `CastingRadarDbContext`, migrazioni; Worker `ScrapeJob`; Api `SourceEndpoints`, `BandiEndpoints`, `Program`), `frontend/src/api`, `useBandiFilters.ts`, test esistenti.

Convenzione: le parti marcate **Proposta** sono scelte di progetto non derivabili da codice/spec; quelle con `Qn` rimandano alle domande in §11. Nulla di quanto non verificato nella ricerca è dato per certo: va verificato dal worker del WP (campo "Da verificare").

---

## 0. Sintesi

1. Una tabella `DataSources` sostituisce `Sources` e `BandoSources`. `Name` resta il riferimento usato da `Bando.SourceName`, `CastingCall.SourceName`, `TeatroContact.TeatroName` (nessun FK oggi): non va rinominato.
2. Un connettore è un **produttore puro**: riceve un contesto (fonte, fetcher rispettoso, stato) e restituisce `IAsyncEnumerable<ConnectorItem>`. Non legge né scrive il DB. Normalizzazione, dedup, scoring, persistenza, provenienza e invio lead stanno in una pipeline comune (`DataSourceRunner`). Così i connettori sono file isolati e testabili con fixture.
3. Il rispetto delle regole (robots.txt, rate limit, UA, TLS) è imposto dal `PoliteFetcher`, non dal singolo connettore: ai connettori non viene dato `HttpClient`.
4. Gli scraper esistenti non vengono riscritti: due connettori "adattatore" (`legacy-bando`, `legacy-casting`) replicano esattamente il dispatch attuale degli handler. Lo scoring viene estratto in un `BandoScorer` configurabile, con test golden registrato PRIMA del refactor.
5. Per rendere il lavoro parallelo: **tutto lo schema DB, il DI, le interfacce, lo scheduler e la libreria comune sono in WP0** (un solo worker). I connettori sono scoperti per scansione assembly e portano i propri seed: nessun file condiviso da toccare (§9.2).
6. Scoperta importante: oggi il Worker **non schedula i bandi** (`ScrapeJob` esegue solo `ScrapeAllSourcesHandler`, cioè i casting); i bandi partono solo da `POST /api/bandi/scrape-p1|p2|p3`. La decisione §7.3 richiede di cambiarlo.
7. Scoperta importante: lo scoring baseline contiene `HardExcludedKeywords` = `gara`, `gare`, `appalto`, `appalti`, `fornitura`, `ict`, `hr`... Con la baseline, qualunque avviso ANAC/TED (gare d'appalto) viene scartato (`IsArtistic=false`, confidenza -0,60). I connettori di gare richiedono un profilo di scoring diverso (Q1).

---

## 1. Stato attuale rilevante (fatti dal codice)

| # | Fatto | Riferimento | Impatto sul design |
|---|---|---|---|
| F1 | Il Worker esegue solo i casting; intervallo globale `CastingRadar:ScrapingIntervalHours` (default 6), run immediato all'avvio | `Worker/ScrapeJob.cs:17-28`, `Api/appsettings.json` | Scheduler per fonte sostituisce `ScrapeJob`; staggering all'avvio |
| F2 | Il run bandi è sincrono nella request API, per fasce di `Priority` e prefisso `Category` (P1 1-4, P2 10-19, P3 20-99) | `Api/Endpoints/BandiEndpoints.cs:149-177` | `Category`/`Priority` restano campi di `DataSource`; i tre endpoint vanno preservati |
| F3 | Dispatch bandi: scraper dedicato per nome (`SourceName == BandoSource.Name`); altrimenti se `Category` non contiene "P3" usa `GenericTeatroBandoScraper`, altrimenti ricerca link regex nel codice del handler | `ScrapeBandiPhaseOneHandler.cs:109-120, 184-201` | Il connettore `legacy-bando` replica questo dispatch |
| F4 | Il handler contiene due cicli quasi identici (registrati / non registrati, ~80 righe duplicate) e `new HttpClient()` in Application (curated, righe 436-442) | idem | Si elimina con la pipeline; i fetch curated passano dal fetcher |
| F5 | Scoring: pesi in dizionari `static readonly` privati; base 0,48 ufficiale / 0,30 non ufficiale; +0,10 "concorso/selezione"; +0,05 ruolo; +0,04 disciplina diversa da "Spettacolo"; +0,03 scadenza; -0,60 hard-excluded; clamp 0,05-0,99; `IsArtistic` se positivi meno penalità >= 0,10; stato "Da rivedere" se confidenza < 0,78, ruolo nullo o disciplina "Spettacolo"; "Scaduto" se scadenza passata (`DateTime.UtcNow`) | `ScrapeBandiPhaseOneHandler.cs:17-93, 277-393` | Estrazione in config; clock da iniettare |
| F6 | `InferRole` prende il primo keyword in ordine di enumerazione di `HighSignalKeywords.Keys.Concat(MediumSignalKeywords.Keys)` | riga 332 | L'ordine è parte del comportamento: la config deve usare **array ordinati**, non dizionari (l'ordine di enumerazione del binder di `IConfiguration` non è garantito: da verificare nel test di invarianza) |
| F7 | Match per sottostringa (`Contains`): `gara` colpisce "garanzia", `ict` colpisce "predictions", `viola` e `violoncello` sommano entrambi | righe 89-93, 398-419 | Baseline da preservare così com'è; difetto noto da trattare solo con decisione esplicita (debito) |
| F8 | `IsPublic` = `Category` contiene "P1"; `InferIssuerType` usa sottostringhe del `Name`; confidenza base usa `IsOfficial` | righe 160, 289-304, 344 | `Category`, `IsOfficial`, `Name` restano input di scoring |
| F9 | Scraper (casting e bandi) usano `ScraperHttpClientFactory.NextUserAgent()` = rotazione di 5 UA browser; nessun controllo robots; retry Polly 3x e circuit breaker | `Http/ScraperHttpClientFactory.cs`, `BaseScraper.cs:19-26` | Conflitta con §7.7 "UA fisso e onesto, robots rispettato": per i legacy serve una fase transitoria (§2.4, Q3) |
| F10 | `Source` creata pigramente al primo run (`UpsertAsync`) o al primo toggle; gli scraper integrati senza riga DB non compaiono in tabella | `ScrapeAllSourcesHandler.cs:27-31`, `SourceEndpoints.cs:84-90` | Il seeder deve creare le righe mancanti per gli scraper registrati, altrimenti dopo la migrazione non verrebbero schedulati |
| F11 | Le notifiche Telegram dei casting hanno tetto 10 per run (intero run) | `ScrapeAllSourcesHandler.cs:20, 59` | Con run per fonte il tetto diventa per fonte (cambio di comportamento, segnalato) |
| F12 | Manual scrape API usa `ScraperFilter.Default`, Worker usa `CastingRadar:DefaultFilter`: oggi incoerenti | `SourceEndpoints.cs:41` vs `ScrapeJob.cs:49-55` | Con run eseguiti solo dal Worker il filtro diventa uno solo |
| F13 | `/api/sources` esiste già con semantica casting; il frontend lo usa (`getSources`, `/sources/{name}/enabled`, `/sources/scrape-all`, ...) e `/api/bandi/sources*` per i bandi | `castingApi.ts:67-98, 136-157` | Contratti legacy da preservare (§5.2) |
| F14 | `GET /api/bandi` restituisce tutti i bandi senza paginazione e filtra in memoria | `BandiEndpoints.cs:15-33` | Nuovi connettori aumentano il volume: raccomandato filtro/paginazione lato server (§10) |
| F15 | Il filtro attoriale esiste solo nel frontend: `onlyActorial` (default true) esclude `discipline` "Musica" e "Danza" | `useBandiFilters.ts:27-38` | Non riguarda i destinatari: `Destinatario` è un asse nuovo (§7) |
| F16 | `Bando.ContentHash` = SHA-256 di `title|issuer|sourceUrl` in minuscolo, indice unico | `Bando.cs:86-91`, `CastingRadarDbContext.cs:21-26` | Semantica invariata (compatibilità); si aggiunge una seconda chiave (§3.5) |
| F17 | Migrazioni scritte con tipi Postgres (`timestamp with time zone`) e SQL raw; produzione Postgres, sviluppo SQLite (`UsePostgres=false`) | `Migrations/*`, `appsettings.json`, `docker-compose.yml` | La migrazione dati deve usare SQL portabile e `ActiveProvider` per le parti Postgres; GAP: non verificato che la catena giri su SQLite (Q15) |
| F18 | I test esistenti accedono per reflection a metodi privati statici del handler (`ExtractDeadlineFromText`, `LooksCuratedAndArtistic`) | `ScrapeBandiPhaseOneHandlerCuratedTests.cs:9-18` | Spostando la logica, quei test vanno ripuntati (test-engineer) |
| F19 | CORS dell'API ammette solo GET/POST/PUT/DELETE, mentre il frontend usa PATCH | `Api/Program.cs:29` vs `castingApi.ts:72` | Rilevante solo cross-origin (dev); i nuovi endpoint evitano PATCH |
| F20 | Il CRM Fase 1 è in corso nel working tree (non committato): `Domain/Entities/Crm/CrmOrganization.cs` ha `CodiceFiscale`, `City`, `Province`, `Region`, `SourceUrl`, `SourceText`, `VerifiedAt`, `Reliability` (`DaVerificare` di default), `TeatroContactName`, `OwnerId`; esistono già la migrazione `20261209193404_AddCrmFase1` e modifiche a `CastingRadarDbContext` e allo snapshot | `git status`, `Crm/CrmOrganization.cs` | `ILeadSink` non dipende da questi dettagli (§8), ma i campi consentono una mappatura diretta; la migrazione di WP0 deve essere generata **dopo** `AddCrmFase1` sullo stesso snapshot |

---

## 2. Entità `DataSource`

### 2.1 Enum (Domain)

| Enum | Valori | Note |
|---|---|---|
| `DataSourceKind` | `Casting`, `Bando`, `Lead`, `PageMonitor` | Output primario. Un connettore `Bando` può emettere anche lead (`emitLeads` in options): PVL e TED |
| `ScheduleMode` | `Manual`, `Interval`, `Cron` | `Cron` richiede una libreria (Q5); WP0 implementa `Manual` e `Interval` |
| `RobotsPolicy` | `Respect`, `ReportOnly`, `Ignore` | `ReportOnly` = transitorio legacy (registra le violazioni, non blocca). `Ignore` richiede `RobotsExceptionReason` (Q6) |
| `UserAgentPolicy` | `Honest`, `Browser` | `Browser` richiede `UserAgentExceptionReason` (es. ANAC) |
| `RunStatus` | `Never`, `Running`, `Success`, `Partial`, `Error`, `Blocked`, `Skipped` | `Blocked` = robots.txt; `Skipped` = lease già occupato |
| `RunTrigger` | `Schedule`, `Manual`, `Startup` | |
| `Destinatario` | `Artista`, `Compagnia`, `Ente` | §7 |
| `Reliability` (esistente) | `DaVerificare`, `Verificato`, `NonAggiornato` | Non si crea un enum nuovo: si riusa `Domain/Enums/CrmEnums.cs` (`Reliability`), già presente nel working tree (CRM Fase 1, non ancora committato) con gli stessi tre valori della spec CRM |

### 2.2 Colonne

| Gruppo | Campo | Tipo | Note / invarianti |
|---|---|---|---|
| Identità | `Id` | int PK | Gli Id di `BandoSources` sono preservati |
| | `Name` | string(200) | Unico per `Kind` (indice `(Kind, Name)`): evita collisioni cross-tabella senza rinominare. **Immutabile** (è il riferimento da `Bando.SourceName` ecc.) |
| | `Kind` | enum string | |
| | `ConnectorType` | string(100) | Chiave del connettore (§3.1). Valori: `legacy-bando`, `legacy-casting`, e uno per connettore nuovo (§6) |
| | `Notes` | string? | Es. "API non documentata", esito verifica robots |
| Origine | `BaseUrl` | string? | http/https assoluto (compat `Source.Url`) |
| | `Region` | enum string | `Italy|Europe|International` (compat `Source.Region`, usato dal profilo utente) |
| | `Regione` | string? | Testo libero come oggi (valori reali: Toscana, Lazio, Lombardia, Emilia-Romagna, Sud, EU, International, null). Usato da `TeatroEndpoints` |
| | `Category` | string? | "P1 - ...", "P2 - ...", "P3 - ..." (input di `IsPublic` e dispatch F3) |
| | `Priority` | int | Ordinamento e fasce F2. Default 100 per non-bandi |
| | `IsOfficial` | bool | Input confidenza base |
| Schedulazione | `IsEnabled` | bool | |
| | `ScheduleMode` | enum | |
| | `IntervalMinutes` | int? | Obbligatorio se `Interval`; minimo `Scheduler:MinIntervalMinutes` (proposta 60) |
| | `CronExpression` | string? | Obbligatorio se `Cron` |
| | `NextRunAt` | datetime? | Calcolato dallo scheduler |
| | `ManualRunRequestedAt` | datetime? | Impostato dall'API, consumato dal Worker (§5.1) |
| Conformità | `LicenseName` | string? | Es. "CC BY-SA 4.0", "CC BY 4.0", "n.d." |
| | `LicenseUrl`, `LicenseNotes` | string? | Obblighi di attribuzione mostrati in UI |
| | `RobotsPolicy`, `RobotsExceptionReason` | enum, string? | Reason obbligatoria se `Ignore` |
| | `UserAgentPolicy`, `UserAgentExceptionReason` | enum, string? | Reason obbligatoria se `Browser` |
| | `MinDelayMs` | int? | Override del ritardo minimo per host |
| Configurazione | `OptionsJson` | text? | Parametri del connettore (CPV, filtro regione, profilo scoring, `defaultDestinatario`, `emitLeads`, limiti pagine...). Validati dal connettore (`ValidateOptions`), deserializzati rifiutando i membri sconosciuti |
| | `StateJson` | text? | Checkpoint scritto dal connettore tramite `ConnectorCheckpoint` (ultimo file ANAC elaborato, hash pagina, ETag) |
| Stato ultimo run | `LastRunAt` | datetime? | |
| | `LastSuccessAt` | datetime? | |
| | `LastRunStatus` | enum | |
| | `LastRunFound`, `LastRunEligible`, `LastRunNew` | int | Semantica legacy (Eligible = passa `IsArtistic`) |
| | `LastRunDurationMs` | int? | |
| | `LastRunError` | string?(200) | Messaggi legacy invariati: "HTTP 404", "Timeout", "Endpoint non raggiungibile" |
| | `ConsecutiveFailures` | int | Sostituisce `ErrorCount` (stessa semantica: azzerato al successo) |
| | `RunningSince`, `RunningBy` | datetime?, string? | Lease anti-sovrapposizione tra Worker e altri processi |
| Audit | `IsBuiltIn` | bool | Non eliminabile, solo disattivabile (oggi: scraper registrati, `SourceEndpoints.cs:70`) |
| | `CreatedAt`, `UpdatedAt` | datetime | |

Tabelle correlate (tutte create in WP0):

| Tabella | Scopo | Colonne chiave |
|---|---|---|
| `DataSourceRuns` | Storico run per la salute (ultimi 50 per fonte, purge nel runner) | `Id`, `DataSourceId` (FK cascade), `StartedAt`, `FinishedAt`, `Trigger`, `Status`, `Found`, `Eligible`, `New`, `Merged`, `Skipped`, `Error`, `DurationMs` |
| `CallRicorrenti` | Registro call ricorrenti (§6.10) | vedi §6.10 |
| `PageChangeEvents` | Eventi di cambio pagina | `Id`, `DataSourceId`, `Url`, `PreviousHash`, `NewHash`, `DetectedAt`, `ReviewedAt` |

Nuove colonne su `Bando` (provenienza, §3.6; tutte nullable per non rompere i dati esistenti):

| Colonna | Tipo | Note |
|---|---|---|
| `DataSourceId` | int? FK `SetNull` | Backfill da `SourceName` (Kind=Bando). `SourceName` resta denormalizzato (contratto DTO) |
| `ExternalId` | string? | Id stabile nella fonte (id avviso PVL, id SEDIA...) |
| `FetchedAt` | datetime? | Data del run che ha prodotto la riga |
| `Destinatario` | string? | §7 |
| `VerificationStatus` | string? | `Reliability`; righe esistenti = null (n/d) |
| `VerifiedAt` | datetime? | Null finché un umano non verifica |

Indice: unico filtrato su `(DataSourceId, ExternalId)` dove `ExternalId IS NOT NULL`. L'indice unico esistente su `ContentHash` resta.

### 2.3 Migrazione EF (una sola migrazione, in WP0)

Principi: nessuna perdita, ordine deterministico, SQL portabile, vecchie tabelle conservate.

Passi di `Up`:
1. Crea `DataSources`, `DataSourceRuns`, `CallRicorrenti`, `PageChangeEvents`; aggiunge le colonne a `Bandi`.
2. Copia `BandoSources` in `DataSources` mantenendo gli `Id`.
3. Copia `Sources` in `DataSources` con `Id = (MAX(Id di BandoSources, 0)) + ROW_NUMBER() OVER (ORDER BY Id)`. Gli Id dei casting non sono esposti dall'API (`SourceStatusDto` usa il nome).
4. Solo Postgres (`migrationBuilder.ActiveProvider` contiene "Npgsql"): riallinea la sequenza identity, `setval(pg_get_serial_sequence('"DataSources"','Id'), MAX("Id"))`. Senza, il primo INSERT dopo gli Id espliciti collide.
5. Backfill `Bandi.DataSourceId` con join su `Name` (Kind=Bando). Righe senza fonte (fonte cancellata) restano null.
6. Backfill `Bandi.Destinatario` (Q1): proposta `Artista` per le righe con fonte `Category` P1/P2, null per P3.
7. Rinomina `Sources` in `Sources_legacy` e `BandoSources` in `BandoSources_legacy` (non drop). Una migrazione successiva (`DropLegacySourceTables`) li elimina dopo la validazione, a carico della chiusura di WP-L1/WP-L2.

`Down`: ripristina i nomi e ricopia lo stato dalle righe `Kind` Casting/Bando; le righe di altri Kind si perdono (documentato nel commento).

Pre-controllo: nessuno è necessario per le collisioni di nome perché l'unicità è `(Kind, Name)`.

### 2.4 Mappatura campo per campo

**`BandoSources` in `DataSources`**

| Origine | Destinazione | Regola |
|---|---|---|
| `Id` | `Id` | Invariato |
| `Name` | `Name` | Invariato |
| `Category` | `Category` | Invariato |
| `BaseUrl` | `BaseUrl` | Invariato |
| `Priority` | `Priority` | Invariato |
| `IsOfficial` | `IsOfficial` | Invariato |
| `IsEnabled` | `IsEnabled` | Invariato |
| `Regione` | `Regione` | Invariato |
| (assente) | `Region` | `Regione='EU'` diventa `Europe`; `'International'` diventa `International`; altrimenti `Italy` (regola derivata dai valori seed osservati nelle migrazioni) |
| `LastRunAt` | `LastRunAt` | Invariato |
| `LastRunAt`, `LastRunError` | `LastSuccessAt` | = `LastRunAt` se `LastRunError IS NULL` |
| `LastRunFound`, `LastRunEligible`, `LastRunNew` | idem | Invariati |
| `LastRunError` | `LastRunError` | Invariato |
| `LastRunAt`, `LastRunError` | `LastRunStatus` | `Never` se `LastRunAt IS NULL`; `Error` se `LastRunError IS NOT NULL`; altrimenti `Success` |
| `LastRunError` | `ConsecutiveFailures` | 1 se errore, altrimenti 0 (il vecchio modello non contava) |
| (assente) | `Kind` | `Bando` |
| (assente) | `ConnectorType` | `legacy-bando` per tutte (il dispatch F3 resta nel connettore: nessuna lista di nomi nello SQL) |
| (assente) | `ScheduleMode`, `IntervalMinutes` | `Interval`; P1 = 1440, P2 = 10080, P3 = 10080 (**Proposta**, Q4; oggi i bandi non sono schedulati) |
| (assente) | `LicenseName` | null (nessun dato) |
| (assente) | `RobotsPolicy` | `ReportOnly` |
| (assente) | `UserAgentPolicy` | `Browser`, reason: "Legacy: UA browser pre-esistente, da riesaminare per fonte" |
| (assente) | `IsBuiltIn` | true |
| (assente) | `CreatedAt`, `UpdatedAt` | now |

**`Sources` in `DataSources`**

| Origine | Destinazione | Regola |
|---|---|---|
| `Id` | `Id` | Nuovo (vedi passo 3) |
| `Name` | `Name` | Invariato |
| `Region` | `Region` | Invariato (stringa) |
| `Url` | `BaseUrl` | Invariato (null ammesso) |
| `IsEnabled` | `IsEnabled` | Invariato |
| `LastScrapedAt` | `LastSuccessAt`, `LastRunAt` | Entrambi (il vecchio modello registrava solo i successi) |
| `ErrorCount` | `ConsecutiveFailures` | Invariato (stessa semantica) |
| `LastScrapedAt`, `ErrorCount` | `LastRunStatus` | `Error` se `ErrorCount>0`; `Success` se `LastScrapedAt` non nullo; altrimenti `Never` |
| (assente) | `Kind`, `ConnectorType` | `Casting`, `legacy-casting` |
| (assente) | `Category`, `Regione`, `IsOfficial`, `Priority` | null, null, false, 100 |
| (assente) | `LastRunFound/Eligible/New` | 0 |
| (assente) | `ScheduleMode`, `IntervalMinutes` | `Interval`, 360 (= valore di `ScrapingIntervalHours` in `Api/appsettings.json`) |
| (assente) | `RobotsPolicy`, `UserAgentPolicy` | come i bandi legacy |
| (assente) | `IsBuiltIn` | false in SQL (non si può sapere quali nomi corrispondono a scraper registrati); il seeder (§3.8) imposta true per i nomi degli scraper registrati |

**Righe mancanti:** per ogni `ICastingScraperStrategy` registrato senza riga (F10) il seeder crea la `DataSource` (`Kind=Casting`, `ConnectorType=legacy-casting`, `Region=scraper.Region`, `IsEnabled=true`, `IsBuiltIn=true`).

**Riferimenti per nome, invariati:** `Bando.SourceName`, `CastingCall.SourceName`, `TeatroContact.TeatroName` (il contratto `TeatroContact.TeatroName == BandoSource.Name` diventa `== DataSource.Name` con `Kind=Bando`).

**Test della migrazione (test-engineer, WP0):** database di test portato alla migrazione N-1 con righe campione (incluse una `Source` e una `BandoSource` omonime, una `BandoSource` con errore, una senza run), poi `Migrate` all'ultima; asserire riga per riga la tabella sopra, conteggi uguali, `Bandi.DataSourceId` valorizzato, sequenza riallineata (Postgres, se disponibile). Vedi Q15 per SQLite.

### 2.5 Compatibilità di compilazione (WP0)

Per tenere la solution compilabile e i test esistenti verdi alla fine di WP0 **senza** toccare la logica degli handler, `DataSource` espone temporaneamente i membri legacy: `Url` (alias di `BaseUrl`), `LastScrapedAt` (alias di `LastSuccessAt`), `ErrorCount` (alias di `ConsecutiveFailures`), `SetEnabled`, `SetUrl`, `SetBaseUrl`, `SetRegion`, `SetRegione`, `RecordSuccess`, `RecordError`, `RecordRun(found, eligible, new, error)`, factory `DataSource.CreateCasting(...)` / `CreateBando(...)`. I repository `ISourceRepository` e `IBandoSourceRepository` restano come interfacce e sono implementati su `DataSources` filtrando per `Kind`. Gli alias sono `[Obsolete]` e spariscono con WP-L1/WP-L2.

---

## 3. Contratti e pipeline

### 3.1 `IDataSourceConnector` (Application, namespace `CastingRadar.Application.Connectors`)

```csharp
public interface IDataSourceConnector
{
    string ConnectorType { get; }                 // stabile, immutabile: = DataSource.ConnectorType
    DataSourceKind Kind { get; }                  // output primario
    ConnectorOutputs Outputs { get; }             // [Flags] Bando | Lead | PageChange | Casting
    IReadOnlyList<DataSourceSeed> Seeds { get; }  // righe create dal seeder se mancanti
    void ValidateOptions(string? optionsJson);    // lancia ConnectorException(Config)
    IAsyncEnumerable<ConnectorItem> FetchAsync(ConnectorContext ctx, CancellationToken ct);
}

public sealed record ConnectorContext(
    DataSourceInfo Source,        // snapshot immutabile di DataSource (id, name, baseUrl, kind, optionsJson, ...)
    IPoliteFetcher Http,          // unico accesso alla rete
    TimeProvider Clock,
    DateTime? SinceUtc,           // LastSuccessAt, per run incrementali
    string? StateJson,            // checkpoint precedente
    RunTrigger Trigger,
    ILogger Logger)
{
    public T GetOptions<T>() where T : new();
}
```

Regole del contratto:
- Il connettore non usa `HttpClient`, `IHttpClientFactory`, DbContext, repository o sink.
- Non lancia per condizioni attese: lancia `ConnectorException(kind, message)` con `ConnectorFailureKind` tra `Http`, `Timeout`, `Tls`, `Blocked`, `Parse`, `Config`. Il runner traduce in `LastRunError` mantenendo i testi legacy ("HTTP 404", "Timeout", "Endpoint non raggiungibile").
- Eccezione dopo aver già emesso item: il runner chiude il run come `Partial` e conserva quanto già persistito.
- Streaming: i connettori ad alto volume (ANAC bulk) emettono solo item già filtrati; il runner persiste a lotti di 100 e fa `ChangeTracker.Clear()`.

### 3.2 Tipi di output

```csharp
public abstract record ConnectorItem;

public sealed record BandoCandidate(
    string Title, string SourceUrl, string BodyText,
    string? ExternalId = null, string? IssuerName = null, string? ApplicationUrl = null,
    DateTime? PublishedAt = null, DateTime? Deadline = null, string? Location = null,
    Destinatario? Destinatario = null, string? Discipline = null, string? Role = null,
    string? IssuerType = null) : ConnectorItem;        // superset di ScrapedBandoItem

public sealed record LeadCandidate(
    string Denominazione, string? CodiceFiscale, string? Comune, string? Provincia, string? Regione,
    string? SourceUrl, string? Website = null, string? Tipologia = null,
    string? ExternalId = null, string? OriginRef = null,
    IReadOnlyList<LeadSignal>? Signals = null) : ConnectorItem;

public sealed record LeadSignal(string Type, string Description, string? Reference, DateTime? Date);
                                                        // es. Type="GaraSpettacolo", Reference=CIG

public sealed record PageChange(
    string Url, string? PreviousHash, string NewHash, string? Title, bool IsBaseline) : ConnectorItem;

public sealed record CastingCandidate(CastingCall Call) : ConnectorItem;   // solo adattatore legacy-casting
public sealed record ConnectorCheckpoint(string StateJson) : ConnectorItem; // persistito in DataSource.StateJson
```

Scelte:
- `LeadCandidate` non contiene email/telefono: nessuna delle fonti verificate li fornisce e CLAUDE.md vieta di inventarli. Campi aggiuntivi sono additivi in futuro.
- I segnali (`LeadSignal`) portano il motivo per cui l'ente è un lead (gara CIG su CPV spettacolo, progetto OpenCoesione). Il CRM può mostrarli come nota/attività; non è obbligato.
- Persone fisiche: un `LeadCandidate` con codice fiscale di 16 caratteri viene scartato dal runner (conteggio `Skipped`) salvo `allowNaturalPersons=true` in options. La spec CRM chiede di "non raccogliere dati personali non necessari" (Q9).

### 3.3 Pipeline comune (`DataSourceRunner`, Application)

```
Worker -> DataSourceRunner.RunAsync(dataSourceId, trigger)
  1  acquisisci lease (UPDATE ... WHERE RunningSince IS NULL OR scaduto)  -> altrimenti Skipped
  2  risolvi connettore da ConnectorType (ConnectorRegistry); ValidateOptions
  3  crea PoliteFetcher con le policy della fonte
  4  await foreach item in connector.FetchAsync(ctx)
       BandoCandidate    -> BandoIngestor
       LeadCandidate     -> LeadBatcher (aggrega per CF nel run, lotti da 200) -> ILeadSink
       PageChange        -> PageChangeStore (PageChangeEvents + CallRicorrente.LastChange*)
       CastingCandidate  -> CastingIngestor
       ConnectorCheckpoint -> DataSource.StateJson
  5  chiudi: RecordRun, DataSourceRuns, NextRunAt, rilascia lease
```

Passi comuni, in ordine, per i bandi (`BandoIngestor`):
1. **Fetch rispettoso** (già a monte, §3.4).
2. **Parse**: responsabilità del connettore.
3. **Normalizzazione**: `CleanText` (spazi), titolo trim, URL accettato solo se assoluto `http/https` (come `TryAbsoluteUrl`), date convertite a UTC (`Bando.Create` già lo fa). HTML in testo è a carico del connettore (helper in `Common`; Application non ha AngleSharp).
4. **Esclusioni utente** (`BandoKeywordExclusion`) come oggi: se il testo contiene una parola l'item è scartato (non conta in `Eligible`).
5. **Scoring/classificazione** via `IBandoScorer` (§4.2): `IsArtistic`, ruolo, disciplina, confidenza, stato.
6. **Dedup** (§3.5).
7. **Persistenza** con provenienza (§3.6).

### 3.4 `IPoliteFetcher` e regole di rispetto

```csharp
public interface IPoliteFetcher
{
    Task<FetchResponse> GetAsync(Uri url, FetchOptions? o = null, CancellationToken ct = default);
    Task<FetchResponse> SendAsync(HttpRequestMessage request, FetchOptions? o = null, CancellationToken ct = default); // POST json/multipart
    Task<Stream> OpenReadAsync(Uri url, FetchOptions? o = null, CancellationToken ct = default);   // ResponseHeadersRead
    Task<string> DownloadToTempFileAsync(Uri url, long maxBytes, CancellationToken ct = default);   // per zip (§6.2)
}
public sealed record FetchResponse(int StatusCode, string? Body, IReadOnlyDictionary<string,string> Headers);
```

Comportamenti obbligatori (implementazione `PoliteFetcher` in Infrastructure, WP0):

| Regola | Dettaglio |
|---|---|
| robots.txt | Scarica e mette in cache per host (24 h, singleton). 4xx = consentito; 5xx/timeout = trattato come divieto (RFC 9309). Parser minimo proprio (User-agent, Allow/Disallow, `*` e `$`, match più lungo), nessuna nuova dipendenza (Q5). `Respect` blocca con `Blocked`; `ReportOnly` solo log; `Ignore` richiede reason |
| Crawl-delay | Se presente, `delay = max(MinDelayMs, crawl-delay)` con tetto 30 s |
| Rate limit | Ritardo minimo per host (`Scraping:MinDelayPerHostMs`, **Proposta** 2000) e un solo accesso concorrente per host, condiviso tra run concorrenti (throttle singleton) |
| User-Agent | `Honest`: `CastingRadar/<versione> (+<contatto>)` da `Scraping:UserAgent` (Q3). `Browser`: un solo UA fisso da `Scraping:BrowserUserAgent` (non più a rotazione). Il motivo dell'eccezione è nel seed |
| TLS | Nessuna eccezione alla validazione, mai. Un errore `AuthenticationException` diventa `ConnectorException(Tls)`, non ritentato (oggi `HandleTransientHttpError` ritenterebbe 3 volte) |
| Redirect | Massimo 5; ogni salto riverifica robots e destinazione |
| Destinazioni | Blocco di loopback/privati/link-local salvo allowlist in config (le URL fonte sono inseribili da utente: `POST /api/sources`, `/api/bandi/sources/curated`); vedi §10 |
| 429/503 | Rispetta `Retry-After` (tetto 1 h), poi `Error` |
| Dimensioni | Tetti per risposta (`MaxResponseBytes`, default per JSON 20 MB) e per download (`maxBytes`) |
| Timeout | `HttpClient.Timeout` 30 s come oggi per richieste normali; per stream/zip `ResponseHeadersRead` e scadenza complessiva `Scheduler:MaxRunMinutes` (**Proposta** 30) |
| Retry | Polly esistente per errori transitori (3 tentativi, 2/4/8 s), non per Tls/Blocked |

**Legacy:** gli scraper esistenti usano il client nominato `"Scraper"`. Il pipeline Polly del client viene esteso con un `DelegatingHandler` che applica le stesse regole leggendo la policy da un `ConnectorRunContext` ambiente (`AsyncLocal`); senza contesto è pass-through. Così i legacy ereditano rate limit/robots/UA senza modifiche al loro codice. Con `ReportOnly` e `Browser` il comportamento resta di fatto quello di oggi (Q3). Eccezione: i due punti che usano `new HttpClient()` (curated in `ScrapeBandiPhaseOneHandler`, generic in `ScrapeAllSourcesHandler`) passano dal client nominato in WP-L1/WP-L2, con timeout 30 s e retry Polly (differenza minore di comportamento di rete, dichiarata).

### 3.5 Deduplicazione

| Entità | Chiave | Regola |
|---|---|---|
| `Bando` | `ContentHash` (invariato, indice unico) | Come oggi: se esiste, skip. Compatibilità con tutti i dati presenti |
| `Bando` | `(DataSourceId, ExternalId)` se `ExternalId` presente | Seconda chiave, evita doppioni quando cambia il titolo. v1: insert-only (come oggi); aggiornamento su modifica (es. proroga scadenza) rimandato |
| `Bando` cross-fonte | non in v1 | PVL, TED, incentivi possono pubblicare lo stesso bando con URL diverse. Una chiave comune (es. CIG) non è verificata nella ricerca (Q12) |
| Organizzazioni (CRM) | 1. `CodiceFiscale` normalizzato; 2. `nome + comune` normalizzati | Applicata dall'implementazione di `ILeadSink` (§8). La funzione di normalizzazione è condivisa (`LeadKey` in Application, WP0) così connettori e CRM concordano |
| Lead nel run | per `CodiceFiscale` (o chiave nome+comune se assente) | `LeadBatcher` fonde i segnali dello stesso ente prima di chiamare il sink (ANAC bulk ha molti CIG per ente) |
| `PageChange` | confronto hash con `StateJson` | Il primo rilievo è `IsBaseline=true`, nessun evento |

`LeadKey.Normalize`: casefold, rimozione diacritici e punteggiatura, spazi collassati. Il codice fiscale: trim, maiuscolo, valido solo il formato (11 cifre oppure 16 alfanumerici); nessuna verifica del checksum in v1. Se il formato è errato il CF viene azzerato e si usa il fallback nome+comune.

### 3.6 Provenienza

Ogni elemento persistito conserva: fonte (`DataSourceId` + `SourceName`), `SourceUrl`, `ExternalId`, `FetchedAt` (clock del run), affidabilità (`DaVerificare` per tutti i dati da connettore) e `VerifiedAt` (null fino a verifica umana). Per i lead i dati arrivano al sink in `LeadSubmission`:

```csharp
public sealed record LeadSubmission(LeadCandidate Candidate, LeadProvenance Provenance);
public sealed record LeadProvenance(
    int DataSourceId, string DataSourceName, string? SourceUrl, DateTime FetchedAt,
    Reliability Reliability, DateTime? VerifiedAt, string? LicenseName);
```

### 3.7 Registrazione e scoperta

`AddConnectors()` (WP0, in `DependencyInjection.cs`) scansiona l'assembly Infrastructure e registra come scoped ogni classe concreta `IDataSourceConnector` e ogni `IConnectorModule` (`void Register(IServiceCollection)`, per i rari casi con servizi aggiuntivi). Un nuovo connettore **non richiede modifiche a file condivisi**.

### 3.8 Seeder

`DataSourceSeeder` (esegue dopo `MigrateAsync`, in API e Worker): per ogni `Seeds` dei connettori e per ogni strategia legacy registrata, inserisce la riga se manca `(Kind, Name)`. Non sovrascrive mai righe esistenti (le modifiche utente a URL/frequenza/abilitazione sopravvivono). È idempotente e sicuro con API e Worker concorrenti grazie all'indice unico (si ignora il conflitto).

---

## 4. Adattamento degli scraper esistenti e scoring

### 4.1 Adattatori

| Connettore | Sostituisce | Comportamento |
|---|---|---|
| `legacy-bando` | Cicli di `ScrapeBandiPhaseOneHandler` | Per la `DataSource`: se esiste `IBandoScraperStrategy` con `SourceName` uguale al `Name` lo invoca; altrimenti `Category` senza "P3" usa `GenericTeatroBandoScraper`, con "P3" usa `CuratedLinksBandoScraper` (logica spostata dal handler in Infrastructure, copiata senza modifiche, compresi `ExtractDeadlineFromText`, `LooksCuratedAndArtistic`, `EnglishCuratedKeywords` e i limiti 120 link / 20 pagine). Mappa `ScrapedBandoItem` in `BandoCandidate` 1:1; mappa `BandoScrapeSourceResult.Error` in `ConnectorException` con lo stesso testo |
| `legacy-casting` | `ScrapeAllSourcesHandler` | Per `Name` cerca `ICastingScraperStrategy` (rispetta `IsEnabled` della strategia); altrimenti, se `BaseUrl` valorizzato, `GenericLinksCastingScraper` (regex link spostata dall'handler). Emette `CastingCandidate`. `ScraperFilter` da `CastingRadar:DefaultFilter` |

`IBandoScraperStrategy.ScrapeAsync(BandoSource, ...)` passa a `DataSource` già in WP0 (modifica meccanica; `source.BaseUrl`/`source.Name` esistono con lo stesso nome). `BaseBandoScraper`, `BaseScraper`, i 9 scraper bandi, gli 8 scraper casting e `TeatroContactScraper` non cambiano logica.

`CastingIngestor` replica `ScrapeAllSourcesHandler`: dedup in-run per `ContentHash`, `ExistsByHashAsync`, `AddRangeAsync`, notifica Telegram con tetto 10. Il tetto diventa per run di fonte (F11).

`TeatroContacts` resta il dato grezzo (decisione §7.8); l'import in `CrmOrganization` usa `ILeadSink` con `OriginRef="TeatroContact:{Id}"` ed è a carico del modulo CRM (§8).

### 4.2 Scoring in configurazione, senza cambiare risultati

Componenti (Application, `CastingRadar.Application.Scoring`):

| Tipo | Contenuto |
|---|---|
| `BandoScoringProfile` | `HighSignal`, `MediumSignal`, `ReviewPenalty` come **liste ordinate** `{ keyword, weight }`; `HardExcluded` (lista); soglie: `ArtisticMinScore` 0,10; `BaseOfficial` 0,48; `BaseNonOfficial` 0,30; `ConcorsoBonus` 0,10 (parole "concorso", "selezione"); `RoleBonus` 0,05; `DisciplineBonus` 0,04; `DeadlineBonus` 0,03; `HardExcludedPenalty` 0,60; `ClampMin` 0,05; `ClampMax` 0,99; `PublishedMinConfidence` 0,78; curated: parole titolo (`bando`, `audizione`, `selezione`, `concorso`) ed `EnglishCuratedKeywords` |
| `IBandoScorer` | `Score(BandoScoringInput)` restituisce `BandoScoringResult(IsArtistic, Role, Discipline, Confidence, Status)`; `BandoScoringInput` = testo, `IsOfficial`, scadenza, nome profilo |
| `BandoClassifier` | `InferDiscipline`, `InferRole`, `InferIssuerType`, `InferIssuerName`: funzioni pure, logica invariata (restano nel codice: sono euristiche, non pesi) |
| Clock | `TimeProvider` iniettato (oggi `DateTime.UtcNow` in `InferStatus`) |

Dove vivono i valori: `src/CastingRadar.Infrastructure/Scoring/bando-scoring.baseline.json` (risorsa incorporata, unica fonte di verità, usata da API e Worker), sovrascrivibile da `CastingRadar:BandoScoring` in appsettings. Il codice non ha default numerici: se il profilo manca l'avvio fallisce con messaggio chiaro. Chiavi in minuscolo come oggi (il testo è reso minuscolo prima del `Contains` ordinale).

Profili: `baseline` (default, identico a oggi). Un profilo `opportunity` per ANAC/TED/SEDIA (senza `gara/appalto/...` in `HardExcluded`) è **proposto ma non definito**: contenuto da approvare (Q1). Selezione per fonte via `OptionsJson.scoringProfile`.

**Test di non regressione (obbligatorio, ordine fisso):**
1. *Prima di qualsiasi refactor* (WP-T0, test-engineer): un generatore una tantum esegue l'implementazione attuale su un corpus (almeno 150 casi) e salva `tests/CastingRadar.Application.Tests/Scoring/baseline-golden.json` (input con `IsArtistic`, ruolo, disciplina, confidenza, stato). Il corpus copre: ogni keyword high/medium/penalty, ogni hard-excluded e le sottostringhe note (F7: "garanzia", "ict"), `IsOfficial` vero/falso, "concorso"/"selezione", scadenze passate/future/assenti (relative a un clock fisso), combinazioni che superano o no 0,10 e 0,78, ordine di `InferRole`, esclusioni utente, tetti del clamp.
2. Il file golden è immutabile: il replay (harness) viene adattato ai nuovi tipi, i dati no. Ogni differenza è un fallimento.
3. Test di invarianza della configurazione: il JSON baseline contiene esattamente le chiavi, i pesi e l'**ordine** delle costanti originali (elenco duplicato nel test, scritto da fonte indipendente).
4. Confronto vecchio/nuovo: per una fonte fittizia (scraper falso) il handler vecchio e il runner nuovo producono le stesse righe `Bando` (titolo, issuer, tipo, ruolo, disciplina, score, stato, `ContentHash`).

---

## 5. Scheduler (Worker) e API

### 5.1 `DataSourceSchedulerService` (Worker), sostituisce `ScrapeJob`

| Aspetto | Progetto |
|---|---|
| Ciclo | Ogni `Scheduler:PollSeconds` (**Proposta** 30): seleziona le fonti `IsEnabled` con `NextRunAt <= now` (o `ManualRunRequestedAt` valorizzato), non in esecuzione (lease), ordinate per `Priority` |
| Concorrenza | `SemaphoreSlim(Scheduler:MaxConcurrentRuns)` (**Proposta** 2); un solo accesso per host grazie al throttle |
| Scope | Un `IServiceScope` per run (DbContext scoped) |
| Lease | `ExecuteUpdateAsync` condizionato: `RunningSince = now WHERE Id=@id AND (RunningSince IS NULL OR RunningSince < now - MaxRunMinutes)`; portabile su SQLite e Postgres; 1 riga aggiornata = lease ottenuto |
| Prossimo run | Successo: `now + IntervalMinutes`. Errore: `now + IntervalMinutes * min(2^(ConsecutiveFailures-1), 8)`, tetto 7 giorni. `Blocked`: almeno 24 h. TLS (es. incentivi.gov.it) è un errore ordinario: la fonte resta abilitata e ritenta a frequenza ridotta, si riprende da sola quando il certificato è rinnovato |
| Avvio | Niente "run immediato di tutto". Alla prima schedulazione `NextRunAt = now + jitter` con jitter in [0, min(Interval, 60 min)] (distribuisce il carico del primo deploy) |
| Esecuzione manuale | L'API non esegue: imposta `ManualRunRequestedAt` (§5.2); il Worker la rileva al ciclo successivo (circa 30 s). Evita richieste HTTP da minuti (zip ANAC) e mantiene un solo esecutore (Q18) |
| Config | `Scheduler:*` e `Scraping:*` in `appsettings.json` del Worker e dell'API; `CastingRadar:ScrapingIntervalHours` resta solo come valore di seed, documentato come deprecato |
| Cron | Solo con libreria approvata (Q5). Fino ad allora `Cron` è rifiutato dalla validazione |

### 5.2 API `/api/sources`

Nessun endpoint nuovo usa PATCH (F19). Tutto sotto `/api`, quindi coperto dal controllo auth esistente quando Keycloak è attivo.

**Nuovi endpoint**

| Metodo | Path | Descrizione |
|---|---|---|
| GET | `/api/sources?kind=&enabled=&status=` | Lista `DataSourceDto` (tutti i Kind se `kind` assente) |
| GET | `/api/sources/{id:int}` | Dettaglio con configurazione (licenza, policy, schedulazione, options) |
| GET | `/api/sources/health` | Riepilogo salute per fonte: `Ok`, `Stale` (ultimo successo oltre 2x intervallo), `Failing` (3 o più fallimenti consecutivi), `Blocked`, `Disabled`, `NeverRun`; calcolo in `DataSourceHealthEvaluator` (puro, testabile) |
| GET | `/api/sources/{id:int}/runs?take=20` | Storico `DataSourceRuns` |
| POST | `/api/sources/{id:int}/run` | Richiesta run manuale: `202 Accepted`; `409` se disabilitata o già in esecuzione. Il rate limit `scrape` esistente (3 ogni 10 min per IP) è troppo stretto con ~15 fonti: **Proposta** policy `source-run` dedicata (10 ogni 10 min) |
| PUT | `/api/sources/{id:int}` | Modifica: `isEnabled`, `baseUrl`, `scheduleMode`, `intervalMinutes`, `optionsJson`, policy e relative reason. Validazioni: URL http/https assoluto, intervallo non sotto il minimo, reason obbligatoria per `Ignore`/`Browser`, `ValidateOptions` del connettore |

**Endpoint esistenti preservati** (stesso contratto JSON, implementati su `DataSource`): `GET /api/sources` (additivo: i campi `name, region, url, isEnabled, lastScrapedAt, errorCount, hasCustomScraper` restano presenti; il frontend casting passa a `?kind=Casting`), `POST /api/sources`, `DELETE /api/sources/{name}`, `PATCH /api/sources/{name}/enabled`, `PUT /api/sources/{name}`, `POST /api/sources/scrape-all`, `POST /api/sources/{name}/scrape`; tutti i `/api/bandi/sources*` e `/api/bandi/scrape-p1|p2|p3` (stessi DTO `BandoSourceDto`/`BandoScrapeResultDto`). Questi ultimi restano sincroni (non usano `ManualRunRequestedAt`); sono deprecati e rimossi dopo la migrazione del frontend.

`DataSourceDto` (additivo ai campi legacy): `id, name, kind, connectorType, baseUrl, region, regione, category, priority, isOfficial, isEnabled, scheduleMode, intervalMinutes, cronExpression, nextRunAt, license{name,url,notes}, robotsPolicy, robotsExceptionReason, userAgentPolicy, userAgentExceptionReason, lastRun{at,status,found,eligible,new,durationMs,error}, lastSuccessAt, consecutiveFailures, isRunning, isBuiltIn, health, hasCustomScraper`.

Un percorso `/{name}` e un percorso `/{id:int}` coesistono: il vincolo `int` ha precedenza. Un nome fonte numerico puro non è consentito dalla validazione.

---

## 6. Catalogo connettori

Convenzioni valide per tutti: file in `src/CastingRadar.Infrastructure/Connectors/<Gruppo>/`; test in `tests/CastingRadar.Infrastructure.Tests/Connectors/<Gruppo>/`; fixture in `tests/CastingRadar.Infrastructure.Tests/TestData/Connectors/<nome>/`. "Da verificare" = non confermato dalla ricerca: il worker lo verifica a mano sulla fonte reale prima di scrivere il parser e registra l'esito nel seed (`Notes`).

Riepilogo:

| WP | `ConnectorType` | Output | Frequenza default (dalla ricerca) | UA | Licenza | Dipende da |
|---|---|---|---|---|---|---|
| WP1 | `anac-pvl` | Bando (+ Lead) | giornaliera | `Browser` (ANAC) | n.d. (BDNCP CC BY-SA) | WP0 |
| WP2 | `anac-bulk-cig` | Lead | mensile | `Browser` (ANAC) | CC BY-SA 4.0 | WP0 (CSV, CKAN) |
| WP3 | `anac-stazioni-appaltanti` | Lead | annuale | `Honest` (da verificare) | CC BY-SA 4.0 | WP0 (CSV, CKAN) |
| WP4 | `eu-sedia` | Bando | giornaliera | `Honest` | riuso dati UE | WP0 |
| WP5 | `ted-v3` | Bando (+ Lead) | settimanale | `Honest` | riuso dati UE | WP0 |
| WP6 | `incentivi-gov` | Bando | settimanale | `Honest` | CC BY 4.0 | WP0 + campione file (Q8) |
| WP7 | `giovanisi-wp` | Bando | giornaliera | `Honest` | n.d. | WP0 |
| WP8 | `opencoesione` | Lead | mensile | `Honest` | CC BY (dedotto) | WP0 |
| WP9 | `ckan-import` | Lead | manuale | `Honest` | varia per dataset | WP0 (CSV, CKAN) |
| WP10 | `page-monitor` | PageChange | per call (settimanale proposta) | `Honest` | n.d. | WP0 (schema) |
| L1 | `legacy-bando` (include inPA) | Bando | vedi §2.4 | `Browser` transitorio | - | WP0, WP-S, WP-T0 |
| L2 | `legacy-casting` | Casting | 360 min | `Browser` transitorio | - | WP0 |

inPA è già coperto da `InpaBandoScraper` (API `POST .../concorsi-smart/api/concorso-public-area/search-better`, quasi solo reclutamento) tramite `legacy-bando`: nessun WP separato.

### 6.1 WP1: ANAC Pubblicità a Valore Legale (`anac-pvl`)
- File: `Connectors/Anac/AnacPvlConnector.cs`, `AnacPvlModels.cs`.
- Endpoint (ricerca): `GET https://pubblicitalegale.anticorruzione.it/api/v0/avvisi-full-text-search?cpv=92312000&dataPubblicazioneStart=dd/MM/yyyy&dataPubblicazioneEnd=dd/MM/yyyy&page=0&size=50`; dettaglio `/api/v0/avvisi/{id}`.
- Options: `cpv[]` (iniziale 92312000), `nutsPrefix` (es. "ITI1"; filtro lato client su `luogo_nuts`/`luogo_istat`), `overlapDays` (2), `pageSize` 50, `maxPages`, `defaultDestinatario`, `emitLeads`, `scoringProfile`.
- Incrementale: `dataPubblicazioneStart = SinceUtc - overlapDays`; prima esecuzione: ultimi 90 giorni (**Proposta**).
- Output: `BandoCandidate` (ExternalId = id avviso); con `emitLeads`, un `LeadCandidate` per la stazione appaltante con segnale `GaraSpettacolo`.
- Rischi: API non documentata e già modificata (`/avvisi` ha smesso di accettare `cpv`), schema eForms variabile: parsing difensivo e rilevamento deriva (pagine con risultati ma 0 item riconosciuti: `Partial` con errore "schema non riconosciuto"); formato dei campi `luogo_*` non verificato; URL pubblica canonica dell'avviso non nota (Q13); con profilo `baseline` tutto scartato (Q1); serve UA browser (documentare in `UserAgentExceptionReason`); robots.txt non verificato.

### 6.2 WP2: ANAC bulk mensile (`anac-bulk-cig`)
- File: `Connectors/Anac/AnacBulkCigConnector.cs`, `AnacBulkCigModels.cs`.
- Fonte: `https://dati.anticorruzione.it/opendata/download/dataset/cig-{yyyy}/filesystem/cig_csv_{yyyy}_{MM}.zip` (~90 MB/mese, CSV `;`).
- Scelta tecnica: `ZipArchive` su stream di rete non seekable, per quanto noto, bufferizza tutto in memoria (da verificare in implementazione): **scaricare in file temporaneo** (`DownloadToTempFileAsync`, tetto `maxBytes`, `DeleteOnClose`) e leggere la voce CSV in streaming. Tetti anche sulla dimensione decompressa (difesa da zip bomb); non estrarre mai su disco usando il nome della voce (path traversal).
- Filtro in streaming su `cod_cpv` (prefisso 923, 79952000), `sezione_regionale`, `provincia` (options). Le colonne esatte non sono verificate oltre l'elenco della ricerca (cig, oggetto_gara, importo_lotto, data_pubblicazione, CF/denominazione amministrazione): leggere l'header reale e fissarlo nella fixture.
- Stato (`StateJson`): ultimo file elaborato; mese non ancora pubblicato (404): run `Success` con 0 item e nota, non `Error`. Tempistica di pubblicazione non nota (Q13).
- Output: `LeadCandidate` aggregati per CF con segnali per CIG (tetto segnali per ente, es. 20).
- Rischi: memoria/disco nel container (volume temporaneo da prevedere in `docker-compose.yml`, a carico di WP0), tempi (oltre 1 minuto), codifica CSV, CPV da confermare (Q7). UA browser come PVL.

### 6.3 WP3: ANAC stazioni appaltanti (`anac-stazioni-appaltanti`)
- File: `Connectors/Anac/AnacStazioniAppaltantiConnector.cs`, `...Models.cs`.
- Dataset `stazioni-appaltanti` (CSV ~13 MB, annuale). URL della risorsa non indicato: risolverla da CKAN (`package_show`: endpoint standard CKAN non verificato su questo host; `package_list` è verificato) tramite `CkanApi` di WP0.
- Output: `LeadCandidate` (anagrafica con CF). È la chiave di dedup delle organizzazioni; l'ordine rispetto ai lead ANAC bulk non è un requisito (il sink fonde per CF).
- Rischi: colonne CSV non verificate; volume (non noto) da limitare per regione/province in options per non popolare il CRM con enti irrilevanti (Q7).

### 6.4 WP4: EU Funding & Tenders (SEDIA) (`eu-sedia`)
- File: `Connectors/Eu/EuSediaConnector.cs`, `EuSediaModels.cs`.
- Endpoint: `POST https://api.tech.ec.europa.eu/search-api/prod/rest/search?apiKey=SEDIA&text=***&pageSize=50&pageNumber=N` con multipart `query` (`terms` su `type` 1,2,8; `status` 31094501,31094502; `frameworkProgramme` 43251814) e `languages=["en"]`. La mappatura 43251814 = Creative Europe è "dedotta" nella ricerca: da verificare. `apiKey` pubblica in options.
- Output: `BandoCandidate` (ExternalId dall'identificatore della call); `Destinatario` default `Compagnia` (Q2).
- Rischi: schema della risposta non descritto nella ricerca; il significato dei codici di stato non è indicato (non interpretarli); duplicazione con la fonte curata `Creative Europe MEDIA` (BandoSource 101): stessa call con URL diverse (Q12).

### 6.5 WP5: TED API v3 (`ted-v3`)
- File: `Connectors/Eu/TedConnector.cs`, `TedModels.cs`.
- Endpoint: `POST https://api.ted.europa.eu/v3/notices/search`, query esperta `classification-cpv IN (...) AND place-of-performance IN (ITI1)`. Campi richiesti (`fields`), paginazione e nomi del payload non indicati nella ricerca: da verificare sulla documentazione TED prima di scrivere il client.
- Output: `BandoCandidate` + `LeadCandidate` (`emitLeads`). Pochi risultati attesi (solo sopra soglia).
- Rischi: profilo scoring (Q1); duplicazione con PVL per gli stessi appalti (Q12).

### 6.6 WP6: incentivi.gov.it (`incentivi-gov`)
- File: `Connectors/It/IncentiviGovConnector.cs`, `IncentiviGovModels.cs`.
- Fonte: `https://www.incentivi.gov.it/open-data/incentivi/OpenData_Incentivi.csv` (o `.json`). **Il certificato TLS risultava scaduto il 2026-12-08: nessuna deroga alla validazione.** Il connettore mappa l'errore in `ConnectorException(Tls)` con messaggio "Certificato TLS non valido"; la fonte resta abilitata e in errore (§5.1) e riprende da sola.
- Rischio alto: poiché la fonte non è raggiungibile, la struttura del CSV/JSON non è stata verificata. Il WP non può scrivere il parser contro dati reali finché non si dispone di un campione (Q8). Fino ad allora il WP si limita a seed + gestione errore + test sull'errore TLS (handler che solleva `AuthenticationException`).
- Destinatari degli incentivi: non noti dalla ricerca; mappatura `Destinatario` da definire sul campione.

### 6.7 WP7: Giovanisì (`giovanisi-wp`), connettore pilota
- File: `Connectors/It/GiovanisiConnector.cs`, `GiovanisiModels.cs`.
- Endpoint: `GET https://giovanisi.it/wp-json/wp/v2/bando?per_page=100&_fields=id,date,link,title`; paginazione con header `X-WP-Total` e `page=N`.
- Output: `BandoCandidate` (ExternalId = `id`, `PublishedAt` = `date`, `Title` = `title.rendered` con entità HTML decodificate, `SourceUrl` = `link`). Con soli quei campi `BodyText` è povero: stato risultante "Da rivedere" e senza scadenza. Estendere `_fields` con contenuto/estratto è plausibile ma non verificato (Q13).
- È il più semplice (JSON piatto, nessuna autenticazione): consigliato come **primo connettore** per validare i contratti di WP0 (G1).

### 6.8 WP8: OpenCoesione (`opencoesione`)
- File: `Connectors/It/OpenCoesioneConnector.cs`, `OpenCoesioneModels.cs`.
- Endpoint: `GET https://opencoesione.gov.it/it/api/progetti/?format=json&tema=cultura-e-turismo&territorio=toscana-regione`, JSON paginato. Slug del territorio "da confermare"; campo/oggetto dei soggetti beneficiari non noto (potrebbe essere un endpoint distinto): da verificare.
- Output: `LeadCandidate` per ente beneficiario con segnale `ProgettoCoesione` (riferimento = codice progetto se presente).
- Rischi: beneficiari possibili persone fisiche: regola §3.2 (scarto CF a 16 caratteri); volume paginato (tetto `maxPages`); licenza "CC BY (dedotto)" da confermare.

### 6.9 WP9: Import CKAN (`ckan-import`)
- File: `Connectors/It/CkanImportConnector.cs`, `CkanImportModels.cs`.
- Fonti: `https://www.dati.gov.it/opendata/api/3/action/package_search?q=spettacolo%20toscana`; dataset `rt-luoghispett` su dati.toscana.it (CSV, risorsa in 404, dati fermi al 2023).
- Frequenza: `Manual`. Una `DataSource` per dataset, con options `resourceUrl|datasetId` e `columnMap` (nome, CF, comune, provincia, tipologia, sito) perché gli schemi sono eterogenei.
- Output: `LeadCandidate` (anagrafica teatri/albi).
- Rischi: risorse morte (404: errore `Http`, non crash), schemi variabili, "import manuale" ambiguo (esecuzione su richiesta oppure upload di file?) (Q10). Il design assume esecuzione su richiesta via `POST /api/sources/{id}/run`.

### 6.10 WP10: PageMonitor (`page-monitor`) e registro `CallRicorrente`
- File: `Connectors/Monitor/PageMonitorConnector.cs`, `PageHashNormalizer.cs`, `CallRicorrenteSeedData.cs` (+ file JSON di seed incorporato `call-ricorrenti.seed.json`), `Api/Endpoints/CallRicorrentiEndpoints.cs` (una riga in `Program.cs`, §9.2).
- Principio: una `DataSource` `Kind=PageMonitor` per URL da monitorare. Il connettore scarica la pagina, normalizza e calcola SHA-256, confronta con `StateJson`; emette `PageChange` (`IsBaseline=true` al primo rilievo, senza evento).
- Normalizzazione: AngleSharp (già in Infrastructure); testo visibile; rimozione di `script`, `style`, `noscript`; options `selector` (limita la regione hashata) e `ignoreSelectors`; whitespace collassato; fallimento esplicito se il testo risulta sotto `minTextLength` (pagine renderizzate via JavaScript producono un guscio vuoto e non sarebbero monitorabili). GET condizionale (`ETag`/`Last-Modified`) quando disponibili, per ridurre il carico.
- Fonti senza dati strutturati della ricerca: portale bandi Regione Toscana, MiC/DG Spettacolo, SIAE Per Chi Crea, ilsonar.it. Gli URL sono quelli presenti in tabella B o già nei seed delle migrazioni (`https://www.regione.toscana.it`, `https://www.perchicrea.it`, `https://www.ilsonar.it/infobandi.php?bando=visionari`, `https://spettacolo.cultura.gov.it/`). Per gli altri non esiste URL specifico nella ricerca: il seed non li inventa (Q11).
- Rischi: falsi positivi (contatori, date, banner cookie, token), pagine home invece della pagina della call (molti URL in tabella B sono home page: la rilevazione sarebbe rumorosa), JavaScript. Un cambiamento rilevato non significa "bando aperto": è un segnale da verificare.

**Entità `CallRicorrente`** (schema in WP0, repository/seed/endpoint in WP10)

| Campo | Tipo | Origine / regola |
|---|---|---|
| `Id` | int | |
| `Name` | string unico | Colonna "Call" |
| `Categoria` | string | Colonna "Cat." (contributo, rassegna, premio, festival, mobilità, residenza, distribuzione, premio/rassegna, ...) |
| `ApertureText` | string | Testo originale della colonna "Apertura tipica" (es. "feb→mar", "estate→ott") |
| `ApertureFromMonth`, `ApertureToMonth` | int? | Valorizzati solo se il testo è inequivocabile (mesi nominati); null per "primavera", "estate", "triennale", "n.d." |
| `Ricorrenza` | enum | `Annuale`, `AnniAlterni` (es. "lug (anni alterni)"), `Triennale`, `NonDefinita` |
| `IsStima` | bool | Testo contiene "(stima)" |
| `Url` | string? | Colonna URL; null se "n.d." o "-" |
| `ProgettoTarget` | enum | `Penelope`, `LeMani`, `Entrambi`, `NonSpecificato` (colonna "Adatta a": "entrambe" = `Entrambi`; "Penelope" = `Penelope`; "Le mani (under 30)" = `LeMani`; altri testi come "nuovo progetto under 35", "indiretto", "nuova produzione" = `NonSpecificato`) |
| `AdattaANote` | string? | Testo originale della colonna "Adatta a" |
| `DataSourceId` | int? FK `SetNull` | Fonte `PageMonitor` collegata, se ha URL |
| `LastCheckedAt`, `LastChangeDetectedAt` | datetime? | Aggiornati dal `PageChangeStore` |
| `VerifiedAt`, `Reliability` | datetime?, enum | Seed: `Reliability=DaVerificare`, `VerifiedAt=null` (la ricerca avverte: "date e importi da riverificare prima di ogni stagione") |
| `Notes`, `Origin` | string? | Origine = "ricerca 2026-12-08, tabella B" |

Seed: 22 righe: le 16 righe singole della tabella B più le 6 call elencate nelle due righe raggruppate (triennale: Residenze artistiche Regione Toscana, Boarding Pass Plus, FNSV under 35; n.d.: Toscana Terra Accogliente, Bottom-Up, Premio Tuttoteatro), una per nome. Il seeder inserisce solo i nomi mancanti e non sovrascrive mai modifiche utente. Per ogni call con URL crea la `DataSource` `PageMonitor` collegata, abilitata di default con intervallo settimanale (**Proposta**) e prima osservazione come baseline.

Endpoint (WP10): `GET /api/calls-ricorrenti` (con stato ultimo cambio), `PUT /api/calls-ricorrenti/{id:int}` (note, `VerifiedAt`, `Reliability`, `ApertureText`). Collocazione in UI e notifiche: Q11.

---

## 7. `Bando.Destinatario` e filtro attoriale

**Definizione (Proposta, Q1):**

| Valore | Significato proposto | Esempi dal catalogo |
|---|---|---|
| `Artista` | Persona fisica che si candida a titolo individuale | audizioni, concorsi per orchestra/coro (inPA, Gazzetta, teatri P2), premi under 30/35 |
| `Compagnia` | Compagnia/associazione/impresa di spettacolo | contributi, gare per servizi di spettacolo (PVL, TED), call Creative Europe, festival |
| `Ente` | Ente pubblico/locale/fondazione che riceve o gestisce risorse | avvisi rivolti a enti (da verificare sui dati di Giovanisì, OpenCoesione, incentivi) |
| null | Non classificato | righe storiche non backfillate |

Assegnazione: (1) `BandoCandidate.Destinatario` se il connettore lo sa; (2) altrimenti `OptionsJson.defaultDestinatario` della fonte; (3) altrimenti null. Nessuna inferenza testuale in v1.

**Impatto sul filtro attoriale esistente (F15):** `onlyActorial` (default true) filtra per *disciplina* (esclude Musica e Danza) ed è calcolato solo nel frontend (`useBandiFilters.ts:38`). Non cambia significato. `Destinatario` è un asse indipendente.

| Aspetto | Decisione |
|---|---|
| API | `BandoDto` guadagna `destinatario`, `dataSourceId`, `verificationStatus`, `verifiedAt`, `fetchedAt` (additivo). Nessun parametro server nuovo in v1 |
| Frontend | Nuovo filtro multi-selezione "Destinatario" in `BandiFilterBar`/`BandiFilterDrawer`; valori null mostrati come "Non classificato". **Default: nessun filtro attivo** per non nascondere i nuovi bandi (Compagnia/Ente) dalla lista attuale (Q1) |
| Interazione | Un bando con `Destinatario=Compagnia` e `Discipline="Spettacolo"` passa `onlyActorial` (che esclude solo Musica/Danza). Un contributo per compagnie di danza è escluso da `onlyActorial` come oggi: coerente col comportamento esistente ma da confermare come intento (Q1) |
| Scoring | `Destinatario` non entra nel punteggio; lo stato "Da rivedere" per `Discipline="Spettacolo"` (F5) riguarderà quasi tutti i bandi dei nuovi connettori (disciplina inferita dal testo): effetto da monitorare con il profilo `opportunity` |

---

## 8. Interazione col CRM: `ILeadSink`

Principio: i connettori non conoscono `CrmOrganization`. Il confine è un'interfaccia in Application, definita in WP0 e consegnata subito al backend-dev del CRM.

```csharp
public interface ILeadSink
{
    Task<IReadOnlyList<LeadUpsertResult>> UpsertManyAsync(
        IReadOnlyList<LeadSubmission> leads, CancellationToken ct = default);
}

public sealed record LeadUpsertResult(
    LeadOutcome Outcome,          // Created | Merged | Skipped | Conflict
    string? OrganizationRef,      // id opaco dell'organizzazione nel CRM
    string? Message);
```

Contratto per chi implementa (modulo CRM):

| Regola | Dettaglio |
|---|---|
| Match | 1) `CodiceFiscale` normalizzato (`LeadKey`); 2) altrimenti `nome + comune` normalizzati (`LeadKey`) |
| Crea | Nessun match: nuova organizzazione con `Reliability=DaVerificare`, fonte = `DataSourceName`/`SourceUrl`, data fonte = `FetchedAt`, data verifica = null |
| Fonde | Match: completa solo campi vuoti (es. CF su organizzazione trovata per nome); **non sovrascrive** mai campi modificati da un umano; aggiunge il riferimento di provenienza |
| Conflitto | Stesso nome+comune ma CF diverso: `Conflict`, nessuna fusione, da revisionare |
| Idempotenza | Rielaborare lo stesso lead (stesso `DataSourceId`+`ExternalId`/CF) non crea duplicati |
| Dati personali | Il sink può rifiutare CF di persone fisiche (`Skipped`) |
| Mappatura prevista (non vincolante, F20) | `Denominazione`→`Name`; `CodiceFiscale`→`CodiceFiscale`; `Comune/Provincia/Regione`→`City/Province/Region`; `Provenance.SourceUrl`→`SourceUrl`; `DataSourceName` e segnali→`SourceText`/`Notes`; `Reliability`→`Reliability`; `VerifiedAt`→`VerifiedAt`; `OriginRef="TeatroContact:{Id}"`→`TeatroContactName` |

Implementazioni:
- `NullLeadSink` (WP0): registra e conteggia, non persiste. Permette ai connettori di funzionare prima del CRM.
- `InMemoryLeadSink` (test, test-engineer).
- `CrmLeadSink` (modulo CRM, backend-dev del CRM, **fuori dai WP connettori**): `ILeadSink` verso `CrmOrganization`. Dipendenza: richiesta da WP2/WP3/WP8/WP9 solo per l'end-to-end, non per i test unitari.

Opzione alternativa (se il CRM non fosse pronto): una tabella di staging `LeadStaging` nel livello connettori, svuotata dal CRM. Non raccomandata: duplica il modello organizzazione. Poiché l'ordine deciso è CRM Fase 1 prima dei connettori, `ILeadSink` diretto è sufficiente.

Import `TeatroContact` verso CRM (decisione §7.8) usa lo stesso sink con `OriginRef="TeatroContact:{Id}"` e `CodiceFiscale=null`: responsabilità del CRM, non dei connettori.

---

## 9. Work package paralleli

### 9.1 Ordine e grafo

```
WP-T0 (golden scoring, test-engineer) ----------------------------+
WP0   0.1 domain > 0.2 schema+migrazione+compat > 0.3 contratti+Common [G1] > 0.4 runtime [G2] > 0.5 scheduler+API
        (un solo backend-dev, in sequenza)
Dopo G1 (contratti congelati): WP7, WP1, WP4, WP10 possono scrivere connettore + test unitari
Dopo G2 (runner disponibile):  WP-S (poi L1), L2, WP2, WP3, WP5, WP8, WP9, test end-to-end con runner
Dopo 0.5:                      WP-FE (può partire da G1 sul contratto di §5.2 con dati fittizi tipizzati)
WP6: bloccato da campione file (Q8)
WP-CRM-SINK (modulo CRM): indipendente, richiesto per l'end-to-end dei lead
```

Ondata consigliata: **1)** T0 + WP0; **2)** WP7 (pilota), WP1, WP4, WP10, WP-S; **3)** L1, L2, WP5, WP2, WP3, WP8, WP9, WP-FE; **4)** WP6.

Dipendenza di sequenza obbligatoria: T0, poi (WP0 e WP-S), poi L1. Il golden va registrato prima che WP0 modifichi la firma del handler.

### 9.2 Regole anti-conflitto

| File condiviso | Proprietario unico | Come lo evitano gli altri WP |
|---|---|---|
| `CastingRadarDbContext.cs`, `Migrations/*`, snapshot EF | WP0 | Tutte le tabelle (`CallRicorrenti`, `PageChangeEvents`, `DataSourceRuns`) e colonne sono in WP0: lo snapshot è un solo file e due migrazioni parallele lo farebbero confliggere. Un WP che scopre di aver bisogno di schema lo chiede a WP0. La migrazione `AddDataSources` va generata dopo `AddCrmFase1` (CRM Fase 1) e non prima che questa sia stabile, per non divergere dallo snapshot |
| `DependencyInjection.cs` | WP0 | Registrazione per scansione (§3.7) |
| Seed delle fonti | Ogni connettore (`Seeds`) | Nessun file seed centrale; il seeder (WP0) li raccoglie |
| `appsettings*.json` | WP0 | Le impostazioni per fonte stanno in `OptionsJson`, non in appsettings |
| `Api/Program.cs` | WP0; WP10 aggiunge una riga `app.MapCallRicorrentiEndpoints()` | Unico caso ammesso, in un blocco riservato |
| `frontend/src/api/types.ts`, `castingApi.ts` | WP-FE | I backend non li toccano |
| `tests/**/*.csproj` | WP0 (test-engineer) | Glob `TestData\**` impostato una volta; nessun WP aggiunge righe. Nota: oggi `TestData/ticonsiglio_listing.html` non risulta referenziato da codice o csproj (grep): verificare come viene caricato |

Esecutori: ogni WP è una coppia backend-dev (`src/**`) e test-engineer (`tests/**`); frontend-dev per WP-FE. Nessun WP modifica file di un altro WP.

### 9.3 Definition of Done valida per ogni WP connettore (WP1-WP10)

1. Modifica solo i file elencati nel WP; nessun file condiviso toccato (§9.2).
2. Implementa `IDataSourceConnector`; nessun uso di `HttpClient`/`IHttpClientFactory`/DbContext (test architetturale in WP0 che lo verifica per riflessione sui costruttori e per ricerca di `HttpClient` nei file `Connectors/**`).
3. Il seed dichiara: nome, Kind, licenza (nome/url/note), `RobotsPolicy`, `UserAgentPolicy` (eccezione `Browser` solo con reason non vuota), schedulazione, options di default, note con data di verifica del robots.txt dell'host. Il test architetturale verifica la completezza.
4. Test con fixture offline (nessuna rete): caso nominale, paginazione, pagina vuota, risposta malformata (`ConnectorException(Parse)`, non crash), filtri, mappatura campo per campo verso i candidati, campo assente = null (mai inventato), errori 403/404/429/5xx/TLS mappati in `ConnectorFailureKind`.
5. Test di idempotenza end-to-end (dopo G2): lo stesso fixture eseguito due volte tramite `DataSourceRunner` con repository in memoria: seconda esecuzione `New=0`.
6. Fixture catturate da risposte reali (troncate) dal worker, con controllo manuale documentato nel PR: esito di un run reale, verifica del robots.txt, campi "da verificare" confermati o corretti. La cattura richiede rete; i test no.
7. Quality gate (`dotnet build`/`dotnet test` su `CastingRadar.slnx`) verde. Nessuna dipendenza NuGet nuova senza approvazione (Q5).

Helper di test (WP0, test-engineer): `FixturePoliteFetcher` (mappa URL su file fixture, fallisce su URL non previsti, registra richieste, header e UA), `InMemoryLeadSink`, repository in memoria per `Bando`/`DataSource`, orologio fisso.

### 9.4 Dettaglio dei WP

**WP-T0: Golden dello scoring** (test-engineer, può partire subito)
- File: `tests/CastingRadar.Application.Tests/Scoring/BandoScoringGoldenGenerator.cs` (usa il handler attuale con fake dei repository), `Scoring/baseline-golden.json`, `Scoring/BandoScoringGoldenReplayTests.cs`.
- Dipende da: nulla.
- Accettazione: almeno 150 casi come §4.2; il file golden è generato dall'implementazione attuale e non modificato dopo; il replay passa sul codice attuale.

**WP0: Fondazione** (un solo backend-dev; test-engineer per i test di WP0). Dimensione: L.
- 0.1 Domain: `DataSource.cs`, `DataSourceRun.cs`, `CallRicorrente.cs`, `PageChangeEvent.cs`, enum (§2.1), modifiche a `Bando.cs` (campi §2.2, parametri opzionali in coda a `Create`, firma esistente invariata).
- 0.2 Persistenza: `CastingRadarDbContext.cs`, migrazione `AddDataSources` (+ Designer + snapshot), `DataSourceRepository`, `DataSourceRunRepository`, `IDataSourceRepository`; adattamento di `SourceRepository`/`BandoSourceRepository` su `DataSources`; compat §2.5; modifica meccanica di firme/tipi nei file che usano `Source`/`BandoSource` (handler, endpoint, DTO, `IBandoScraperStrategy` e relativi scraper, `TeatroContactScraper`, `ITeatroContactScraper`, `IGenericTeatroBandoScraper`) senza cambiare la logica. Rimozione delle entità `Source` e `BandoSource` dal modello EF.
- 0.3 Contratti e Common (gate G1): `Application/Connectors/*` (§3.1-3.6, `ConnectorRegistry`, `LeadKey`, `ILeadSink`, `NullLeadSink`, `DataSourceSeed`); `Infrastructure/Connectors/Common/*`: `CsvRecordReader` (RFC 4180, separatore configurabile, streaming), `CkanApi` (package_list/package_show/package_search e risoluzione URL risorsa), `HtmlText`, `ConnectorOptions` (JSON). Pubblicare il contratto ai WP successivi.
- 0.4 Runtime (gate G2): `PoliteFetcher`, `RobotsTxt`, `HostThrottle`, `PoliteHttpHandler` (legacy), `DataSourceRunner`, `BandoIngestor` (in WP0 delega a un adattatore che richiama la logica attuale; passa a `IBandoScorer` dopo WP-S), `LeadBatcher`, `PageChangeStore`, `CastingIngestor`, `DataSourceSeeder`, `DataSourceHealthEvaluator`, `AddConnectors()` in `DependencyInjection.cs`, `appsettings` (`Scheduler`, `Scraping`), volume temporaneo in `docker-compose.yml` per lo zip ANAC.
- 0.5 Worker/API: `Worker/DataSourceSchedulerService.cs` (sostituisce `ScrapeJob.cs`), `Api/Endpoints/DataSourceEndpoints.cs` (§5.2) e adeguamento di `SourceEndpoints.cs`/`BandiEndpoints.cs` ai nuovi repository, `Program.cs`.
- Accettazione: solution compila; tutti i test esistenti verdi (con i ritocchi meccanici); test della migrazione (§2.4); test unitari di `PoliteFetcher` (robots allow/deny/5xx, crawl-delay, rate limit con orologio fittizio, UA per policy, blocco redirect verso host privato, TLS non aggirabile: test che cerca `DangerousAcceptAnyServerCertificateValidator` e `ServerCertificateCustomValidationCallback` nel codice sorgente e fallisce se presenti); test del runner con connettore finto (successo, `Partial`, `Error`, lease occupato, checkpoint, conteggi); test dello scheduler con orologio fittizio (due fonti con frequenze diverse, backoff, manuale, jitter); test API per ogni endpoint di §5.2 incluse validazioni; test di compatibilità dei contratti legacy (stessi JSON).

**WP-S: Estrazione scoring** (dimensione M)
- File: `Application/Scoring/{BandoScoringProfile.cs, IBandoScorer.cs, BandoScorer.cs, BandoClassifier.cs}`, `Infrastructure/Scoring/{bando-scoring.baseline.json, ScoringConfiguration.cs}`, modifica di `ScrapeBandiPhaseOneHandler.cs` per usare lo scorer, ripuntamento dei riferimenti reflection nei test esistenti.
- Dipende da: T0, WP0 (0.2). Registrazione DI via `IConnectorModule` (WP0).
- Accettazione: replay golden 100% uguale; invarianza configurazione (incl. ordine); nessun numero di scoring rimasto nel codice; `TimeProvider` iniettato.

**WP-L1: Bandi legacy via pipeline** (include inPA)
- File: `Connectors/Legacy/LegacyBandoConnector.cs`, `CuratedLinksBandoScraper.cs` (logica spostata dal handler), modifica/riduzione di `ScrapeBandiPhaseOneHandler.cs` e dei tre endpoint `/api/bandi/scrape-p*` per delegare al runner mantenendo `BandoScrapeResultDto`; rimozione dei membri compat `BandoSource`.
- Dipende da: T0, WP0 (G2), WP-S.
- Accettazione: golden e confronto vecchio/nuovo (§4.2 punto 4) verdi; `inPA` produce gli stessi item da fixture; test su `ExtractDeadlineFromText`/`LooksCuratedAndArtistic` ripuntati alla nuova posizione; i tre endpoint restituiscono lo stesso formato; nessun `new HttpClient()` in Application.

**WP-L2: Casting legacy via pipeline**
- File: `Connectors/Legacy/LegacyCastingConnector.cs`, `GenericLinksCastingScraper.cs` (logica spostata da `ScrapeAllSourcesHandler`), riduzione di `ScrapeAllSourcesHandler.cs` a facciata del runner, `SourceEndpoints.cs` (`scrape-all`, `/{name}/scrape`).
- Dipende da: WP0 (G2).
- Accettazione: test equivalenti a `ScrapeAllSourcesHandlerTests` verdi (dedup, notifica, tetto 10 per fonte); un run con più fonti produce gli stessi `CastingCall` (stesso `ContentHash`) di prima.

**WP1-WP10** (§6): ciascuno con i propri file indicati, DoD §9.3 e questi criteri specifici.

| WP | Criteri specifici | Fixture (offline) |
|---|---|---|
| WP1 PVL | filtro `nutsPrefix`; finestra date incrementale e `overlapDays`; paginazione fino a pagina vuota o `maxPages`; deriva di schema = `Partial`; lead per ente con segnale; UA browser con reason nel seed | 2 pagine JSON reali troncate + pagina vuota + risposta con campo mancante |
| WP2 ANAC bulk | filtro CPV/regione in streaming senza caricare il file; mese 404 = `Success` con nota; checkpoint evita rielaborazione dello stesso file; tetti di dimensione; aggregazione per CF | zip generato in memoria dal test (CSV `;` con righe dentro/fuori filtro, virgolette, header reale); zip con voce oltre tetto |
| WP3 stazioni | risoluzione URL risorsa via CKAN; CF normalizzato; righe senza CF = chiave nome+comune | JSON `package_show` + CSV troncato |
| WP4 SEDIA | body multipart esatto (verifica nel fetcher finto), paginazione `pageNumber`, mapping a `BandoCandidate`, `defaultDestinatario` | 2 pagine JSON reali + vuota |
| WP5 TED | query esperta composta da options, paginazione, emissione lead | JSON reale troncato |
| WP6 incentivi | errore TLS = `ConnectorException(Tls)`, nessun retry, fonte resta `Error`; parser solo con campione (Q8) | handler che lancia `AuthenticationException`; campione quando disponibile |
| WP7 Giovanisì | `X-WP-Total` e paginazione; decodifica entità HTML nel titolo; `ExternalId` = id | 2 pagine JSON con header |
| WP8 OpenCoesione | paginazione con tetto; scarto CF persone fisiche; segnale progetto | pagina JSON reale troncata |
| WP9 CKAN | `columnMap` applicata; risorsa 404 = `Http`; `Manual` non schedulata dallo scheduler | CSV con codifica non UTF-8 + JSON CKAN |
| WP10 PageMonitor | baseline al primo run senza evento; cambio = `PageChange` e `PageChangeEvent`; stesso contenuto con timestamp diverso e `ignoreSelectors` = nessun cambio; pagina vuota = errore; seed 22 call idempotente, nessuna sovrascrittura di modifiche utente; mappatura "Adatta a" | due versioni HTML della stessa pagina |

**WP-FE: Frontend** (frontend-dev)
- File: `pages/SourcesPage.tsx` (rifatta come tabella unificata con tab per Kind), `components/sources/*` (badge salute, drawer storico run, form frequenza/policy, scheda licenza), `hooks/useDataSources.ts`, `api/types.ts` e `api/castingApi.ts` (additivo; `getSources` con `?kind=Casting`), filtro Destinatario in `components/bandi/BandiFilterBar.tsx`, `BandiFilterDrawer.tsx` e `hooks/useBandiFilters.ts`, blocco provenienza (fonte, data rilevazione, affidabilità, verifica) in `components/bandi/BandoDetailDrawer.tsx`, etichette in `lib/bandi-format.ts`. Stile solo con i primitive `components/ui/*` e i token del tema.
- Dipende da: contratto §5.2 e §7 (può partire da G1); integrazione reale dopo 0.5.
- Accettazione: `npm run build` e `npm run lint` verdi; la lista mostra stato di salute, ultimo run, prossimo run, licenza; azioni abilita/disabilita, modifica frequenza, "esegui ora" (stato in attesa fino al run, con polling); `/fonti` mostra un errore leggibile per `Blocked`/`Tls`; filtro Destinatario con "Non classificato"; nessuna dipendenza nuova. Una vista per `CallRicorrente` è opzionale e dipende da Q11.

**WP-CRM-SINK** (backend-dev del CRM, fuori da questo piano): `CrmLeadSink : ILeadSink` secondo il contratto di §8, con test su match per CF, fallback nome+comune, conflitto, fusione senza sovrascrivere campi umani, idempotenza.

---

## 10. Rischi trasversali e osservazioni

| Rischio | Gravità | Mitigazione |
|---|---|---|
| Scoring baseline scarta tutte le gare (F5, F7) | Alta per i connettori di gare | Profilo `opportunity` da approvare (Q1); fino ad allora le fonti PVL/TED producono solo lead se `emitLeads` |
| UA/robots dei legacy cambierebbero i risultati se applicati subito (F9) | Media | `ReportOnly` + `Browser` transitori per le righe migrate; passaggio a `Respect`/`Honest` per fonte dopo osservazione dei log (Q3) |
| Migrazione dati con identity Postgres e SQLite | Media | `setval`, test migrazione, vecchie tabelle rinominate e non cancellate; verifica catena su SQLite (Q15) |
| API non documentate (PVL) e fonti con TLS scaduto | Media | Rilevamento deriva schema, stato `Partial/Error` visibile in `/fonti`, backoff, nessuna deroga TLS |
| Volume dei bandi senza paginazione server (F14) | Media | Raccomandazione: filtro/paginazione lato server su `GET /api/bandi` prima di attivare PVL/TED/SEDIA a regime (fuori da questo piano; Q16) |
| URL sorgente inseribili dall'utente e scaricate dal server (SSRF), già oggi (`POST /api/sources`, `/api/bandi/sources/curated`) | Media (homelab privato, Keycloak futuro) | Blocco IP privati/loopback/link-local nel `PoliteFetcher` con allowlist in config. Consigliato un controllo di security-guardian sul design del fetcher |
| Zip/CSV non attendibili (ANAC bulk) | Media | Tetti di dimensione compressa/decompressa, nessuna estrazione per nome voce, parser streaming con limite di riga |
| Dati personali nei lead (OpenCoesione) | Media | Scarto CF a 16 caratteri di default; decisione esplicita per cambiarlo (Q9) |
| Doppioni tra fonti diverse (PVL/TED; SEDIA/`Creative Europe MEDIA`) | Bassa-media | Non risolti in v1; chiave comune da verificare (Q12) |
| Licenze CC BY-SA 4.0 (ANAC) | Da confermare | Registrate e mostrate in `/fonti`; l'impatto legale su un'app privata va confermato (Q14) |
| Notifiche Telegram con tetto per fonte anziché per run (F11) | Bassa | Dichiarato; configurabile |
| Falsi positivi di PageMonitor | Media | `selector`/`ignoreSelectors`, `minTextLength`, evento "da verificare" mai "aperto" |

---

## 11. Domande per il product owner (gap)

| # | Sezione | Domanda | Impatto se non risposta |
|---|---|---|---|
| Q1 | §4.2, §7 | (a) Le gare d'appalto ANAC/TED devono comparire nell'elenco Bandi o solo generare lead? (b) Approvate un profilo di scoring `opportunity` (senza `gara/appalto/fornitura` tra gli esclusi) e chi ne definisce i pesi? (c) Definizione di `Artista/Compagnia/Ente` come in §7? (d) Backfill dei bandi esistenti (Artista per P1/P2, null per P3) e filtro Destinatario senza default attivo? (e) `onlyActorial` deve continuare a escludere Musica/Danza anche per bandi a compagnie? | WP1/WP5 producono solo lead o nulla; il filtro resta ambiguo |
| Q2 | §6.4 | Il destinatario predefinito dei bandi UE (Creative Europe) è `Compagnia` oppure `Ente`? | `defaultDestinatario` resta null |
| Q3 | §3.4, §2.4 | Va bene la fase transitoria per i legacy (UA browser fisso e robots in sola segnalazione) con passaggio per fonte dopo osservazione? Quale contatto inserire nell'UA onesto (`CastingRadar/x (+contatto)`)? | Se si applica subito la regola completa i legacy potrebbero smettere di funzionare (risultati cambiati); senza contatto non si può avviare l'UA onesto |
| Q4 | §2.4 | Frequenze di default per i bandi legacy: P1 giornaliera, P2/P3 settimanale (oggi i bandi non sono schedulati). Confermate? | Valori proposti applicati a tutte le fonti migrate |
| Q5 | §3.4, §5.1 | Dipendenze NuGet: approvate per cron (es. Cronos), parser robots.txt, lettore CSV? Default del progetto: nessuna (implementazioni interne, cron non supportato) | Con "nessuna": `ScheduleMode=Cron` non disponibile |
| Q6 | §3.4 | Se un host (es. ANAC) vieta con robots.txt il path delle API, è ammessa un'eccezione documentata `Ignore` per open data ufficiali, oppure la fonte resta `Blocked`? CLAUDE.md cita solo l'eccezione sul User-Agent | Un connettore potrebbe risultare inutilizzabile |
| Q7 | §6 | Perimetro geografico e CPV da monitorare: solo Toscana (NUTS ITI1) o tutta Italia? Lista CPV (la ricerca indica 92312000, 923*, 79952000; per TED "classification-cpv IN (...)" non è elencata) | Valori proposti dalla ricerca; per TED lista mancante |
| Q8 | §6.6 | Potete fornire un campione di `OpenData_Incentivi.csv`/`.json` scaricato (la fonte ha il certificato scaduto: non aggiriamo la validazione)? | WP6 limitato a seed + gestione errore |
| Q9 | §3.2 | I lead con codice fiscale di 16 caratteri (persone fisiche) vanno sempre scartati? | Default: scartati |
| Q10 | §6.9 | "Import manuale CKAN" significa esecuzione su richiesta (design) o caricamento file CSV dall'utente? | Se upload servono un endpoint e una UI aggiuntivi |
| Q11 | §6.10 | (a) Dove si mostra il registro `CallRicorrente` (calendario bandi? CRM?) (b) Il cambio pagina deve generare una notifica (Telegram) o basta il badge in `/fonti`? (c) Per le fonti senza URL specifico (portale bandi Regione Toscana, MiC/DG Spettacolo) quale pagina monitorare? Gli URL in tabella B sono quasi tutte home page | WP10 senza UI; seed senza quelle fonti |
| Q12 | §3.5 | Esiste una chiave comune (CIG o altro) tra PVL, TED e incentivi per la dedup cross-fonte? Mantenere sia `Creative Europe MEDIA` (curata) sia SEDIA? | Doppioni tra fonti in v1 |
| Q13 | §6 | Da verificare sulle fonti reali (non nella ricerca): URL pubblica di un avviso PVL; tempistica di pubblicazione del file mensile ANAC; `package_show` sul portale ANAC; campi `luogo_*`; payload TED (`fields`, paginazione); campi/endpoint beneficiari di OpenCoesione; campo contenuto nel WP REST di Giovanisì | Il worker del WP li verifica; se non è possibile il WP si ferma |
| Q14 | §10 | Le licenze CC BY-SA 4.0 (ANAC) comportano obblighi nel vostro uso (app privata in homelab, nessuna ridistribuzione)? | Solo registrazione/attribuzione in UI |
| Q15 | §2.3 | Su quale DB va validata la migrazione (SQLite dev, Postgres di docker-compose)? La catena attuale (tipi `timestamp with time zone`) è verificata su SQLite? | Rischio di test non rappresentativi |
| Q16 | §10 | Autorizzate di includere nel piano la paginazione/filtri lato server di `GET /api/bandi`? | Lista lenta con molte fonti |
| Q17 | §3.6 | `Bando.Importo`/CPV vanno persistiti? E la provenienza (`DataSourceId`, `FetchedAt`) va estesa anche a `CastingCall`? (v1: no a entrambi; l'importo va nel testo) | Informazione utile ma non strutturata |
| Q18 | §5.1 | Va bene che il run manuale sia asincrono (esegue il Worker entro circa 30 s) anziché sincrono nella richiesta? In sviluppo il Worker deve essere avviato | Alternativa: run sincrono nell'API, sconsigliato per ANAC bulk |

---

## 12. Report analisi puntuale

### Punti di forza
- Gli scraper esistenti sono già dietro interfacce (`ICastingScraperStrategy`, `IBandoScraperStrategy`) e hanno basi comuni: l'adattamento a connettori non richiede di toccarne la logica.
- `Bando.ContentHash` con indice unico e il pattern di dedup per hash sono riusabili senza migrazione dei dati.
- Il pipeline Polly e `IHttpClientFactory` esistono già: la politica di rispetto si innesta come handler.
- La decisione di unificare le fonti e le regole di scraping rispettoso sono già prese e registrate in CLAUDE.md.

### Problemi critici
- Nessun problema critico di sicurezza. Non è emerso nulla che richieda `PROBLEMA: coinvolgere security-guardian`; il design del `PoliteFetcher` (blocco IP privati, redirect, zip) è comunque da far rivedere (§10).
- Bloccante funzionale: lo scoring baseline scarta per costruzione le gare d'appalto (F5/F7) e i bandi non sono schedulati (F1). Entrambi sono risolti dal design ma Q1 e Q4 vanno risolte prima di WP1/WP5.

### Miglioramenti consigliati
- Eliminare la duplicazione nel handler bandi e i `new HttpClient()` in Application (F4) tramite WP-L1/WP-L2.
- Paginazione e filtro lato server su `GET /api/bandi` (F14).
- Ripuntare i test che usano reflection su metodi privati (F18).
- Allineare CORS (PATCH) o evitare PATCH (F19).

### Suggerimenti di lungo periodo
- Aggiornamento dei bandi su modifica (proroghe) tramite `(DataSourceId, ExternalId)`.
- Dedup cross-fonte con chiave comune (CIG) se verificata.
- Frequenza adattiva per `CallRicorrente` (più alta nella finestra di apertura).
- Correggere il match per sottostringa dello scoring (F7) con decisione esplicita e nuovo golden.
- Estendere la provenienza a `CastingCall`.

### Prossimi passi consigliati
1. Portare a PO le domande di §11 (in particolare Q1, Q3, Q4, Q5, Q18).
2. Consegnare subito `ILeadSink`/`LeadSubmission` (§8) al backend-dev del CRM.
3. Avviare WP-T0 (golden scoring) e WP0 in sequenza; congelare i contratti (G1) e pubblicarli.
4. Ondata 2: WP7 come pilota, poi WP1, WP4, WP10, WP-S; ondata 3: L1, L2 e gli altri connettori.
5. Dopo la validazione in produzione, migrazione `DropLegacySourceTables`.
