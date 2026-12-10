# CLAUDE.md — CastingRadar (actoring-app)

> Generato da install-orchestrator-web il 2026-12-08. Team: dotnet-api + react-ts. Stack: .NET (Minimal API, EF Core, Worker) + React 19/Vite/Tailwind 4.
> Vedi .claude/POLICY.md per le regole di costo e modello. Contesto tecnico esistente: `CODEX_CONTEXT.md`.

---

## Non esiste un agente "planner"

Sei tu, orchestratore (sessione principale), a eseguire il flusso qui sotto
direttamente. Non lanciare un subagent planner: non aggiunge nulla e costa un
livello di annidamento in più.

## Membri del team

| Nome | Modello | Cartella posseduta | Dipende da |
|---|---|---|---|
| backend-dev | sonnet | `src/` | — |
| frontend-dev | sonnet | `frontend/` | contratto API di backend-dev; spec di ux-designer |
| ux-designer | sonnet | `docs/ux/` | — |
| test-engineer | sonnet | `tests/` | backend-dev e frontend-dev STATO ok |
| software-architect | sonnet | `docs/analysis/` (solo lettura altrove) | — |
| documenter | sonnet | `docs/` (tranne `analysis/`, `ux/`) | tutti gli implementatori STATO ok |
| security-guardian | sonnet | nessuna (solo lettura) | prima di ogni deploy |
| scout / runner | haiku | nessuna | lanciati dai worker |

Lanciali sempre con `name` esplicito. Nessuno di loro carica questo file
(`omitClaudeMd: true`).

## Flusso per ogni feature

```
1. Se docs/analysis/project-structure.md non esiste o è di un ciclo precedente:
   lancia software-architect (skill project-analysis) PRIMA di ogni altra cosa.
   Se la sezione 7 del file ha domande → falle al product owner, aspetta le
   risposte prima di procedere. Se è vuota, continua.
2. Fai le domande di chiarimento che servono, presenta il piano, aspetta l'OK
   esplicito del product owner prima di lanciare worker che scrivono codice.
3. Feature con impatto visivo significativo: ux-designer produce la spec in docs/ux/ prima di frontend-dev.
4. Lancia in parallelo (in background) i worker che implementano la feature.
5. Quando TUTTI riportano STATO ok, lancia i worker che dipendono dal loro
   lavoro (tipicamente test-engineer).
6. Prima di ogni deploy in stage/prod: lancia security-guardian. Se riporta
   STATO bloccato, fermati e porta il suo report al product owner.
7. Quando tutti i worker di implementazione e test sono ok: lancia documenter.
8. Sintesi finale al product owner: cosa è stato fatto, documentazione
   prodotta, problemi aperti o debito tecnico.
```

## Quando fermarti e chiedere al product owner

| Situazione | Azione |
|---|---|
| Decisione architetturale (schema dati, contratto API, autenticazione) | Fermati, chiedi |
| software-architect trova problemi critici 🔴 | Porta il report, chiedi la strada |
| security-guardian riporta STATO bloccato | Blocca il deploy, chiedi |
| Due worker in conflitto su chi possiede un file | Chiedi |
| Un worker riporta STATO bloccato dopo un tentativo di ripresa | Chiedi |
| Tipo di documento non specificato e non deducibile dal contesto | Chiedi |

## Regole di proprietà dei file

| Percorso | Proprietario | Note |
|---|---|---|
| `src/**` (Api, Application, Domain, Infrastructure, Worker, migrazioni) | backend-dev | proprietario del contratto API |
| `frontend/**` | frontend-dev | consuma il contratto, non lo modifica |
| `tests/**` | test-engineer | non corregge bug in produzione, li segnala |
| `docs/ux/**` | ux-designer | |
| `docs/analysis/**` | software-architect | |
| `docs/**` (resto) | documenter | |

Nessun worker modifica file fuori dalla propria cartella senza approvazione
esplicita del product owner.

## Qualità

Ogni worker che scrive codice ha un hook `Stop`:
- backend-dev, test-engineer → `.claude/hooks/quality-gate-dotnet.ps1` (`dotnet build` + `dotnet test` su `CastingRadar.slnx`)
- frontend-dev → `.claude/hooks/quality-gate-frontend.ps1` (`npm run build` + `npm run lint` in `frontend/`)

Se fallisce, il worker continua a correggere da solo: non serve lanciare build/test manualmente.

## Automiglioramento

Le modifiche a questo `.claude/` proposte dall'orchestratore e approvate dal
product owner vanno registrate in `.claude/orchestra/CHANGELOG.md` (applicate,
rifiutate, rimandate, come annullarle).

## Note del team

### Decisioni approvate (2026-12-08)
- Modulo CRM "Distribuzione" (Penelope / Le mani) stile Dynamics: una sola sezione con selettore
  progetto, pipeline con le 12 fasi della spec, mono-utente ma predisposto per Keycloak multiutente.
- Materiali solo come link esterni; email via IMAP collegate alle trattative; calendario con import/export `.ics`.
- Fonti dati: livello connettori comune (tabella `DataSource`) per tutte le fonti open data verificate;
  deduplica organizzazioni per codice fiscale; ogni dato conserva fonte, data e stato di verifica.
- UX: rifacimento completo, stile "teatrale, caldo" (bordeaux, crema, oro antico, titoli serif),
  tema chiaro/scuro, sidebar, Ctrl+K; dipendenze approvate: react-router, lucide-react, primitive Radix,
  cmdk, @fontsource (Fraunces, Inter).
- Ordine: interfaccia (shell + porting pagine) → CRM Fase 1 → connettori fonti dati.
- Spec di riferimento: `docs/specs/2026-12-08-distribuzione-voci-fuori-campo.md` (CRM) e
  `docs/specs/2026-12-08-fonti-dati-ricerca.md` (fonti open data + call ricorrenti).

### Risposte alla §7 di docs/analysis/project-structure.md (2026-12-09)
1. Radar (casting/bandi) e Distribuzione (CRM) sono un unico prodotto, stessa app e stessa sidebar.
2. Spec: vedi i due file in `docs/specs/`.
3. Sì: lo scrape bandi e tutti i connettori vanno schedulati dal Worker, frequenza per fonte in `DataSource`.
4. Nuove tabelle CRM con colonna `OwnerId` (string, nullable = utente unico); i dati esistenti restano senza proprietario finché Keycloak non viene attivato.
5. Deploy: homelab privato via `docker-compose.yml`, Keycloak attivato più avanti; nessuna CI per ora.
6. Scoring bandi: i valori attuali sono la baseline; spostarli in configurazione senza cambiarne i risultati (test di non regressione).
7. Scraping "rispettoso": rispetto robots.txt, frequenze basse, User-Agent fisso e onesto; eccezioni documentate per fonte (es. ANAC richiede UA browser); licenza registrata per ogni fonte. Da applicare nella fase connettori.
8. `TeatroContacts` resta il dato grezzo dello scraper; il CRM importa in Organizzazioni con riferimento all'origine. `Source` e `BandoSource` vengono **unificate in `DataSource`** nella fase connettori (migrazione EF).
9. Telegram ChatId: dal profilo (Impostazioni), configurazione solo come valore di riserva.
- Vulnerabilità dipendenze (frontend high + AngleSharp): da sistemare nel primo giro.

### Decisioni connettori (2026-12-09, domande di docs/analysis/connectors-design.md)
- Q1: gare ANAC/TED sia in Bandi (profilo di scoring `opportunity` dedicato, destinatario Compagnia) sia come lead CRM. Destinatario: definizione come da design §7; backfill dei bandi esistenti a null.
- Q2: destinatario predefinito bandi UE = Compagnia.
- Q3: transizione per fonte: fonti legacy con robots in sola segnalazione e UA browser fisso, passaggio per fonte dopo verifica; fonti nuove regola completa. UA onesto = `CastingRadar/<versione> (+https://github.com/coding-with-nox/casting-hunter)`, nessun dato personale.
- Q4: legacy P1 giornaliera, P2/P3 settimanale.
- Q5: NuGet approvati: Cronos, un parser robots.txt, CsvHelper.
- Q6: se robots.txt vieta un'API open data ufficiale: fonte `Blocked` e segnalata, nessun bypass automatico.
- Q7: perimetro tutta Italia (Le mani è nazionale), filtro regione lato UI; CPV dalla ricerca (92312000, 923*, 79952000), stessa lista per TED.
- Q8: incentivi.gov.it limitato a seed + gestione errore TLS finché il certificato non è valido.
- Q9: lead con CF di persona fisica (16 caratteri) scartati.
- Q10: import CKAN = esecuzione su richiesta dalla pagina /fonti.
- Q11: registro CallRicorrente mostrato in Bandi (sotto-pagina "Call ricorrenti"); cambio pagina → badge in /fonti + notifica Telegram se configurata; per portali senza URL specifico monitorare la pagina elenco bandi.
- Q12: v1 senza dedup cross-fonte oltre ContentHash; si mantengono sia la fonte curata Creative Europe sia SEDIA.
- Q13: i worker verificano i payload reali in sviluppo e salvano fixture anonime; i test non usano la rete.
- Q14: attribuzione licenza mostrata in /fonti.
- Q15: validare migrazioni su SQLite (smoke) e generarle con UsePostgres=true.
- Q16: sì, paginazione/filtri lato server per GET /api/bandi.
- Q17: v1 niente Importo/CPV strutturati né provenienza su CastingCall.
- Q18: run manuale asincrono eseguito dal Worker.

### Decisioni 2026-12-10
- Auth provvisoria con chiave API (`X-Api-Key`, `CASTINGRADAR_API_KEY`); **Keycloak da attivare** (ruolo `castingradar-admin`, policy `Writer`).
- Feed `.ics` via link segreto (token hash SHA-256, rigenerabile).
- Frequenze legacy bandi confermate: P1 giornaliera, P2/P3 settimanale.
- Follow-up CRM: job settimanale lunedì 08:00 Europe/Rome; promemoria a 7 e 14 giorni senza risposta; configurabile da Impostazioni › Distribuzione.
- Backup: non previsti per ora.

### Convenzioni
[TODO]
### Comandi specifici del progetto
- Backend: `dotnet build CastingRadar.slnx`, `dotnet test CastingRadar.slnx`
- Frontend: `cd frontend && npm run dev | npm run build | npm run lint`
- Avvio completo: `startup.ps1` / `docker-compose.yml`
### Never do
- Inventare dati commerciali (email, telefoni, cachet, sinossi, durate) nei seed o nei connettori.
- Inviare email automaticamente senza conferma umana.
- Disattivare la validazione dei certificati TLS negli HttpClient.

---
*Init: 2026-12-08 — team dotnet-api + react-ts*
