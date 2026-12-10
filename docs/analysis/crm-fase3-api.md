# CRM Fase 3 - contratto API (backend)

Base: `/api/crm`. JSON camelCase, enum come stringa, date ISO 8601 UTC. Errori di dominio/validazione: `400 { error }`. Ogni scrittura richiede la policy `Writer` (gruppo `/api/crm`).
DTO in `src/CastingRadar.Application/DTOs/CrmFase3Dtos.cs` e `CrmFase2Dtos.cs`; endpoint in `Api/Endpoints/CrmFase3Endpoints.cs` e `CrmFase2Endpoints.cs`.
Migrazione unica: `AddCrmFase3` (colonne su `Replicas` e `Materials`, tabelle `DistributionSettings` e `MaterialVersions`, `OwnerId` nullable; i materiali esistenti diventano la loro versione 1).

## Follow-up (Worker)

- Il job gira secondo cron, default **ogni lunedi' alle 08:00 Europe/Rome** (non piu' continuo). Una occorrenza persa a Worker fermo non viene recuperata.
- Suggerimenti (attivita' `isSuggested`, mai invii): in fasi di attesa (`PrimoContattoEffettuato`, `InAttesaDiRisposta`, `PropostaInviata`) dopo `firstReminderDays` (7) giorni senza cambio fase "Follow-up a ...", dopo `secondReminderDays` (14) "Secondo promemoria a ...". Idempotenti per cambio fase.
- Rimosso il trigger `NoResponse` di `Crm:FollowUp:Rules` (sostituito dai due promemoria); `PollMinutes` e' obsoleto. Restano le regole `StageChange`.
- Configurazione persistita in DB (vedi sotto), con fallback su `Crm:FollowUp` (`Enabled`, `Cron`, `TimeZone`, `FirstReminderDays`, `SecondReminderDays`) e `Crm:LossReasons`.

## Impostazioni > Distribuzione

| Metodo | Path | Body -> Risposta |
|---|---|---|
| GET | `/settings/distribuzione` | `{ followUp: { enabled, cron, timeZone, firstReminderDays, secondReminderDays }, lossReasons: string[] }` |
| PUT | `/settings/distribuzione` | stesso body -> stessa forma (sostituisce tutto) |

Validazione PUT (400 `{ error }`): cron standard a 5 campi valido; `timeZone` riconosciuto (es. `Europe/Rome`); giorni > 0; `secondReminderDays` > `firstReminderDays`; motivi non vuoti, unici (senza distinguere maiuscole), max 200 caratteri.

**Motivi di perdita**: `POST /opportunities/{id}/stage` con `lossReason` valorizzato lo valida contro questa lista (confronto senza maiuscole, salvato col testo canonico); non in lista -> 400. La lista e' anche quella da mostrare nel `Select`.

## Filtro affidabilita'

`GET /opportunities?reliability=DaVerificare|Verificato|NonAggiornato` (affidabilita' dell'organizzazione; valore errato -> 400). Non esiste un endpoint board separato: la vista pipeline usa lo stesso elenco.

## Prossimo passo in giorni lavorativi

`GET /next-step?step=FollowUp1|FollowUp2&from=yyyy-MM-dd` -> `NextStepSuggestionDto { step, from, suggestedDate, windowStart, windowEnd, minBusinessDays, maxBusinessDays }` (date `yyyy-MM-dd`).
Lun-ven, festivita' nazionali italiane escluse (1/1, 6/1, Pasqua e Pasquetta calcolate, 25/4, 1/5, 2/6, 15/8, 1/11, 8/12, 25/12, 26/12; patroni locali no). `from` default = oggi nel fuso `Crm:TimeZone`. `suggestedDate` = `windowStart` = from + min giorni lavorativi; `windowEnd` = from + max. Offset configurabili in `Crm:NextStep:Steps` (default FollowUp1 5-7, FollowUp2 7-10, come spec 4.1). `step` sconosciuto -> 400.

## Repliche: chiusura e consuntivo

`ReplicaDto` nuovi campi (tutti null finche' non compilati, nessun default): `attendance` (int?), `revenue` (decimal?), `actualsNotes`, `actualsRecordedAt`.

| Metodo | Path | Body -> Risposta |
|---|---|---|
| POST | `/engagements/{id}/replicas/{rid}/complete` | `ReplicaActualsRequest { attendance?, revenue?, notes? }` (body facoltativo) -> `{ replica: ReplicaDto, engagement: EngagementDto }`. Imposta `Svolta` e registra il consuntivo. Se tutte le repliche non annullate sono `Svolta`, anche l'ingaggio diventa `Svolta`. 400 se replica/ingaggio annullati o valori negativi |
| PUT | `/engagements/{id}/replicas/{rid}/actuals` | `ReplicaActualsRequest` -> `ReplicaDto`. Solo se la replica e' `Svolta` (altrimenti 400); sostituisce i tre campi |

Lo stato `Svolta` e' impostabile anche via `PUT` replica, ma senza consuntivo. Il frontend decide la conferma per le date future.

## Materiali: versioni, approvazione, visibilita'

`MaterialDto` nuovi campi: `visibility` (`Interno`|`Condivisibile`, default `Interno`), `approvedVersionId`, `approvedVersion` (numero), `approvedAt`, `versions[] { id, number, url, notes, isApproved, createdAt }` (numero decrescente). `url` = link dell'ultima versione. `MaterialRequest` accetta `visibility?` (omessa = invariata). Alla creazione nasce la versione 1.

| Metodo | Path | Body -> Risposta |
|---|---|---|
| POST | `/materials/{id}/versions` | `{ url, notes? }` -> 201 `MaterialDto` (numero progressivo dal server, link http/https) |
| POST | `/materials/{id}/versions/{vid}/approve` | `MaterialDto` (una sola versione approvata per materiale: sostituisce la precedente) |
| DELETE | `/materials/{id}/approval` | `MaterialDto` (rimuove l'approvazione) |
| DELETE | `/materials/{id}/versions/{vid}` | `MaterialDto`; 400 se approvata o unica |
| GET | `/productions/{id}/materials`, `/opportunities/{id}/materials` | nuovi query `visibility=Interno\|Condivisibile`, `approved=true` |

`PUT /materials/{id}`: `url` corregge il link della versione piu' recente (per un nuovo link usare `/versions`).

## Lead dai connettori verso il CRM

`ILeadSink` ora e' implementato da `CrmLeadSink` (Infrastructure; prima c'era solo `NullLeadSink`). Dedup per CF normalizzato, poi nome+comune; crea `CrmOrganization` con `reliability=DaVerificare`, `sourceText` = "Fonte: {fonte} ({licenza}), rilevato il {data}. Da verificare." (+ segnali) e `sourceUrl`; nella fusione compila solo campi vuoti; stesso nome+comune con CF diverso = `Conflict`; i CF di persona fisica (16 caratteri) sono sempre scartati e mai salvati. Nessun dato commerciale (email, telefono) viene valorizzato.

## Note

- Nessun nuovo pacchetto NuGet (Cronos era gia' in Application).
- Fix scheduler `DataSourceScheduler`: rimozione da `_running` nel `finally` di `ExecuteAsync`, task avviato dopo la registrazione.
