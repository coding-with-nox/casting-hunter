# CRM Fase 2 - contratto API (backend)

Base: `/api/crm`. JSON camelCase, enum come stringa, date ISO 8601 UTC. Errori di dominio: `400 { error }`. Conflitti: `409 { error, <id esistente> }`.
DTO in `src/CastingRadar.Application/DTOs/CrmDtos.cs` e `CrmFase2Dtos.cs`; endpoint in `Api/Endpoints/CrmEndpoints.cs` e `CrmFase2Endpoints.cs`.
Migrazione unica: `AddCrmFase2` (3 colonne su `OpportunityActivities` + 7 tabelle, `OwnerId` nullable ovunque).

## Cambi alla Fase 1 (breaking per il frontend)

| Cosa | Dettaglio |
|---|---|
| `GET /meta` `stages` | ora oggetti `{ key, label, kind }` con `kind` = `open` \| `won` \| `lost` (config `Crm:Stages[].Kind`) |
| `OpportunitySummaryDto` | nuovo campo `organizationReliability` (`DaVerificare`\|`Verificato`\|`NonAggiornato`) |
| `ActivityDto` | nuovi `isNextAction`, `isSuggested` |
| Prossima azione | `nextAction`/`nextActionDate` dell'opportunita' creano/aggiornano un'attivita' `isNextAction` (tipo `Altro`); svuotarla annulla l'attivita'; completare/annullare l'attivita' svuota la prossima azione |
| `GET /organizations` | nuovi query `province`, `sort` (`name`\|`city`\|`province`\|`region`\|`reliability`\|`updated`), `dir` (`asc`\|`desc`) |
| 409 duplicati | `POST/PUT /organizations` (CF) -> `{ error, organizationId }`; `POST /opportunities` -> `{ error, opportunityId }`; import-teatro gia' `{ error, organizationId }` |
| `GET /activities?due=` | ora `overdue` \| `today` \| `week` |

## "Da fare"

| Metodo | Path | Risposta |
|---|---|---|
| GET | `/todo` | `TodoDto { overdue[], today[], week[] }` (`ActivityOverviewDto`); `overdue` = prima di oggi, `today` = giornata locale (`Crm:TimeZone`, default Europe/Rome), `week` = domani fino a +7 giorni. Solo attivita' `DaFare`/`InCorso` con scadenza |
| POST | `/opportunities/{id}/activities/{aid}/accept` | `ActivityDto` (toglie `isSuggested`) |

## Regole di follow-up (Worker)

Configurazione `Crm:FollowUp` (Api e Worker): `Rules[] { Key, Trigger: StageChange|NoResponse, Stage, AfterDays, DueInDays, ActivityType, Title }`, `PollMinutes`.
Il Worker (`CrmJobsService`) crea attivita' `isSuggested=true`, idempotenti (chiave regola + cambio fase). Non invia mai email. Rifiutare un suggerimento = `PUT` attivita' con `status: Annullata`.

## Proposte economiche

| Metodo | Path | Body -> Risposta |
|---|---|---|
| GET | `/opportunities/{id}/proposals` | `ProposalDto[]` (versione decrescente) |
| POST | `/opportunities/{id}/proposals` | `ProposalRequest { amount?, status?, terms?, sentAt?, validUntil?, notes?, currency? }` -> 201 `ProposalDto` (versione assegnata dal server; nessun importo predefinito; `status` default `Bozza`; `Inviata` valorizza `sentAt`) |
| PUT | `/opportunities/{id}/proposals/{pid}` | `ProposalRequest` -> `ProposalDto` |

`ProposalStatus`: `Bozza`, `Inviata`, `Accettata`, `Rifiutata`, `Sostituita`.

## Date, repliche, calendario

| Metodo | Path | Body -> Risposta |
|---|---|---|
| GET | `/opportunities/{id}/engagements` | `EngagementDto[]` (con `replicas[]`) |
| POST | `/opportunities/{id}/engagements` | `EngagementRequest { title, venue?, status?, notes? }` -> 201 `EngagementDto` |
| GET/PUT/DELETE | `/engagements/{id}` | `EngagementDto` / 204 |
| POST | `/engagements/{id}/replicas` | `ReplicaRequest { startsAt, endsAt?, location?, notes?, status? }` -> 201 `ReplicaDto` |
| PUT/DELETE | `/engagements/{id}/replicas/{rid}` | `ReplicaDto` / 204 |
| GET | `/engagements/{id}/replicas/{rid}/export.ics` | `text/calendar` (singola replica) |
| GET | `/calendar?from&to&activities=true` | `CalendarEventDto[]` (`kind`: `replica`\|`activity`); default da oggi a +31 giorni, max 800 |
| GET | `/calendar/export.ics?from&to` | feed `.ics` (default -30/+400 giorni, annullate con `STATUS:CANCELLED`) |
| POST | `/calendar/import?opportunityId&engagementId&title` | multipart `file` (.ics, max 2 MB) -> `IcsImportResultDto { engagementId, imported, duplicates, skipped, recurring, warnings[] }`; dedup su UID (anche sui nostri `{id}@castingradar`); senza `engagementId` crea/riusa l'ingaggio `title` (default "Date importate da calendario"); eventi ricorrenti: solo la prima occorrenza |

`EngagementStatus`: `Ipotesi`, `Opzionata`, `Confermata`, `Svolta`, `Annullata`. Parser/writer ICS scritti a mano (nessuna dipendenza). Nota: il feed e' dietro la stessa autenticazione dell'API; per sottoscriverlo da un client calendario servira' un token (decisione aperta).

## Materiali (solo link http/https)

| Metodo | Path | Body -> Risposta |
|---|---|---|
| GET/POST | `/productions/{id}/materials` | `MaterialRequest { title, url, kind?, notes? }` -> `MaterialDto` |
| GET/POST | `/opportunities/{id}/materials` | idem |
| PUT | `/materials/{id}` | `MaterialDto` |
| DELETE | `/materials/{id}` | 204 |

`MaterialKind`: `Video`, `Audio`, `Documento`, `Immagine`, `Altro`.

## Email (IMAP in sola lettura)

| Metodo | Path | Body -> Risposta |
|---|---|---|
| GET | `/settings/imap` | `ImapSettingsDto` (mai la password: solo `hasPassword`) |
| PUT | `/settings/imap` | `ImapSettingsRequest { host, port?, security?, username, password?, folder?, sentFolder?, enabled?, webmailUrlTemplate? }`; `password`: omessa/null = invariata, `""` = rimossa. `security` solo `SslOnConnect`\|`StartTls` (TLS validato sempre, nessuna modalita' in chiaro) |
| POST | `/settings/imap/test` | stesso body (password facoltativa: si usa quella salvata) -> `{ ok, error? }` |
| POST | `/emails/sync` | 202 `ImapSettingsDto`: richiede al Worker una sync al prossimo giro (`syncPending`) |
| GET | `/emails?opportunityId&contactId&unlinked&q&page&pageSize` | `PagedResult<EmailDto>` (senza corpo) |
| GET | `/emails/{id}` | `EmailDto` (con `bodyText`) |
| PUT | `/emails/{id}/link` | `{ opportunityId?, contactId? }` -> `EmailDto` (`linkSource: Manual`) |
| GET/POST | `/email-templates` | `EmailTemplateDto[]` / `EmailTemplateRequest { name, subject?, body, stage? }` |
| PUT/DELETE | `/email-templates/{id}` | `EmailTemplateDto` / 204 |
| POST | `/email-templates/{id}/render` | `{ opportunityId, contactId? }` -> `EmailDraftDto { to, subject, body, missingFields[] }` (solo bozza da copiare; nessun invio) |

`EmailDto.webmailUrl`: dal modello `webmailUrlTemplate` con segnaposto `{messageId}`, `{subject}`, `{from}`, `{uid}` (URL-encoded). `linkSource`: `Thread`\|`Address`\|`Manual`. Segnaposto dei modelli: `{organizzazione}`, `{campagna}`, `{produzione}`, `{referente}`, `{nome}`; i dati mancanti restano `[... da completare]`.
La password e' cifrata con Data Protection (`DataProtection:KeysPath`, stessa cartella per Api e Worker, application name `CastingRadar`); mai in chiaro, mai nei log.

## Report e KPI

| Metodo | Path | Risposta |
|---|---|---|
| GET | `/reports/conversion?campaignId&from&to` | `{ stages[{stage,kind,current,reached,conversionFromPrevious}], campaigns[{campaignId,campaignName,total,open,won,lost,winRate}] }` |
| GET | `/reports/times?campaignId&from&to` | `{ stages[{stage,samples,avgDays}], avgDaysToWin, winSamples, avgDaysToFirstResponse, responseSamples }` |
| GET | `/reports/pipeline?campaignId` | `{ stages[{stage,count,total,weighted,missingValue}], openTotal, openWeighted, wonTotal, openWithoutValue, openWithoutProbability }` (pesato = valore x probabilita'; senza probabilita' contribuisce 0 ed e' conteggiato) |
| GET | `/export/opportunities.csv` | CSV |
| GET | `/export/organizations.csv` | CSV |
| GET | `/export/contacts.csv` | CSV (UTF-8 con BOM, separatore `;`, celle con `= + - @` neutralizzate) |

`from`/`to` filtrano per data di creazione dell'opportunita'.

## Note operative

- Pacchetti NuGet aggiunti: `MailKit 5.1.0`, `Microsoft.AspNetCore.DataProtection 10.0.16` (Infrastructure), `Microsoft.Extensions.Options 10.0.16` (Application).
- `CrmOptions` ora e' registrata in `AddInfrastructure` (Api e Worker); la riga in `Program.cs` dell'Api e' stata rimossa.
- Il Worker richiede la sezione `Crm:FollowUp`/`Crm:Email` nel proprio `appsettings.json` (aggiunta).
- Fix collaterale: il progetto `CastingRadar.Infrastructure.Tests` non compilava dopo il merge connectors (namespace `Infrastructure.Http`, `INotificationService.SendPageChangeAsync`, `CallRicorrenteRepository`); sistemato in commit separato `c3c7629`.
