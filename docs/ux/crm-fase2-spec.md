# CRM "Distribuzione" Fase 2 — specifica UX per frontend-dev

Riferimenti: `docs/specs/2026-12-08-distribuzione-voci-fuori-campo.md` (§6.3, §7.4, §9, §11, §12, §13, §15), `docs/ux/crm-fase1-spec.md`
(base: pipeline, scheda trattativa, organizzazioni, attività), `docs/ux/shell-spec.md`, `docs/ux/tokens.md`, `docs/ux/design-direction.md`,
decisioni di `CLAUDE.md` (materiali solo come link; email via IMAP collegate alle trattative; calendario con import/export `.ics`; mono-utente
predisposto per Keycloak). Nessun codice TSX: le `interface Props` sono contratti di progetto. Nei mockup `[icona]` = segnaposto `lucide-react`
(niente emoji nel prodotto).

Indice: 1 Principi e delta rispetto a Fase 1 · 2 Route, nav, URL · 3 Metadati UI · 4 Follow-up e prossima azione · 5 Attività, affidabilità, motivi di perdita ·
6 Proposte economiche · 7 Date e repliche (calendario) · 8 Materiali · 9 Email (IMAP, timeline, modelli) · 10 Report e KPI · 11 Impostazioni ·
12 Token · 13 Audit a11y · 14 User flow · 15 Dipendenze e decisioni aperte.

---

## 1. Principi e delta rispetto a Fase 1

Valgono tutti i principi di `crm-fase1-spec.md` §1 (riuso al 100% di `components/ui`, `shell`, `crm`; progetto = filtro globale; nessun dato inventato =
"Da completare"; ogni schermata con caricamento / vuoto / errore server / nessun risultato; tastiera prima di tutto; una sola azione primaria per vista;
formati it-IT; icona + testo per ogni stato, mai solo colore). Principi aggiuntivi di Fase 2:

1. **Nessun invio automatico, mai.** Le email sono bozze copiabili; l'IMAP è in sola lettura. Ogni suggerimento (follow-up, cambio fase, risposta ricevuta) richiede un clic umano.
2. **Nessun prezzo, cachet o percentuale predefiniti.** I campi economici nascono vuoti; i calcoli mostrano "—" finché mancano i dati. Gli esempi della spec (60 spettatori, 12 euro) NON compaiono in placeholder, valori iniziali o testi d'aiuto.
3. **Calcolati, non digitati.** Margini, quote, "prossima azione", KPI sono sola lettura e derivati; ogni formula è visibile (disclosure "Come si calcola") così l'utente può verificarla.
4. **Link, non file.** Materiali e allegati sono URL (Drive, YouTube, ecc.); nessun upload.
5. **Valori configurabili in Impostazioni** (regole follow-up, motivi di perdita, modelli email): la UI non incorpora soglie.

Cosa cambia rispetto a Fase 1 (frontend-dev: modifiche a componenti esistenti):

| Componente Fase 1 | Modifica Fase 2 |
|---|---|
| `CompleteActivityDialog` (8.6) | Il checkbox "Pianifica un follow-up" diventa il blocco "Prossimo passo suggerito" (4.3) |
| `ActivityFormDialog` / `OpportunityFormDialog` | La data di un'attività "Da fare" diventa facoltativa (finisce in "Da fare" senza data). In `OpportunityFormDialog` la "Prossima azione" si inserisce solo in creazione; in modifica sparisce (è derivata, 4.4) |
| `NextActionCard`, `OpportunityCard` (riga 5) | La prossima azione è derivata dalle attività aperte (4.4), non un campo |
| `OpportunityCard` riga 2 | `ReliabilityBadge` sempre visibile (non solo "Da verificare") (5.2) |
| `PipelineFilterBar` | Nuovo gruppo Tag "Affidabilità" (5.2) |
| `ActivitiesPage` | Sezioni: Scadute / **Prossimi 7 giorni** (era "Questa settimana") / Da fare (senza data o oltre 7 giorni) (5.1) |
| `StageChangeDialog` (Perso) | Il Select dei motivi legge l'elenco configurabile (5.3) |
| `OpportunityDrawer` | Tab: Riepilogo · Attività · **Proposte** · **Date** · Storico fasi; timeline Attività include i thread email (9.3); footer invariato |
| `EconomicsCard` | Se esiste una proposta "di riferimento" valore e costi derivano da lì (6.6) |
| `/impostazioni` | Diventa a sezioni (Generale · Distribuzione · Email) (11) |
| `Dialog` | Resta valida la prop `nested` di Fase 1 §9: qui si apre un Dialog da un Drawer in quasi tutti i flussi |

---

## 2. Route, navigazione, URL

Nav `Distribuzione` (in `lib/nav.ts`): Pipeline · Organizzazioni · Attività · Calendario · **Materiali** (`FolderOpen`) · **Report** (`ChartColumn`; fallback `BarChart3`).
Nuove voci anche per la palette comandi (`EXTRA_NAV`): "Importa calendario .ics", "Nuova data/replica", "Impostazioni distribuzione", "Impostazioni email".

| Path | Pagina | `<h1>` | Search param |
|---|---|---|---|
| `/distribuzione/calendario` | `CalendarPage` (oggi placeholder, fuori da `DistribuzioneLayout`: va spostata dentro per ereditare il Drawer host) | Calendario · {progetto} | `vista=mese\|settimana\|lista`, `data=YYYY-MM-DD` (ancora della vista), `stato=opzionata,confermata,svolta,annullata`, `rep=<id>` (Drawer replica), `attivita=1` (layer attività), `q` |
| `/distribuzione/materiali` | `MaterialsPage` | Materiali · {progetto} | `tipo`, `stato`, `q`, `mat=<id>` (dialog modifica) |
| `/distribuzione/report` | `ReportPage` | Report · {progetto} | `periodo=30g\|trim\|anno\|custom`, `dal`, `al`, `resp=<userId>` |
| `/distribuzione/attivita` | invariata + sezioni 5.1 | Attività · {progetto} | + `emailnonabbinate=1` (dialog) |
| `/distribuzione/pipeline` | invariata | | + `aff=to-verify,verified,outdated`; `tab` estende a `proposte\|date` |
| `/impostazioni` | `Settings` a sezioni | Impostazioni | `sezione=generale\|distribuzione\|email` |

- `OpportunityDrawerHost` e il nuovo `PerformanceDrawerHost` (`?rep=`) si montano una volta nel `DistribuzioneLayout`. Un `rep` può aprirsi sopra un `opp` (da tab "Date"): lo stack è Drawer → Drawer NON ammesso; il secondo sostituisce il primo (`replace`) e il Drawer replica ha il link "Torna alla trattativa" (`?opp=`).
- I filtri vivono nell'URL con `replace`; aperture Drawer/Dialog nell'URL con `push` (come Fase 1 §2).
- Il Calendario e i Report rispettano il progetto globale (`Tutti` = nessun filtro, vedi Report 10 per la vista comune).

---

## 3. Metadati UI e mappature visive nuove

```ts
type PerformanceStatus = 'optioned' | 'confirmed' | 'played' | 'cancelled';   // Opzionata / Confermata / Svolta / Annullata
type ProposalMode = 'fixed' | 'split' | 'guarantee';                           // Cachet fisso / Ripartizione incasso / Minimo garantito + %
type ProposalStatus = 'draft' | 'sent' | 'accepted' | 'declined' | 'superseded';
type MaterialStatus = 'draft' | 'approved' | 'obsolete';
type MaterialVisibility = 'internal' | 'shareable' | 'public';
type MaterialType = 'dossier' | 'synopsis' | 'tech-sheet' | 'trailer' | 'full-video' | 'photo' | 'poster' | 'bio' | 'press-release' | 'proposal' | 'release-form';
type FollowUpOutcome = 'later' | 'lost' | 'ask';                               // regola dopo il 2° follow-up
```

| Elemento | Tone Badge | Icona lucide | Testo |
|---|---|---|---|
| Data opzionata | gold | `CalendarClock` | Opzionata |
| Data confermata | ok | `CalendarCheck` | Confermata |
| Data svolta | info | `CircleCheckBig` (fallback `CircleCheck`) | Svolta |
| Data annullata | neutral outline | `CalendarX` | Annullata |
| Consuntivo mancante (svolta senza dati) | warn outline | `ClipboardList` | Consuntivo da compilare |
| Data passata ancora "Confermata" | warn | `CalendarClock` | Da chiudere |
| Proposta bozza / inviata / accettata / rifiutata / sostituita | neutral outline / info / ok / danger / neutral | `FilePen` / `Send` / `CircleCheck` / `CircleX` / `History` | Bozza / Inviata / Accettata / Rifiutata / Sostituita |
| Proposta di riferimento | accent | `Star` | Di riferimento |
| Modalità proposta | neutral | `Banknote` / `Percent` / `ShieldCheck` | Cachet fisso / Ripartizione incasso / Minimo garantito + % |
| Materiale bozza / approvato / obsoleto | neutral outline / ok / neutral | `FilePen` / `ShieldCheck` / `Archive` | Bozza / Approvato / Obsoleto |
| Visibilità interna / condivisibile / pubblica | warn outline / neutral / neutral outline | `Lock` / `Share2` / `Globe` | Interna / Condivisibile / Pubblica |
| Email in arrivo / in uscita (timeline) | neutral | `MailOpen`/`Inbox` / `Send` | Ricevuta / Inviata |
| Email non abbinata | warn outline | `MailQuestion` (fallback `Mail`) | Non abbinata |
| Risposta rilevata | info | `Reply` | Risposta ricevuta |
| Follow-up n di 2 | neutral | `BellRing` | Follow-up 1 / Follow-up 2 |
| KPI senza dati sufficienti | — | — | "—" + helper "Dati insufficienti" |

Le icone mancanti nella versione installata di lucide hanno fallback indicati (verificare, come Fase 1 §12.6).

---

## 4. Follow-up: regole configurabili, suggerimento, prossima azione

### 4.1 Regole (spec §6.3, valori iniziali = quelli della spec, modificabili)

| Regola | Default | Significato |
|---|---|---|
| Primo follow-up | 5–7 giorni lavorativi dopo il primo invio | finestra consigliata; la data proposta è il **minimo** (5), la finestra completa è mostrata |
| Secondo follow-up | 7–10 giorni lavorativi dopo il primo follow-up | idem |
| Dopo il 2° follow-up senza risposta | "Chiedimi cosa fare" | alternative: proponi «Da ricontattare in futuro» / proponi «Perso». Mai automatico |
| Attività che avviano la catena | Email iniziale, Messaggio social, Invio dossier, Invio trailer/video, Invio proposta economica | `Telefonata`, `Incontro` selezionabili ma non di default |
| Suggerisci al completamento | attivo | disattivabile |

Giorni lavorativi = lun–ven; festività escluse solo se il backend le conosce (decisione aperta 15.3). La catena si azzera quando la trattativa passa a "Risposta ricevuta" o oltre, o quando si rileva una risposta email (9.5).

### 4.2 Mockup — card regole in Impostazioni > Distribuzione (desktop)

```
┌ Regole di follow-up ────────────────────────────────────────────────────────────────┐
│ Valori iniziali dalle linee guida; puoi cambiarli. Il programma suggerisce, non invia. │
│ Primo follow-up      Da [ 5 ] a [ 7 ] giorni lavorativi dopo il primo invio            │
│ Secondo follow-up    Da [ 7 ] a [ 10 ] giorni lavorativi dopo il primo follow-up       │
│ Dopo il secondo follow-up senza risposta                                               │
│   (•) Chiedimi cosa fare  ( ) Proponi «Da ricontattare in futuro»  ( ) Proponi «Perso» │
│ Avviano un follow-up:  [x] Email iniziale [x] Messaggio social [x] Invio dossier …     │
│ Suggerisci il prossimo passo quando completo un'attività            [Switch on]        │
│ Esempio: invio lun 14 dic → follow-up tra mar 22 e mer 24 dic       (aria-live polite) │
│                               [Ripristina predefiniti]   [Annulla]  [Salva regole]     │
└────────────────────────────────────────────────────────────────────────────────────────┘
```
Mobile: campi impilati; i due "Da … a …" restano sulla stessa riga (due `Input` 5rem) con unità sotto. Validazione: interi 1–60; "Il minimo non può superare il massimo."; il pulsante "Salva regole" `aria-disabled` finché invariato. Successo: Toast `ok` "Regole di follow-up salvate".

### 4.3 `CompleteActivityDialog` v2 — blocco "Prossimo passo"

Dialog `size="md"`, `nested`. Campi: Esito (textarea, focus iniziale) · blocco **Prossimo passo** (fieldset, `RadioGroup` verticale) · eventuale checkbox cambio fase.

```
┌ Completa attività ───────────────────────────────────────────[X]┐
│ Email iniziale a Teatro Verdi                                    │
│ Esito  [ Inviata presentazione con link al dossier…           ]  │
│ PROSSIMO PASSO                                                   │
│ (•) Follow-up 1 · titolo [Follow-up 1__________]                 │
│       Quando [2026-12-21]   Finestra consigliata: 21–23 dic       │
│       (5–7 giorni lavorativi dopo oggi)                          │
│ ( ) Un'altra attività   Tipo [Telefonata v]  Quando [gg/mm/aaaa]  │
│ ( ) Nessuno (la trattativa resterà senza azione pianificata)     │
│ [ ] Sposta anche la trattativa in «In attesa di risposta»        │
│                          [Annulla]  [Segna come completata]      │
└──────────────────────────────────────────────────────────────────┘
```
Logica del suggerimento (calcolata dalla UI con i dati di regole + storico della trattativa; il backend può validare):

| Attività completata | Prossimo passo suggerito (preselezionato) |
|---|---|
| Tipo che avvia la catena e nessun follow-up completato dall'ultimo "reset" | **Follow-up 1** a +min(regola 1) giorni lavorativi, finestra min–max |
| `Follow-up 1` | **Follow-up 2** a +min(regola 2), finestra min–max |
| `Follow-up 2` | Blocco decisione: "Nessuna risposta dopo due follow-up. Cosa vuoi fare?" `RadioGroup`: Sposta in «Da ricontattare in futuro» (+ data "Ricontatta il" facoltativa) · Segna come persa (apre `StageChangeDialog`, motivo obbligatorio, preselezione "Nessuna risposta dopo i follow-up") · Nessuna azione. Preselezione secondo la regola 4.1 ("Chiedimi" = nessuna preselezione, il pulsante resta disabilitato finché non si sceglie) |
| Altri tipi (Ricerca, Verifica dati, Incontro, ...) | Nessun suggerimento: preselezionato "Nessuno", disponibile "Un'altra attività" |
- Checkbox cambio fase mostrato solo se la fase attuale è 1–3 e il tipo è un invio ("In attesa di risposta" proposta); mai preselezionato.
- La data è sempre modificabile; passata: hint warn "La data è passata: l'attività risulterà scaduta."
- Titolo suggerito "Follow-up 1" / "Follow-up 2" (l'org è già nel contesto). Il contatore è anche mostrato come `Badge` "Follow-up n" sulla riga/attività.
- Stati: salvataggio (campi disabilitati, `dismissible={false}`); errore server `Alert danger` e il form resta; focus dopo il successo come Fase 1 (riga successiva "Da fare"), annuncio `role="status"` "Attività completata. Creato Follow-up 1 per il 21 dic."
- Toast: `ok` "Attività completata" azioni "Annulla" (ripristina e rimuove il follow-up creato) .

### 4.4 Prossima azione = attività aperta più vicina

Regola unica per card, scheda, KPI "Azioni scadute", filtri: **prossima azione = attività `todo`/`in-progress` della trattativa con scadenza più vicina (scadute prime); le senza data per ultime**; se la trattativa non ha attività aperte → "Nessuna azione pianificata".
- `NextActionCard`: mostra titolo, tipo (icona), Badge scadenza, assegnatario + riga `text-caption ink-muted` "da attività «{titolo}»" e, se ce ne sono altre, link-bottone "Altre {n} attività" (porta al tab Attività, `aria-controls`). Azioni: `Completa` (→ dialog 4.3), `Riprogramma`, e per i follow-up/invii `Scrivi email` (apre 9.6 con il modello suggerito).
- Vuota: `Alert tone="warn"` "Nessuna prossima azione pianificata" + `Button` "Pianifica azione" (`ActivityFormDialog`, default tipo Follow-up).
- Dopo "Completa" senza prossimo passo: Toast `warn` "Attività completata. La trattativa non ha più azioni pianificate." con azione "Pianifica".
- `OpportunityCard` riga 5: badge scadenza + titolo attività; se la prossima è senza data → badge "Senza data" (Fase 1 §3).
- `OpportunityFormDialog`: in creazione resta "Prossima azione" + "Data" **facoltativa** (se solo testo → attività senza data); in modifica i due campi sono sostituiti da un testo "La prossima azione deriva dalle attività. [Gestisci attività]".

### 4.5 Componenti

| Componente | Scopo |
|---|---|
| `FollowUpRulesCard` (Settings) | Edit regole 4.1 |
| `NextStepFieldset` | Il blocco "Prossimo passo" riusabile (anche per `StageChangeDialog`→ Da ricontattare) |
| `useFollowUpSuggestion(activity, rules, history)` | Hook puro: restituisce suggerimento + finestra; non è UI |
| `NextActionCard` (modificato) | 4.4 |

```ts
interface FollowUpRules {
  first: { minDays: number; maxDays: number };
  second: { minDays: number; maxDays: number };
  afterSecond: FollowUpOutcome;
  startingTypes: string[];          // chiavi dei tipi di attività
  suggestOnComplete: boolean;
}
interface NextStepSuggestion {
  kind: 'follow-up' | 'decision' | 'none';
  step?: 1 | 2; suggestedDate?: string; windowFrom?: string; windowTo?: string;   // ISO date
}
interface NextStepFieldsetProps {
  suggestion: NextStepSuggestion;
  value: NextStepChoice; onChange: (v: NextStepChoice) => void;
  today?: Date; disabled?: boolean; errors?: Partial<Record<'date' | 'title' | 'decision', string>>;
}
type NextStepChoice =
  | { mode: 'suggested'; title: string; date: string | null }
  | { mode: 'other'; type: string; title: string; date: string | null }
  | { mode: 'decision'; outcome: 'later' | 'lost' | 'none'; recontactDate?: string | null }
  | { mode: 'none' };
```

---

## 5. Attività: "Da fare", badge affidabilità, motivi di perdita

### 5.1 `/distribuzione/attivita` — nuove sezioni

Sezioni (h2, in quest'ordine): **Scadute** (`dueAt` < inizio di oggi) · **Prossimi 7 giorni** (da oggi a oggi+7 compreso; "Oggi" in Badge warn) · **Da fare** (senza data, oppure oltre 7 giorni). Ordine: scadenza crescente; senza data in fondo ordinate per creazione.

```
┌ Attività · Le mani                           [Email non abbinate (3)] [+ Nuova attività] ┐
│ 9 da fare · 2 scadute                                                                   │
│ [Cerca attività…]  Tipo [Tutti v]  Assegnata a [Tutti v]                [Reimposta]     │
│ [CalendarX] Scadute (2)         … righe come Fase 1 …                                   │
│ [CalendarClock] Prossimi 7 giorni (3)   (Oggi / Gio 14 gen …)                           │
│ [ListChecks] Da fare (4)   Senza data o oltre 7 giorni                                  │
│   [Handshake] Negoziazione con ATER            [Senza data]      [Completa][Riprogramma]│
│   [FileText]  Invio dossier a CLAPS            [Tra 12 g]  25 gen                       │
│   … [Mostra altre 14]                                                                   │
└─────────────────────────────────────────────────────────────────────────────────────────┘
```
Mobile: come Fase 1 §7.2, la sezione "Da fare" mostra le prime 10 righe e `Button variant="ghost"` "Mostra altre {n}" (`aria-expanded`; sposta il focus sulla prima riga nuova). Il bottone "Email non abbinate" si dispone sotto "Nuova attività" (full width < sm) ed è visibile solo se la casella IMAP è configurata (9.4).
- Riprogrammare un'attività senza data: `RescheduleActivityDialog` mostra "Nuova data" invece di "diversa dall'attuale". Aggiungere data = passaggio automatico alla sezione corretta + annuncio.
- Stati vuoti per sezione: "Scadute" (positivo `CircleCheck`), "Prossimi 7 giorni" → "Niente nei prossimi 7 giorni", "Da fare" → "Nessuna altra attività". Altri stati come Fase 1 §7.3.
- Props: `ActivitySectionProps.id` diventa `'overdue' | 'next7' | 'todo'`; `ActivityRowData.dueAt` già nullable.

### 5.2 Badge affidabilità sulle card pipeline

`OpportunityCard` riga 2: `PriorityBadge` + `ReliabilityBadge size="sm"` **sempre** (Da verificare warn / Verificato ok / Non aggiornato gold, icona + testo, mappa Fase 1 §3) + Badge progetto se `showProject`. Su colonna 16rem le tre badge vanno a capo (`flex-wrap gap-1`); l'altezza della card non è fissa. Il badge porta `title`-free il testo completo; la data di verifica compare solo nel Drawer organizzazione.
- Se `reliability` è sconosciuta (organizzazione senza campo): nessun badge (non inventare "Da verificare").
- `PipelineFilterBar`: nuovo gruppo `Tag` toggle `role="group" aria-label="Affidabilità"` (Da verificare, Verificato, Non aggiornato), URL `aff=`. Mobile: dentro il Drawer bottom dei filtri. Il conteggio filtri `Filtri ({n})` e l'annuncio `role="status"` includono il nuovo gruppo.
- `OpportunityCardData.reliability` resta opzionale; nuova prop `reliabilityVerifiedAt?: string` usata solo da `aria-label` esteso del badge ("Verificato il 3 dic 2026").

### 5.3 Motivi di perdita configurabili

- Elenco gestito in Impostazioni > Distribuzione (`LossReasonsCard`, 11.2) con `ConfigListEditor` (nuovo, 5.4). Default iniziale = quelli di Fase 1 §8.5 (Non interessato, Nessuna risposta dopo i follow-up, Calendario pieno, Budget insufficiente, Spazio non adatto, Altro). `Altro` e ogni voce con `requiresNote` rendono la Nota obbligatoria nel `StageChangeDialog`.
- `StageChangeDialog` (Perso): `Select` "Motivo di perdita *" alimentato dall'API (solo voci attive, nell'ordine configurato). Se la trattativa è già Persa con un motivo poi archiviato, `StageBar`/Dettagli mostrano comunque il testo del motivo (voce archiviata resta in sola lettura).
- Nessuna eliminazione se in uso: azione "Archivia" (la voce sparisce dal Select, resta nei report). Mai cancellare.

### 5.4 `ConfigListEditor` (nuovo, generico: motivi di perdita, ev. altre liste)

```
┌ Motivi di perdita ───────────────────────────────────────────────────┐
│ Appaiono quando segni una trattativa come persa.        [+ Aggiungi]  │
│ 1  Non interessato                       [↑][↓] [Modifica] [Archivia] │
│ 2  Nessuna risposta dopo i follow-up     [↑][↓] [Modifica] [Archivia] │
│ …                                                                    │
│ 6  Altro  · Nota obbligatoria            [↑][↓] [Modifica] [Archivia] │
│ ▸ Archiviati (1)   (disclosure) → voce  [Ripristina]                  │
└──────────────────────────────────────────────────────────────────────┘
```
```ts
interface ConfigListItem { id: string; label: string; requiresNote?: boolean; archived?: boolean; inUseCount?: number }
interface ConfigListEditorProps {
  title: string; description: string; items: ConfigListItem[];
  itemNoun: string;                           // "motivo"
  supportsRequiresNote?: boolean;
  onAdd: (v: { label: string; requiresNote: boolean }) => Promise<void>;
  onRename: (id: string, label: string) => Promise<void>;
  onMove: (id: string, direction: 'up' | 'down') => Promise<void>;
  onArchive: (id: string) => Promise<void>; onRestore: (id: string) => Promise<void>;
  loading?: boolean; error?: { message: string; onRetry: () => void };
}
```
Riordino con `IconButton` `ArrowUp`/`ArrowDown` (label "Sposta su «{label}»"; primo/ultimo `disabled`), **nessun drag**. Dopo lo spostamento il focus resta sullo stesso pulsante (se disabilitato → l'altro) e annuncio `role="status"` "«{label}» in posizione 2 di 6". Aggiungi/Modifica = `Dialog size="sm"` (`Input` Nome*, 2–80 car., univoco: "Esiste già un motivo con questo nome."; `Checkbox` "Richiedi una nota"). Archivia: `ConfirmDialog` se `inUseCount>0` ("Usato da {n} trattative: resteranno invariate."). Stati: caricamento 4 righe skeleton; vuoto `EmptyState compact` "Nessun motivo configurato" + Aggiungi; errore `Alert danger` + Riprova.

---

## 6. Proposte economiche (tab "Proposte" della scheda trattativa)

Spec §7.4 + §15. Più proposte per trattativa (versioni): una può essere "di riferimento". Nessun valore predefinito: tutti i campi vuoti; il calcolo parte solo con i dati necessari.

### 6.1 Mockup tab Proposte (Drawer xl, desktop)

```
│ Riepilogo | Attività (4) | Proposte (2) | Date (0) | Storico fasi (7)                        │
│ [+ Nuova proposta]                                                                          │
│ ┌ Proposta 2 · Ripartizione incasso  [Inviata] [Di riferimento] ────────[Modifica][⋯]───┐ │
│ │ Quota compagnia 60% · organizzatore 40% · biglietto € ___ (da definire)               │ │
│ │ Scenario: spettatori [ 0 ]  → Incasso lordo —   Quota compagnia —   Margine —          │ │
│ │ Costi a carico: compagnia € 450 · organizzatore € 300      Pagamento: 30 giorni…       │ │
│ │ Accordo: [Apri documento ↗]      Aggiornata 9 dic 2026                                │ │
│ └───────────────────────────────────────────────────────────────────────────────────────┘ │
│ ┌ Proposta 1 · Cachet fisso  [Sostituita] ──────────────────────────────────────────────┐ │
```
Mobile: card a larghezza piena, pulsanti Modifica/menu sotto; scenario in 1 colonna.

Stati: caricamento (2 `CardSkeleton`); vuoto `EmptyState compact` icona `Banknote` "Nessuna proposta economica" "Registra le condizioni offerte o richieste: potrai confrontare le modalità." + `Button primary` "Nuova proposta"; errore `Alert danger` + Riprova.

### 6.2 `ProposalCard` — specifica

`Card as="li"`; header: titolo "Proposta {n}" (h3), badge modalità, badge stato, badge "Di riferimento". Corpo `<dl>` con le condizioni valorizzate (solo i campi presenti, gli altri non compaiono: nessun "—" per campi non pertinenti alla modalità). Sezione **Simulazione** (`ProposalSimulator`, 6.4) collassabile (disclosure `aria-expanded`, aperta se ci sono spettatori). Menu `⋯` (`IconButton label="Altre azioni per Proposta {n}"`): Segna come inviata · Segna come accettata · Segna come rifiutata · Imposta come di riferimento · Duplica come nuova versione · Elimina (`ConfirmDialog`). Cambio di stato = `Select`-less: voci di menu; "Accettata" chiede conferma leggera Toast "Annulla". Quando una proposta passa a "Accettata": `Alert info` nel tab "Vuoi segnare la trattativa come Confermata? [Sposta in «Confermato»]".

### 6.3 `ProposalFormDialog` (`Dialog size="lg"`, `nested`, "Nuova proposta" / "Modifica proposta")

```
┌ Nuova proposta ───────────────────────────────────────────────────────[X]┐
│ * campo obbligatorio                                                      │
│ Modalità *   ( ) Cachet fisso   ( ) Ripartizione incasso   ( ) Minimo garantito + %   │
│ ── campi della modalità (vedi tabella) ──                                 │
│ Costi a carico di ciascuna parte                                          │
│            Compagnia      Organizzatore                                   │
│ Viaggio      [€ ____]       [€ ____]                                      │
│ Vitto/alloggio [€ ____]     [€ ____]                                      │
│ Personale tecnico [€ ___]   [€ ____]                                      │
│ Noleggio attrezzature [€ ]  [€ ____]                                      │
│ Promozione   [€ ____]       [€ ____]                                      │
│ Altri costi  [€ ____]       [€ ____]                                      │
│ Totale        € —            € —            (calcolati)                   │
│ Rimborsi alla compagnia [€ ____]                                          │
│ Trattamento fiscale / IVA [_____________________________]  (testo libero) │
│ Scadenze di pagamento   [+ Aggiungi scadenza]                              │
│   Descrizione [_____________]  Data [gg/mm/aaaa]  Importo [€ ___]  [x]     │
│ Stato [Bozza v]   Link all'accordo [https://…]                            │
│ Note [____________________________]                                       │
│ [v] Come si calcola                                                       │
│                                   [Annulla]  [Salva proposta]             │
└───────────────────────────────────────────────────────────────────────────┘
```

| Modalità | Campi specifici (tutti facoltativi salvo Modalità) | Regole |
|---|---|---|
| Cachet fisso | **Cachet** (€) | >= 0 |
| Ripartizione incasso | **Prezzo biglietto** (€), **% compagnia**, **% organizzatore**, `Checkbox` "I costi concordati si detraggono dall'incasso prima della ripartizione" | Le due % devono sommare 100: modificando una, l'altra si compila (calcolata, sola lettura con pulsante "Modifica separatamente" non necessario: un solo campo editabile + testo "Organizzatore: 40% (calcolato)"). Errore: "Le percentuali devono sommare 100." Intervallo 0–100 |
| Minimo garantito + % | **Minimo garantito** (€), **Prezzo biglietto** (€), **% compagnia sull'eccedenza**, **Soglia** (€; vuota = il minimo garantito) | % 0–100. "Come si calcola" spiega: quota compagnia = minimo + % × max(0, incasso − soglia) |

Comuni: costi per parte (6 categorie da spec §15, per parte; totali calcolati, sola lettura), rimborsi, trattamento fiscale (**testo libero, nessuna aliquota proposta**: hint "Da concordare con l'amministrazione, non assumiamo regimi IVA."), scadenze di pagamento (ripetitore max 6 righe: descrizione, data, importo; `IconButton` "Rimuovi scadenza {n}"), stato, link all'accordo (https, "Apri" esterno), note (max 2000). Importi come Fase 1 §8 (`Input inputMode="decimal"`, prefisso €, formato al blur). Cambiando modalità i campi non pertinenti si nascondono ma i valori restano in memoria fino al salvataggio; al salvataggio quelli non pertinenti vengono scartati. Il cambio di modalità con dati già inseriti non mostra confirm (reversibile prima del salvataggio).
Minimi per salvare: **Modalità**. Salvataggio con dati incompleti ammesso (la proposta resta "Bozza", con Badge "Dati incompleti" quando mancano i campi della modalità).
Validazione e gestione errori come Fase 1 §8 (riepilogo errori `role="alert"`, focus al primo errore, scarta modifiche con `ConfirmDialog`).

### 6.4 `ProposalSimulator` (calcolo, sola lettura)

Input propri (non salvati nella proposta, solo scenario di lavoro; ricordati in `sessionStorage`): **Spettatori previsti** (intero >= 0), **Prezzo biglietto** (preso dalla proposta, modificabile solo per la simulazione). Output `<dl>` con `aria-live="polite"` sull'ultimo gruppo:

| Voce | Formula |
|---|---|
| Incasso lordo | spettatori × prezzo biglietto |
| Cachet fisso | quota compagnia = cachet |
| Ripartizione | base = incasso − (costi concordati se la casella è attiva); quota compagnia = base × % compagnia; quota organizzatore = base × % organizzatore |
| Minimo garantito + % | quota compagnia = minimo + % × max(0, incasso − soglia); quota organizzatore = incasso − quota compagnia |
| **Margine compagnia** | quota compagnia + rimborsi − totale costi a carico compagnia |
Se manca un dato necessario: la voce mostra "—" e sotto compare una riga `text-caption ink-muted` "Inserisci spettatori e prezzo biglietto per calcolare". Margine negativo: `danger` + icona `TrendingDown` + testo "Margine negativo" (come Fase 1 §8.3). Ammesso ma segnalato: ripartizione con base negativa → "I costi superano l'incasso: la base di ripartizione è 0." Arrotondamento al centesimo (`round half away`). Disclosure "Come si calcola" sempre presente.

### 6.5 Componenti

| Componente | Scopo |
|---|---|
| `ProposalsTab` | Lista + "Nuova proposta"; carica per `opportunityId` |
| `ProposalCard` | Singola proposta (6.2) |
| `ProposalFormDialog` | Form (6.3) |
| `ProposalModeField` | `RadioGroup` a card-radio con descrizione di una riga per modalità (riusa `RadioGroup` con `options[].description` se supportato, altrimenti `fieldset` nativo) |
| `CostSplitTable` | Tabella costi per parte (2 colonne importi + totali) |
| `PaymentScheduleField` | Ripetitore scadenze |
| `ProposalSimulator` | 6.4 (la logica è una funzione pura `calcProposal(mode, values, scenario)` in `lib/`, testabile) |
| `MoneyInput` | `Input` importo con prefisso €, parsing it-IT (se non già in `form-utils.tsx`: estrarlo da lì) |

```ts
interface Proposal {
  id: string; opportunityId: string; number: number;      // "Proposta 2"
  mode: ProposalMode; status: ProposalStatus; isReference: boolean;
  fixedFee?: number | null; guaranteedMinimum?: number | null; ticketPrice?: number | null;
  companyPct?: number | null; organizerPct?: number | null; thresholdAmount?: number | null;
  costsDeductedBeforeSplit?: boolean;
  costs: Record<'travel' | 'board' | 'crew' | 'equipment' | 'promotion' | 'other', { company?: number | null; organizer?: number | null }>;
  reimbursements?: number | null; taxNote?: string; paymentSchedule: { id: string; label: string; dueDate: string | null; amount: number | null }[];
  agreementUrl?: string; notes?: string; updatedAt: string;
}
interface ProposalCardProps {
  proposal: Proposal;
  onEdit: (id: string) => void; onSetStatus: (id: string, s: ProposalStatus) => void;
  onSetReference: (id: string) => void; onDuplicate: (id: string) => void; onDelete: (id: string) => void;
}
interface ProposalSimulatorProps { proposal: Proposal; defaultAttendance?: number | null }
interface ProposalFormDialogProps { open: boolean; onOpenChange: (o: boolean) => void; opportunityId: string; proposal?: Proposal; onSaved: (p: Proposal) => void }
```

### 6.6 Effetto sull'`EconomicsCard`

Se esiste una proposta di riferimento con dati sufficienti: Valore previsto = quota compagnia (dello scenario salvato come "spettatori previsti" sulla trattativa, se presente; altrimenti cachet fisso / minimo garantito, che non dipendono dagli spettatori), Costi previsti = totale costi a carico compagnia, con riga `text-caption ink-muted` "Da Proposta 2 (di riferimento)" e link "Vai alle proposte". Senza proposta di riferimento restano i campi manuali di Fase 1. Un valore derivato è sola lettura e il pulsante "Modifica" lo spiega ("Modifica la proposta di riferimento"). Per la modalità `split` senza spettatori previsti, il valore previsto è "Da definire".

---

## 7. Date e repliche — `/distribuzione/calendario`

### 7.1 Mockup desktop — vista Mese (>= lg)

```
┌────────────────────────────────────────────────────────────────────────────────────────────────┐
│ Calendario · Le mani                       [Importa .ics] [Esporta .ics v] [+ Nuova data]       │
│ 11 date · 2 opzionate · 6 confermate · 3 svolte                                                 │
│ [Alert warn] 2 date passate sono ancora «Confermata»: segnale come svolte e compila il consuntivo. [Mostra] │
│ [<] [Oggi] [>]  gennaio 2027        (Mese)(Settimana)(Lista)        [x] Mostra attività da fare │
│ Stato: (Opzionata)(Confermata)(Svolta)(Annullata)   [Cerca luogo…]                              │
│ ┌ Tabella "Calendario gennaio 2027" ───────────────────────────────────────────────────────┐   │
│ │ lun    mar    mer    gio    ven    sab    dom                                              │   │
│ │ 28     29     30     31     1      2      3                                                │   │
│ │ …                                                                                          │   │
│ │ 15     16     17     18     19     20     21                                               │   │
│ │ [CalendarCheck 21:00 Teatro Verdi]   [CalendarClock Circolo ARCI Isolotto]                 │   │
│ │ 22  [CircleCheckBig Piemonte dal Vivo +1 altra]                                            │   │
│ └────────────────────────────────────────────────────────────────────────────────────────────┘ │
└────────────────────────────────────────────────────────────────────────────────────────────────┘
```
Vista Settimana (>= lg): 7 colonne giorno, ciascuna con l'elenco delle date del giorno (chip più ampi: ora, luogo, città, stato, progetto con "Tutti"). Sotto `lg` la settimana diventa elenco verticale per giorno.

Vista Lista: `Table caption="Elenco date"`, raggruppata per mese (righe-intestazione `th scope="colgroup"`), colonne: **Data e ora** (`button` che apre il Drawer, `isRowHeader`), **Luogo** (organizzazione · città), **Progetto** (da `md`, se Tutti), **Stato** (Badge), **Cachet / quota** (da `lg`: importo atteso, o "Da definire"), **Consuntivo** (da `xl`: Badge "Consuntivo da compilare" per svolte senza dati, "Compilato" altrimenti). Ordine cronologico crescente; default per mobile.

### 7.2 Mockup mobile

```
┌──────────────────────────────┐
│ Calendario · Le mani         │
│ 11 date                      │
│ [+ Nuova data]               │
│ [Importa .ics] [Esporta v]   │
│ (Mese)(Lista)  ← Tabs segmented; "Settimana" non offerta < md
│ [<]  gennaio 2027  [>] [Oggi]│
│ Filtri (1)                   │  Drawer bottom: stato, cerca, layer attività
│ ┌ mese compatto ───────────┐ │
│ │ l m m g v s d            │ │
│ │ 18 19 20 [21·1] 22 …     │ │  giorno con date: numero + conteggio "1"
│ └──────────────────────────┘ │
│ 21 gennaio 2027 (1 data)     │  pannello del giorno selezionato (h2)
│ ┌──────────────────────────┐ │
│ │ [Confermata] 21:00       │ │
│ │ Teatro Verdi · Firenze   │ │
│ │ Le mani                  │ │
│ └──────────────────────────┘ │
└──────────────────────────────┘
```
Default < md: **Lista**. Il valore scelto si ricorda in `localStorage cr.calendar.view`; la prima volta: `mese` >= lg, `lista` altrimenti.

### 7.3 Componenti

| Componente | Scopo |
|---|---|
| `CalendarPage` | Header, filtri, vista, import/export, Drawer host |
| `CalendarToolbar` | Navigazione periodo, selettore vista (`Tabs segmented`), filtri stato (`Tag`), layer attività |
| `MonthGrid` | Tabella mese (`<table>`) |
| `WeekView` | 7 giorni, colonne >= lg |
| `PerformanceList` | Vista lista (`Table`) |
| `PerformanceChip` | Elemento data dentro cella/giorno (stato + ora + luogo) |
| `DayPanel` | Elenco del giorno scelto (mobile e click su "+n altre") |
| `PerformanceStatusBadge` | Badge 3 |
| `PastUnclosedAlert` | Alert "date passate ancora Confermata" |
| `PerformanceDrawer` | Dettaglio data, tab Dettagli / Economia e consuntivo (7.4) |
| `PerformanceFormDialog` | Crea/modifica (7.5) |
| `ActualsForm` | Consuntivo (7.6) |
| `IcsExportMenu`, `IcsImportDialog` | 7.7, 7.8 |

```ts
interface Performance {
  id: string; projectId: 'le-mani' | 'penelope'; status: PerformanceStatus;
  startsAt: string;                       // ISO con ora; allDay se senza ora
  allDay?: boolean; endsAt?: string | null;
  organizationId: string; organizationName: string; address?: string; city?: string;
  opportunityId?: string; contactId?: string; contactName?: string;
  proposalId?: string;                    // proposta accettata/di riferimento
  expectedFee?: number | null;            // cachet / quota attesa (non inventato)
  expectedCosts?: number | null;
  logistics?: string; technicalNotes?: string; ticketUrl?: string;
  actuals?: PerformanceActuals | null; updatedAt: string;
}
interface PerformanceActuals {
  attendance?: number | null; boxOffice?: number | null; companyShare?: number | null;
  costs: Record<'travel' | 'board' | 'crew' | 'equipment' | 'promotion' | 'other', number | null>;
  invoiced?: number | null; collected?: number | null; notes?: string;
}
interface CalendarToolbarProps {
  view: 'month' | 'week' | 'list'; onViewChange: (v: CalendarToolbarProps['view']) => void;
  anchor: string; onAnchorChange: (iso: string) => void;
  statuses: PerformanceStatus[]; onStatusesChange: (s: PerformanceStatus[]) => void;
  showActivities: boolean; onShowActivitiesChange: (b: boolean) => void;
  periodLabel: string;                    // "gennaio 2027" — anche annuncio live
}
interface MonthGridProps {
  month: string;                          // YYYY-MM
  items: Performance[]; activities?: { id: string; title: string; dueAt: string }[];
  showProject: boolean; selectedDay?: string; today: string;
  onOpen: (id: string) => void; onSelectDay: (iso: string) => void; onCreateOnDay?: (iso: string) => void;
}
interface PerformanceChipProps { item: Performance; showProject: boolean; compact?: boolean; onOpen: (id: string) => void }
interface PerformanceDrawerProps { performanceId: string | null; tab: 'dettagli' | 'economia'; onTabChange: (t: PerformanceDrawerProps['tab']) => void; onClose: () => void }
```

### 7.4 Specifiche

**MonthGrid** — `<table>` con `<caption class="sr-only">Calendario gennaio 2027</caption>`, `<th scope="col" abbr>` per i giorni (lun–dom, settimana italiana), `<td>` per giorno con `<time datetime>` (numero), chip come `<button>` in una `<ul>`. **Niente `role="grid"`**: la navigazione è per Tab tra le date (non per frecce) per non promettere un pattern che non implementiamo; la vista Lista è l'alternativa equivalente. Giorni di altri mesi: numero `ink-muted-strong`, chip ammessi. Oggi: numero in cerchio `accent` + `sr-only` "oggi" (non solo colore). Max 3 chip per cella (>= xl; 2 altrimenti), poi `Button variant="ghost" size="sm"` "+{n} altre" (apre `DayPanel` in un Popover/dialog `size="sm"`). Cella min-h `--cal-cell-min-h`. Clic su una cella vuota non fa nulla; il pulsante "+" nella cella (visibile al focus/hover, `IconButton label="Nuova data il {gg mmm}"`) apre `PerformanceFormDialog` con data precompilata.
**PerformanceChip** — `button` con icona di stato (3) + ora (`tabular-nums`) + luogo troncato; nome accessibile completo "{stato}, {data e ora}, {luogo}, {progetto}"; con progetto = Tutti, il progetto è nel nome accessibile e, da `xl`, come testo breve visibile ("Le mani"). Annullata: stile "outline" con testo `ink-muted-strong` (mai barrato).
**Navigazione periodo** — `IconButton` "Mese precedente"/"Mese successivo" (o "Settimana …"), `Button secondary` "Oggi"; `periodLabel` in `<h2>` con `aria-live="polite"` (annuncia il cambio periodo). Tasti rapidi NON richiesti.
**Layer attività** — `Switch` "Mostra attività da fare": mostra scadenze come micro-voce con icona `ListChecks` e testo "Attività: {titolo}" (non cliccabile oltre il link all'attività). Default spento; persistito in `?attivita=1`.
**Barra stati** — `Tag` toggle (`role="group" aria-label="Stato della data"`); default Opzionata + Confermata + Svolta (le Annullate nascoste, con "Mostra annullate" via Tag).
**Alert "date passate ancora Confermata"** — `Alert tone="warn"` con `action` "Mostra" (applica `stato=confirmed` + ordina per data nella Lista); visibile se count > 0; "Segna come svolta" per riga nel Drawer. Mai automatico.
**PerformanceDrawer** (`Drawer size="lg"`, `?rep=`):
```
┌ Teatro Verdi — 21 gen 2027, 21:00 ───────────────────────────────[X]┐
│ Le mani · Firenze (FI)        [Confermata] [Consuntivo da compilare] │
│ [Segna come svolta]  [Cambia stato v]                [Torna alla trattativa] │
│ Dettagli | Economia e consuntivo                                     │
│ Luogo/indirizzo · Referente · Trattativa (link) · Biglietteria (link)│
│ Logistica · Note tecniche · Attività promozionali (lista + "Aggiungi")│
│ footer: [Modifica]  [Esporta .ics]                    [Elimina…]     │
└──────────────────────────────────────────────────────────────────────┘
```
Stati: caricamento (skeleton), 404 (`EmptyState error` "Data non trovata"), errore con Riprova. "Attività promozionali" elenca le attività di tipo Promozione evento collegate (link a `?opp=`), con `Button ghost` "Aggiungi attività promozionale" (precompila tipo e trattativa). Campi assenti = "Da completare".
**Cambio stato** (`Cambia stato` menu radio, come `MoveToStageMenu`): 
| Transizione | Comportamento |
|---|---|
| → Confermata (da Opzionata) | Dialog leggero: Nota facoltativa + `Checkbox` "Sposta la trattativa in «Confermato»" (preselezionata se la trattativa è in fase 1–8) |
| → Svolta | Se la data è futura: `ConfirmDialog` "La data è futura. Segnarla come svolta?". Poi Toast `ok` con azioni "Compila il consuntivo" e "Annulla". Se `actuals` vuoto compare Badge "Consuntivo da compilare" e suggerimento attività "Consuntivo post-evento" (Alert info nel tab Economia: "Pianifica attività «Consuntivo post-evento» [Pianifica]") |
| → Annullata | `ConfirmDialog tone="danger"` con Nota facoltativa (motivo), conferma "Annulla la data" |
| Riapertura (da Annullata/Svolta) | Dialog con scelta stato di destinazione (Opzionata/Confermata) |
Ogni cambio entra nello storico (utente, data, nota) mostrato in fondo al tab Dettagli (`ol`, stessa forma di `StageHistoryList`).

### 7.5 `PerformanceFormDialog` ("Nuova data" / "Modifica data", `size="lg"`)

| Campo | Controllo | Regole |
|---|---|---|
| Progetto * | `RadioGroup` | preselezionato dal progetto globale; se la trattativa è scelta, bloccato |
| Organizzazione * | `OrganizationCombobox` | obbligatorio "Scegli un'organizzazione."; bloccata se c'è trattativa |
| Trattativa | combobox trattative dell'organizzazione/progetto | facoltativa; se scelta imposta org/progetto e propone referente |
| Data * / Ora | `Input type=date` + `Input type=time` (facoltativa → "tutto il giorno") | "Indica la data." |
| Stato * | `RadioGroup` Opzionata / Confermata / Svolta / Annullata | default Opzionata; "Svolta" abilita il consuntivo |
| Indirizzo | `Input` (precompilato dall'organizzazione, modificabile) | facoltativo |
| Referente | `Select` referenti dell'organizzazione | facoltativo |
| Proposta collegata | `Select` proposte della trattativa | facoltativa; se scelta, "Cachet / quota attesa" si propone dalla proposta (sola lettura con link) |
| Cachet / quota attesa, Costi previsti | `MoneyInput` | facoltativi, >= 0; "Da definire" se vuoti |
| Logistica, Note tecniche | `textarea` | max 2000 |
| Link biglietteria/prenotazione | `Input type=url` | `https://`, "Inserisci un indirizzo valido che inizi con https://" |
Minimi: **Progetto, Organizzazione, Data**. Duplicato (stessa organizzazione + stessa data) → 409 `Alert warn` "Hai già una data il {data} presso {luogo}. [Apri esistente]" (non bloccante lato UI: il server decide). Footer, scarto modifiche e errori come Fase 1 §8.

### 7.6 Consuntivo (`ActualsForm`, tab "Economia e consuntivo" del Drawer)

Visibile come sola lettura finché la data non è "Svolta" (messaggio `Alert info`: "Il consuntivo si compila dopo la replica."); da "Svolta" il pulsante primario "Compila consuntivo" (`Dialog size="lg"`, `nested`).
```
┌ Consuntivo · Teatro Verdi, 21 gen 2027 ──────────────────────────────[X]┐
│ Presenze [___]   Incasso biglietteria [€ ____]   Quota compagnia [€ ____]│
│ Quota organizzatore € —  (calcolata = incasso − quota compagnia)          │
│ Costi sostenuti dalla compagnia                                           │
│ Viaggio [€ __] Vitto/alloggio [€ __] Personale tecnico [€ __]              │
│ Noleggio [€ __] Promozione [€ __] Altri costi [€ __]    Totale € —         │
│ Importo fatturato [€ ____]  Importo incassato [€ ____]                     │
│ Note [____________________________]                                       │
│ Margine consuntivo  € —  (quota compagnia − costi)   ( calcolato )        │
│                                     [Annulla]  [Salva consuntivo]         │
└────────────────────────────────────────────────────────────────────────────┘
```
Regole: presenze intero >= 0; "Calcola dalla proposta" (`Button ghost`) propone la quota compagnia con la simulazione sulla base di incasso e presenze inserite (solo suggerimento, modificabile); la quota organizzatore e il margine sono calcolati (sola lettura); margine negativo `danger` + `TrendingDown`. "Fatturato/incassato" e le scadenze di pagamento restano informativi (nessun controllo fiscale). Tutti i campi facoltativi: un consuntivo parziale è ammesso e il Badge "Consuntivo da compilare" scompare quando almeno presenze, incasso o quota compagnia sono valorizzati ("Consuntivo parziale" se mancano campi chiave: presenze, incasso, quota compagnia, costi). Nella vista sola lettura: `<dl>` con importi `tabular-nums`, margine in evidenza.

### 7.7 Esporta `.ics`

`Button secondary leadingIcon=Download trailingIcon=ChevronDown` "Esporta .ics" → menu Radix: "Date visibili nel calendario" · "Tutte le date confermate" · "Solo questa data" (solo nel Drawer). Il file contiene solo date nello stato selezionato dai filtri (default: Opzionata e Confermata; le Opzionate sono esportate come provvisorie — dettaglio tecnico per backend, 15.2). Download via link/`blob`; stato `loading` sul bottone; esito Toast `ok` "Calendario esportato (12 date)"; errore Toast `danger`; con 0 date il menu mostra la voce `disabled` con testo "Nessuna data da esportare" (non `aria-disabled` silenzioso).

### 7.8 `IcsImportDialog` ("Importa da .ics", `size="lg"`, 2 passi)

```
Passo 1 di 2 — Scegli il file
┌──────────────────────────────────────────────────────────────┐
│ Seleziona un file .ics esportato da un altro calendario.     │
│ [ Scegli file… ]   nessun file selezionato      (max 1 MB)   │
│ Verrà letto solo per proporti le date: puoi controllarle prima.│
│                                      [Annulla]  [Avanti]     │
└──────────────────────────────────────────────────────────────┘
Passo 2 di 2 — Controlla le date
│ Progetto per le date importate *  (•) Le mani ( ) Penelope    │
│ Stato iniziale *  [Opzionata v]                               │
│ [ ] Seleziona tutte (8)                         Selezionate: 5│
│ [x] 21 gen 2027 21:00 · «Replica Le mani» · Teatro Verdi, Firenze   │
│       Organizzazione  [Teatro Verdi (abbinata) v]   ← combobox│
│ [ ] 22 gen 2027 · «Prova» · —     [Già importata] (disabilitata) │
│ [ ] senza data · «Promemoria»  [Saltata: manca la data]        │
│                          [Indietro] [Annulla] [Importa 5 date] │
```
Controllo file = `<input type="file" accept=".ics,text/calendar">` nativo con `Button` che lo attiva (etichetta `sr-only` + testo "nessun file selezionato" in `aria-live`). Righe come `ImportTeatroDialog` Fase 1 (`Checkbox`, stato "Già importata" per `UID` già presente, checkbox disabilitata + link "Apri"). L'organizzazione è abbinata per nome del luogo se univoca (badge "Abbinata"), altrimenti `Select` "Scegli organizzazione" (obbligatoria per riga; se manca: la riga resta importabile con `Alert` "Organizzazione da completare"? **No**: Organizzazione obbligatoria, la riga resta non importabile finché non scelta, con testo "Scegli l'organizzazione"). Esito: Toast `ok` "{n} date importate come {stato}, {s} saltate" + azione "Mostra"; saltate con motivo elencate in `Alert warn` in fondo. Errori: file non `.ics`/vuoto/troppo grande/non leggibile → `Alert danger` in passo 1 con causa; 0 eventi → `EmptyState compact` "Nessun evento nel file". Eventi ricorrenti (RRULE): non espansi, `Alert info` "Le ricorrenze non sono supportate: importato solo il primo evento" (comportamento da confermare, 15.2).

### 7.9 Stati della schermata

| Stato | Comportamento |
|---|---|
| Caricamento | Toolbar attiva; griglia/lista con skeleton (`aria-busy`, `sr-only` "Caricamento del calendario…") |
| Vuoto assoluto | `EmptyState variant="page"` icona `CalendarDays` "Nessuna data in calendario" "Registra le date opzionate e confermate delle repliche, oppure importale da un file .ics." primary "Nuova data" secondary "Importa .ics" |
| Periodo senza date | La griglia resta visibile; sopra `EmptyState compact live` "Nessuna data a gennaio 2027" + pulsante "Vai alla prossima data" se esiste |
| Nessun risultato (filtri) | `EmptyState inline live` "Nessuna data con questi filtri" + Reimposta |
| Errore server | `Alert danger` "Non riesco a caricare il calendario" + Riprova |
| Errore azione | Toast `danger` + stato invariato (rollback) |

---

## 8. Materiali (link per produzione) — `/distribuzione/materiali`

Una "produzione" corrisponde al progetto (Le mani / Penelope). I materiali sono **link** esterni; nessun upload. L'obiettivo UX è evitare l'invio di versioni obsolete (spec §9): la versione approvata è il primo elemento visibile e l'unica pre-proposta nelle email.

### 8.1 Mockup desktop

```
┌──────────────────────────────────────────────────────────────────────────────────────────┐
│ Materiali · Le mani                                              [+ Nuovo materiale]      │
│ 9 materiali · 5 tipi con versione approvata · 2 senza                                     │
│ ┌ Versioni approvate ─────────────────────────────────────────────────────────────────┐   │
│ │ Dossier        v3 · approvato 12 gen 2027  [Approvato] [Condivisibile] [Apri ↗][Copia]│  │
│ │ Trailer        v2 · approvato 3 gen 2027   [Approvato] [Condivisibile] [Apri ↗][Copia]│  │
│ │ Scheda tecnica [! Nessuna versione approvata]  (Alert-like riga warn)  [Aggiungi]     │  │
│ └─────────────────────────────────────────────────────────────────────────────────────┘   │
│ [Cerca…]  Tipo [Tutti v]  Stato [Tutti v]  Visibilità [Tutte v]            [Reimposta]    │
│ ┌ Tabella "Tutti i materiali" ───────────────────────────────────────────────────────┐   │
│ │ NOME ↕           TIPO ↕    VERSIONE ↕  STATO ↕     VISIBILITÀ  LINGUA  AGGIUNTO ↕  ⋯   │
│ │ Dossier 2027     Dossier   v3          [Approvato] Condivisibile IT    12 gen 2027 [⋯] │
│ │ Dossier 2026     Dossier   v2          [Obsoleto]  Condivisibile IT    4 dic 2026  [⋯] │
│ └─────────────────────────────────────────────────────────────────────────────────────┘   │
└──────────────────────────────────────────────────────────────────────────────────────────┘
```
Mobile: header + azione, `ApprovedMaterialsPanel` come elenco di `Card as="li"` (tipo, versione, stato, due pulsanti 40px), filtri in Drawer bottom, tabella con colonne Nome (+ sottoriga "Tipo · v3") e Stato; il resto `hideBelow`. Con progetto "Tutti" appare la colonna/Badge Progetto.

### 8.2 Componenti

| Componente | Scopo |
|---|---|
| `MaterialsPage` | Header, pannello approvate, filtri, tabella |
| `ApprovedMaterialsPanel` | Una riga per tipo con la versione approvata o "Nessuna versione approvata" |
| `MaterialsTable` | `Table` con ordinamento e menu riga |
| `MaterialStatusBadge`, `MaterialVisibilityBadge` | Badge 3 |
| `MaterialLinkActions` | `ButtonExternalLink` "Apri" + `IconButton` "Copia link" |
| `MaterialFormDialog` | Crea / modifica / nuova versione (`size="md"`) |
| `ApproveMaterialDialog` | Conferma approvazione (con effetto sull'obsoleto) |
| `ApprovedMaterialPicker` | Selettore usato dal compositore email (9.6) |

```ts
interface Material {
  id: string; projectId: 'le-mani' | 'penelope'; name: string; type: MaterialType;
  version: number; versionLabel?: string; status: MaterialStatus; visibility: MaterialVisibility;
  language?: string;                 // 'it', 'en'…
  url: string; notes?: string; addedAt: string; approvedAt?: string | null; approvedBy?: string;
}
interface ApprovedMaterialsPanelProps {
  materials: Material[]; types: MaterialType[]; loading?: boolean;
  onAdd: (type?: MaterialType) => void; onCopy: (m: Material) => void;
}
interface MaterialFormDialogProps {
  open: boolean; onOpenChange: (o: boolean) => void;
  material?: Material;               // modifica
  basedOn?: Material;                // "Nuova versione": precompila tipo/nome/lingua, version = max + 1, stato = bozza
  defaultType?: MaterialType; onSaved: (m: Material) => void;
}
```

### 8.3 Specifiche

- **Pannello versioni approvate**: `<section aria-labelledby>` `Card`, `<ul>` con una riga per tipo previsto (11 tipi, solo quelli con almeno un materiale o "attesi": il default mostra Dossier, Sinossi, Scheda tecnica, Trailer, Video integrale, Foto — i tipi mancanti restano nell'elenco con riga warn; configurabile). Riga: tipo, "v{n}" `tabular-nums`, "approvato il {data}", badge stato (ok), badge visibilità, `MaterialLinkActions`. Riga senza approvata: `Badge warn` `TriangleAlert` "Nessuna versione approvata" + `Button ghost size="sm"` "Aggiungi". Evidenza ulteriore: la riga approvata ha `border-l-4 border-ok` come rinforzo decorativo (il significato è nel Badge).
- **Tabella** (`Table caption="Tutti i materiali"`): colonne `name` (button → modifica, `isRowHeader`), `type`, `version`, `status`, `visibility` (da `lg`), `language` (da `xl`), `addedAt` (da `md`), azioni. Ordine predefinito: tipo, poi versione decrescente. **Obsoleto**: Badge neutral `Archive` "Obsoleto" + testo `ink-muted-strong` + `sr-only` "(non usare)": nessun `opacity`.
- **Link**: dominio mostrato come testo ("drive.google.com"), mai il token/URL lungo; icona per ospite noto (`HardDrive` per Drive, `Video` per YouTube/Vimeo, altrimenti `Link2`) — decorativa. "Apri" = `ButtonExternalLink` (nuova scheda, `sr-only` "si apre in una nuova scheda"). "Copia link" = `IconButton` `Copy` `label="Copia link: {nome}"` → Toast `ok` "Link copiato" + annuncio `role="status"`; se `navigator.clipboard` non disponibile: seleziona il testo in un `Input readOnly` nel Toast/Popover.
- **Menu riga** (`IconButton MoreHorizontal`, label "Azioni per {nome}"): Apri link · Copia link · Modifica · **Approva** (se bozza) · Segna come obsoleto · **Nuova versione** · Elimina (`ConfirmDialog`; solo bozze/obsoleti non referenziati).
- **Approva**: `ApproveMaterialDialog` (`ConfirmDialog`-like): "Approvare «{nome}» v{n}? La versione approvata attuale (v2, 12 dic 2026) diventerà obsoleta." conferma "Approva e rendi obsoleta la precedente". Una sola approvata per (progetto, tipo, lingua). Toast `ok` con "Annulla". Se il materiale ha visibilità "Interna", `Alert warn` nel dialog: "Questo materiale è interno: non potrà essere inserito nelle email."
- **`MaterialFormDialog`**: Nome* (2–200), Tipo* (`Select` 11 tipi), Progetto* (se "Tutti"), Versione* (intero >= 1, default max+1 del tipo; `versionLabel` facoltativa "es. rev. teatro"), Stato* (`RadioGroup` Bozza / Approvato / Obsoleto; "Approvato" applica la regola sopra), Visibilità* (`Select`, default Interna), Lingua (`Select` it/en/altro), Link* (`Input type=url`, https, "Inserisci un indirizzo che inizi con https://"; hint per Video integrale: "Usa un link riservato, non un allegato pesante" e per Drive "Controlla che il link sia condiviso con chi lo riceverà"), Data aggiunta (`type=date`, default oggi, non futura), Note. Minimi: **Nome, Tipo, Link**.
- **Stati**: caricamento (pannello 4 righe skeleton + tabella `loading`); vuoto assoluto `EmptyState page` icona `FolderOpen` "Nessun materiale per {progetto}" "Aggiungi i link a dossier, trailer e foto: l'app ti mostrerà sempre l'ultima versione approvata." primary "Nuovo materiale"; nessun risultato; errore `Alert danger` + Riprova; link non valido lato server (422) → `Field.error`.
- **Nessuna verifica automatica della raggiungibilità del link** (richiederebbe richieste verso Drive): fuori ambito, visibile come testo "Link non verificato" assente per non promettere ciò che non facciamo.

### 8.4 Materiali approvati nella trattativa

`OpportunitySummary` ha una nuova card **"Materiali approvati"** (Riepilogo, dopo "Referenti"): elenco compatto (tipo, v, data, `MaterialLinkActions`) delle versioni approvate **condivisibili** del progetto della trattativa; vuota: `EmptyState compact` "Nessun materiale approvato" + `ButtonLink` "Vai ai materiali". Serve a copiare il link giusto quando si compila un'email; non duplica dati.

---

## 9. Email (IMAP), timeline, modelli

Principio: lettura IMAP, mai invio. L'app abbina i messaggi alle trattative (indirizzi dei referenti, Message-ID/References) e li mostra nella timeline; l'utente scrive la mail nel proprio client usando bozze copiabili.

### 9.1 Impostazioni > Email — configurazione casella

```
┌ Casella email (IMAP) ────────────────────────────────────────────────────────────────┐
│ Serve a collegare le email scambiate con le trattative. L'app legge soltanto: non invia.│
│ Stato: [Connessa] ultima sincronizzazione 9 dic 2026, 10:42     [Sincronizza ora]     │
│ Server *  [imap.example.it       ]   Porta * [993]   Sicurezza * [SSL/TLS v]          │
│ Utente *  [nome@example.it       ]   Password *  [••••••••••• (salvata)] [Cambia]      │
│ Cartelle da leggere  [x] Posta in arrivo  [x] Posta inviata  (altre: [__________])    │
│ Leggi le email degli ultimi [ 90 ] giorni alla prima sincronizzazione                 │
│ Webmail                                                                                │
│ Indirizzo della webmail [https://webmail.example.it/]                                 │
│ Modello di link al messaggio (facoltativo) [https://…/?_search={subject}]  [v] Guida  │
│                      [Verifica connessione]  [Annulla]  [Salva casella]               │
└────────────────────────────────────────────────────────────────────────────────────────┘
```
- Stato: Badge `Non configurata` (neutral `Mail`) · `Connessa` (ok `PlugZap`) · `Errore di connessione` (danger `Unplug`, causa leggibile: "Autenticazione non riuscita", "Certificato non valido", "Server non raggiungibile") · `Sincronizzazione in corso` (info, `Spinner`).
- Password: campo `type=password` **solo scrittura**: mai ritornata dal server; in modifica mostra il segnaposto "Password salvata" e un `Button ghost` "Cambia" che sblocca il campo. `autocomplete="new-password"`; `Field` hint "Con Gmail/Microsoft usa una password per app". Nessuna password in URL/log/toast.
- "Verifica connessione": azione asincrona; `loading` con testo "Verifico…", poi `Alert ok` "Connessione riuscita: 2 cartelle trovate" o `Alert danger` con causa e come correggere; `aria-live`. Non salva. "Salva casella" abilita la sincronizzazione; senza verifica riuscita compare `Alert warn` non bloccante "Non hai verificato la connessione".
- "Sincronizza ora": asincrona (richiesta + stato) come l'esecuzione manuale delle fonti (`fonti-spec.md` §5): Toast "Sincronizzazione avviata"; il badge di stato aggiorna a "in corso" e poi all'esito; errori in `Alert`.
- Modello di link: token ammessi `{messageId}` (Message-ID URL-encoded) e `{subject}`. Guida in disclosure ("Non tutte le webmail supportano il link diretto: in quel caso lascia vuoto, apriremo la webmail e ti copieremo l'oggetto"). Anteprima del link con un messaggio d'esempio. Validazione: https, solo token noti: "Il token {x} non è supportato."
- Privacy (testo sempre visibile, `text-caption ink-muted`): "Vengono importate solo le email di referenti già presenti nelle trattative; il contenuto si legge qui come testo semplice." *(Il comportamento esatto di filtro lato server va confermato: 15.2.)*
- Rimozione collegamento casella: `Button variant="danger" ghost` "Scollega casella" → `ConfirmDialog` "I thread già collegati restano; la sincronizzazione si interrompe." (non cancella nulla).

Mobile: tutti i campi a 1 colonna; i pulsanti si impilano full width (primario in alto).

### 9.2 Impostazioni > Email — Modelli (elenco e editor)

```
┌ Modelli email ─────────────────────────────────────────────── [+ Nuovo modello] ┐
│ Sono bozze da copiare: l'app non invia nulla.                                    │
│ Email iniziale — Penelope        Penelope   Email iniziale   [Modifica][⋯]       │
│ Email iniziale — Le mani         Le mani    Email iniziale   [Modifica][⋯]       │
│ Follow-up (generico)             Entrambi   Follow-up        [Modifica][⋯]       │
└──────────────────────────────────────────────────────────────────────────────────┘
```
`EmailTemplateFormDialog` (`size="lg"`; da `lg` due colonne Modifica | Anteprima, sotto `lg` `Tabs segmented` "Modifica | Anteprima"):

| Campo | Regole |
|---|---|
| Nome* | 2–120; univoco per progetto |
| Progetto* | Le mani / Penelope / Entrambi |
| Tipo* | Email iniziale / Follow-up / Altro (il suggerimento di 9.6 sceglie per tipo) |
| Oggetto* | `Input`, supporta variabili |
| Corpo* | `Textarea` (testo semplice), `Button` "Inserisci variabile" (menu Radix) che inserisce `{{nome}}` alla posizione del cursore |

Variabili (elenco chiuso, mostrato nel menu con descrizione): `{{organizzazione}}`, `{{referente}}` (nome del referente principale), `{{ruolo_referente}}`, `{{progetto}}`, `{{titolo_spettacolo}}`, `{{mittente}}` (utente corrente), `{{data_primo_invio}}`, `{{link_dossier}}`, `{{link_trailer}}`, `{{link_video}}` (questi tre = versione **approvata condivisibile**, vedi 9.6). Una variabile sconosciuta è errore: "La variabile {{x}} non esiste." Anteprima: dati di esempio fittizi etichettati "Esempio" (mai dati reali di organizzazioni). I testi iniziali dei modelli (struttura §13.1–13.3) li fornisce il PO: la UI li crea vuoti ("Crea dai modelli di partenza" propone la sola struttura, con segnaposto `{{…}}`, nessun testo artistico inventato: durata, sinossi, crediti non confermati restano non scritti).
Stati: elenco vuoto `EmptyState compact` "Nessun modello" + "Crea dai modelli di partenza" (3 scheletri) e "Nuovo modello"; caricamento; errore. Elimina → `ConfirmDialog`. Duplica dal menu. Chiusura con modifiche → "Scartare le modifiche?".

### 9.3 Timeline della trattativa: thread collegati

Nel tab **Attività** la sezione "Storico" è una timeline unica (attività completate/annullate + thread email) ordinata per data decrescente. Sopra la lista:
```
│ [Aggiungi attività…]                       [Scrivi email] [Collega email…]               │
│ Mostra: (Tutto) (Attività) (Email)        ← Tag toggle in role=group                      │
│ ┌ Alert info: Anna Rossi ha risposto il 9 dic. [Sposta in «Risposta ricevuta»] [Ignora] ┐│
│ DA FARE (2) …                                                                            │
│ STORICO                                                                                  │
│  [Mail] Re: Proposta di programmazione — Le mani    [Email] [Risposta ricevuta]          │
│         3 messaggi · ultimo 9 dic 2026 · Anna Rossi, Chiara Cappelli                     │
│         «Grazie, ci piacerebbe vedere il video integrale…»                               │
│         [Mostra messaggi v]   [Apri nella webmail ↗]   [⋯]                               │
│  ● Telefonata · 9 dic 2026 · Chiara   Esito: richiesto dossier                           │
```
Mobile: stessa struttura impilata; "Apri nella webmail" e "Mostra messaggi" su riga propria 40px.

`EmailThreadItem`: icona `Mail`, oggetto (h3 `text-body` 600), Badge "Email", Badge direzione dell'ultimo messaggio (Ricevuta/Inviata), partecipanti (max 3 + "+n"), conteggio, data ultimo, anteprima testo (2 righe, **solo testo**, niente HTML renderizzato né immagini remote), disclosure "Mostra messaggi" (`aria-expanded`) → `<ol>` di messaggi (mittente, data `<time>`, anteprima fino a ~500 caratteri, indicatore "allegati: n" senza scaricare). Il corpo completo si legge in webmail ("Apri nella webmail"). Menu `⋯`: "Copia oggetto" · "Scollega dalla trattativa" (`ConfirmDialog`: il thread torna "non abbinato").
- Pulsante **"Apri nella webmail"**: `ButtonExternalLink variant="ghost" size="sm" leadingIcon=ExternalLink` (nuova scheda). Con modello di link: apre l'URL risolto. Senza modello ma con indirizzo webmail: apre la webmail e mostra Toast `info` "Cerca: «{oggetto}»" con azione "Copia oggetto". Senza indirizzo: pulsante sostituito da `Button` "Copia oggetto" e hint `text-caption` "Imposta l'indirizzo della webmail in Impostazioni > Email" (`Link`). `aria-label` = "Apri nella webmail: {oggetto}".
- "Risposta ricevuta" (rilevata automaticamente quando l'ultimo messaggio di un thread con un messaggio inviato è in arrivo da un referente della trattativa): `Alert tone="info"` in cima al tab Attività (una per trattativa, la più recente) con azioni "Sposta in «Risposta ricevuta»" (apre `StageChangeDialog`, mai automatico) e "Ignora" (rimuove l'alert per quel thread, resta nello storico). Visibile solo se la fase è 1–4. Una risposta non azzera da sola la catena di follow-up: lo fa lo spostamento di fase.
- Filtro Tutto/Attività/Email: `Tag` toggle (`aria-pressed`), URL non necessario; annuncio `role="status"` "{n} elementi".
- Stati: caricamento thread (3 righe skeleton in timeline, `aria-busy`); casella non configurata → nel posto della sezione email: `Alert tone="info"` "Collega la casella email per vedere qui le conversazioni" + `ButtonLink` "Impostazioni email" (compare una volta, sopra la timeline, se la casella non è mai stata configurata); errore sync → `Alert danger` "Non riesco ad aggiornare le email" + Riprova (la timeline delle attività resta usabile); nessun thread collegato → nessun elemento e, con filtro Email, `EmptyState compact` "Nessuna email collegata" "Le conversazioni con i referenti compaiono qui. Puoi collegarne una a mano." + `Button` "Collega email…".

### 9.4 Collegamento manuale di un messaggio non abbinato

`UnmatchedEmailsDialog` (`Dialog size="lg"`, `nested` se aperto dal Drawer), due modalità:
- `mode="opportunity"` (da "Collega email…" nel tab Attività): elenco dei messaggi non abbinati, selezione multipla, pulsante "Collega a «{organizzazione}»".
- `mode="all"` (da `/distribuzione/attivita`, `?emailnonabbinate=1`): ogni riga ha un `OpportunityCombobox` "Scegli trattativa" e un pulsante "Collega"; conteggio nel pulsante di pagina.
```
┌ Email non abbinate ─────────────────────────────────────────────────[X]┐
│ Messaggi arrivati o inviati a indirizzi che non appartengono a nessun referente. │
│ [Cerca per mittente o oggetto…]            Ultimi [90 v] giorni         │
│ ( ) Re: Proposta di programmazione   da: info@teatro-x.it   9 dic 2026  │
│     «…» snippet                                    [Apri nella webmail ↗]│
│ [x] Disponibilità marzo              da: segreteria@…        5 dic 2026  │
│ Aggiungi anche l'indirizzo mittente come referente   [ ] (facoltativo)  │
│                           [Annulla]   [Collega 1 messaggio]             │
└──────────────────────────────────────────────────────────────────────────┘
```
Regole: `Checkbox` per riga (nome = oggetto, descrizione = mittente · data); "Collega N" disabilitato con 0; opzione `Checkbox` "Aggiungi i mittenti come referenti" apre dopo il collegamento `ContactFormDialog` precompilato (nessun salvataggio automatico di recapiti); Ignorare: `Button ghost` per riga "Ignora" (nasconde il messaggio dall'elenco; reversibile in un filtro "Ignorate", fuori Fase 2 minimo: solo nasconde). Stati: vuoto `EmptyState` "Nessuna email da abbinare" (positivo); caricamento 5 righe; errore + Riprova; esito Toast `ok` "{n} messaggi collegati" e il thread compare nella timeline.

### 9.5 Rilevamento risposta e invio (principi)
Nessun invio. Se la posta inviata contiene un messaggio non registrato come attività, compare nella timeline come thread (non crea attività). Opzionale: `Alert info` "Hai inviato un'email a Teatro Verdi il 9 dic. [Registra come Email iniziale]" che apre `CompleteActivityDialog` già compilato (decisione 15.3).

### 9.6 `EmailDraftDialog` — "Scrivi email" (bozza copiabile)

Entry point: tab Attività (pulsante "Scrivi email"), `NextActionCard` (per follow-up/invii), menu card pipeline "Scrivi email…". `Dialog size="lg"`, `nested`.
```
┌ Scrivi email · Teatro Verdi ───────────────────────────────────────[X]┐
│ Questa è una bozza: copiala e inviala dal tuo programma di posta.     │
│ Modello [Email iniziale — Le mani v]   Destinatario [Anna Rossi (a.rossi@…) v] │
│ [Alert warn] Mancano dati: «Referente» non indicato.  [Aggiungi referente]     │
│ Oggetto [Proposta di programmazione — Le mani, Voci Fuori Campo      ] [Copia]│
│ Corpo   [ textarea (modificabile)                                    ] [Copia]│
│ ─ Anteprima ───────────────────────────────────────────────────────────       │
│ Oggetto: …                                                                    │
│ Gentile Anna Rossi, … Dossier (v3, 12 gen 2027): https://…                    │
│ [Inserisci link approvato v]                                                  │
│ [Copia oggetto] [Copia testo] [Apri nel programma di posta]   [Chiudi]        │
└───────────────────────────────────────────────────────────────────────────────┘
```
- Modello preselezionato per contesto: fase 1–3 o nessun follow-up → tipo "Email iniziale"; attività follow-up → tipo "Follow-up". Filtro modelli per progetto della trattativa (+ "Entrambi").
- Le variabili si risolvono dai dati reali della trattativa. **Un dato mancante non si inventa e non si lascia silenziosamente vuoto**: nell'anteprima resta il segnaposto evidenziato `[referente da completare]` (`<mark>` `warn-soft` + `warn-text` + parentesi quadre = non solo colore), e il banner `Alert warn` elenca cosa manca con azione correttiva (apri form referente, ecc.). I pulsanti "Copia" restano attivi ma mostrano `Alert` di conferma se ci sono segnaposto non risolti: "Hai ancora 1 dato da completare. Copiare comunque?" (`ConfirmDialog`).
- `{{link_*}}` usa la versione **approvata e condivisibile** (8): l'anteprima mostra anche "(v3, 12 gen 2027)"; se non c'è: segnaposto non risolto "[dossier approvato da indicare]" con link a Materiali. `ApprovedMaterialPicker` permette di inserire altri link approvati; i materiali con visibilità "Interna" **non** compaiono; "Obsoleto/Bozza" non sono selezionabili (non esistono nel picker).
- Oggetto e corpo sono modificabili (`Input`/`Textarea`); le modifiche valgono solo per questa bozza (non cambiano il modello). "Salva come modello" è fuori Fase 2.
- Azioni: "Copia oggetto", "Copia testo" (testo semplice), entrambe con Toast `ok` e annuncio `role="status"` "Oggetto copiato". "Apri nel programma di posta" (`mailto:` con destinatario, oggetto; corpo incluso se < ~1.500 caratteri, altrimenti Toast "Testo troppo lungo: copialo") è **secondario** e facoltativo (decisione 15.3); non c'è alcun pulsante "Invia".
- Dopo la copia compare una riga `text-caption`: "Hai inviato l'email? [Registra come inviata]" → `CompleteActivityDialog` precompilato con tipo coerente (Email iniziale / Follow-up) e blocco "Prossimo passo" (4.3).
- Stati: caricamento modelli (skeleton); nessun modello → `EmptyState compact` "Nessun modello disponibile" + `ButtonLink` "Crea un modello" (Impostazioni > Email); nessun referente con email → `Alert warn` "Nessun referente con indirizzo email" + "Aggiungi referente"; errore server `Alert danger`.

### 9.7 Componenti e Props

| Componente | Scopo |
|---|---|
| `EmailSettingsCard` | Config IMAP (9.1) |
| `EmailTemplatesCard` / `EmailTemplateFormDialog` | Elenco e editor modelli (9.2) |
| `EmailThreadItem` | Elemento timeline (9.3) |
| `WebmailButton` | "Apri nella webmail" con i tre comportamenti |
| `ReplyDetectedAlert` | Alert risposta rilevata |
| `UnmatchedEmailsDialog` | 9.4 |
| `EmailDraftDialog` | 9.6 |
| `TemplatePreview` | Anteprima testo con evidenza dei segnaposto non risolti |
| `OpportunityCombobox` | Come `OrganizationCombobox` ma per trattative aperte (cmdk + Popover) |

```ts
interface EmailThread {
  id: string; subject: string; participants: { name?: string; email: string }[];
  messageCount: number; lastMessageAt: string; lastDirection: 'in' | 'out';
  snippet: string;                          // testo semplice
  messages?: { id: string; from: string; at: string; direction: 'in' | 'out'; snippet: string; attachments: number }[];
  webmailUrl?: string | null;               // già risolto dal server dal modello, se possibile
  replyDetected?: boolean;
}
interface EmailThreadItemProps {
  thread: EmailThread; webmail: { baseUrl?: string; template?: string };
  onUnlink: (id: string) => void; onCopySubject: (s: string) => void;
}
interface WebmailButtonProps { subject: string; messageUrl?: string | null; webmailBaseUrl?: string | null; size?: 'sm' | 'md' }
interface ImapSettings {
  host: string; port: number; security: 'ssl' | 'starttls'; username: string; passwordSet: boolean;   // la password NON ritorna mai
  folders: string[]; backfillDays: number; webmailBaseUrl?: string; webmailLinkTemplate?: string;
  status: 'not-configured' | 'connected' | 'error' | 'syncing'; lastSyncAt?: string | null; lastError?: string | null;
}
interface TemplateVars { organizzazione?: string; referente?: string; ruolo_referente?: string; progetto?: string; titolo_spettacolo?: string; mittente?: string; data_primo_invio?: string; link_dossier?: ApprovedLink; link_trailer?: ApprovedLink; link_video?: ApprovedLink }
interface ApprovedLink { url: string; version: number; approvedAt: string }
interface EmailDraftDialogProps {
  open: boolean; onOpenChange: (o: boolean) => void; opportunityId: string;
  suggestedTemplateType?: 'initial' | 'follow-up'; onMarkSent?: (type: string) => void;
}
interface TemplatePreviewProps { subject: string; body: string; vars: TemplateVars; onUnresolved?: (names: string[]) => void }
```

---

## 10. Report e KPI — `/distribuzione/report`

Cruscotto comune (progetto = Tutti) e vista per progetto (Le mani / Penelope) con il progetto globale: stessa pagina, stessa struttura; con un progetto scelto compaiono in più le sezioni specifiche (§12.2 / §12.3). **Tutti i valori derivano dai dati registrati** (nessun numero manuale; spec §12).

### 10.1 Mockup desktop (Tutti)

```
┌──────────────────────────────────────────────────────────────────────────────────────────┐
│ Report · Tutti i progetti                                         [Esporta CSV v]         │
│ Periodo: dal 10 nov al 9 dic 2026 (ultimi 30 giorni)                                     │
│ Periodo [Ultimi 30 giorni v]  (Dal [..] Al [..] se Personalizzato)  Responsabile [Tutti v]│
│ ┌ Anagrafica e lead ──────────────────────────────────────────────────────────────────┐  │
│ │ [Organizzazioni censite 128] [Verificate 94 · 73%] [Lead qualificati 31]             │  │
│ └──────────────────────────────────────────────────────────────────────────────────────┘  │
│ ┌ Contatti e follow-up ───────────────────────────────────────────────────────────────┐   │
│ │ [Contatti effettuati 42] [Tasso di risposta 38% · 16 su 42] [Follow-up in scadenza 5]│  │
│ └──────────────────────────────────────────────────────────────────────────────────────┘  │
│ ┌ Trattative ─────────────────────────────────────────────────────────────────────────┐   │
│ │ [Aperte 24] [Proposte inviate 6] [Valore previsto € 18.400] [Tasso di conversione —]  │  │
│ ┌ Date e repliche ────────────────────────────────────────────────────────────────────┐   │
│ │ [Opzionate 2] [Confermate 6] [Svolte 3]                                              │  │
│ ┌ Economia ───────────────────────────────────────────────────────────────────────────┐   │
│ │ [Ricavi confermati € 6.200] [Costi € 2.100] [Margine consuntivo € 1.350]             │  │
│ ┌ Bandi e call ───────────────────────────────────────────────────────────────────────┐   │
│ │ [Bandi/call in scadenza 4]                                                           │  │
│ ┌ Confronto progetti (solo Tutti) ── Table: indicatore | Le mani | Penelope ───────────┐   │
│ ┌ Motivi di perdita ── BarList (motivo, n, %) ─────────────────────────────────────────┐   │
└──────────────────────────────────────────────────────────────────────────────────────────┘
```
Con progetto scelto, dopo "Bandi e call":
- **Penelope** (§12.2): `Spazi censiti a Firenze`, `Spazi censiti a Prato` (due `KpiCard`), `Contatti per categoria` (`BarList`), `Date fissate per mese` (`BarList` per mese, con tabella), `Presenze`, `Incasso`, `Quota compagnia`, `Costi per replica` (media), `Margine per replica` (media) + tabella "Per replica" (data, luogo, presenze, incasso, quota, costi, margine).
- **Le mani** (§12.3): `Teatri per regione` (`BarList`), `Circuiti contattati`, `Festival contattati`, `Dossier inviati`, `Video richiesti/visionati` (KPI con stato "Non tracciato" se il dato non è registrato: `KpiCard` con valore "—" e helper "Non tracciato per ora": mai 0 finto), `Candidature inviate`, `Candidature ammesse`, `Date per regione` (`BarList`), `Cachet medio`, `Costi di tournée`, `Margine per replica` e `Margine per tournée` (tabella "Per tournée" se esiste raggruppamento; altrimenti solo per replica: decisione 15.3).

### 10.2 Mockup mobile

```
┌──────────────────────────────┐
│ Report · Le mani             │
│ [Esporta CSV v]              │
│ Periodo [Ultimi 30 giorni v] │
│ Filtri (1)  → Drawer bottom: periodo, date, responsabile │
│ Anagrafica e lead            │
│ ┌────────┐ ┌────────┐        │  KpiCard grid-cols-2
│ │Censite │ │Verific.│        │
│ │128     │ │94      │        │
│ Contatti e follow-up …       │
│ Date per regione             │
│ Piemonte  ▓▓▓▓▓ 4            │  BarList a tutta larghezza
│ Toscana   ▓▓▓ 3              │
│ [Mostra come tabella]        │
└──────────────────────────────┘
```

### 10.3 Componenti

| Componente | Scopo |
|---|---|
| `ReportPage` | Header, filtri periodo/responsabile, sezioni, export |
| `ReportFilters` | `Select` Periodo (Ultimi 30 giorni · Trimestre in corso · Anno in corso · Personalizzato), `Input type=date` Dal/Al (solo Personalizzato), `Select` Responsabile (utenti; mono-utente: nascosto se un solo utente) |
| `KpiSection` | `<section>` con h2 e griglia `KpiCard` (`grid-cols-2 lg:grid-cols-3`; 4 colonne a `xl` se i KPI sono 4) |
| `BarList` (nuovo) | Elenco di barre orizzontali con valore sempre scritto; alternativa a una libreria di grafici |
| `ReportTable` | Wrapper di `Table` per "Per replica", "Per tournée", "Confronto progetti" |
| `ChartDataToggle` | `Button ghost` "Mostra come tabella"/"Mostra come grafico" per ogni `BarList` |
| `ExportCsvMenu` | Menu di esportazione |

```ts
interface KpiValue { value: number | null; unit?: 'count' | 'currency' | 'percent'; numerator?: number; denominator?: number; unavailable?: 'not-tracked' | 'insufficient-data' }
interface BarListProps {
  title: string;                      // h3 + nome accessibile
  rows: { id: string; label: string; value: number; href?: string }[];
  unit?: 'count' | 'currency'; emptyText: string; maxRows?: number;   // default 8, poi "Mostra tutte (n)"
  tableCaption?: string;
}
interface ReportFiltersProps {
  period: '30d' | 'quarter' | 'year' | 'custom'; from?: string; to?: string; responsibleId?: string;
  users: { id: string; name: string }[]; onChange: (v: Omit<ReportFiltersProps, 'users' | 'onChange'>) => void;
}
interface ExportCsvMenuProps {
  datasets: { id: 'kpi' | 'performances' | 'opportunities'; label: string; description: string }[];
  onExport: (id: string) => Promise<void>;
}
```

### 10.4 Specifiche

- **`KpiCard`**: `label` = nome indicatore; `value` = formattato it-IT (`tabular-nums`); `helper` = formula o numeri a supporto ("16 su 42 contatti", "94 verificate su 128"); `tone`: `neutral` salvo `danger` per "Follow-up in scadenza" > 0 (icona `CalendarX`) e `warn` per "Organizzazioni da verificare"; `href` verso la pagina filtrata (Follow-up in scadenza → `/distribuzione/attivita`, Trattative aperte/Proposte → `/distribuzione/pipeline`, Date → `/distribuzione/calendario?stato=…`, Bandi in scadenza → `/bandi`, Organizzazioni → `/distribuzione/organizzazioni`). Un KPI con `href` è un solo link (nome accessibile "Trattative aperte: 24").
- **Valori non calcolabili**: tasso con denominatore 0 → "—" + helper "Nessun contatto nel periodo"; importi senza dati → "—" (distinto da € 0); `unavailable='not-tracked'` → "—" + helper "Non tracciato". `aria-label` del valore "non disponibile".
- **Formule** (disclosure "Come sono calcolati" in fondo alla pagina, sempre aperta nella stampa/CSV): tasso di risposta = contatti con risposta / contatti effettuati; tasso di conversione = trattative vinte / chiuse; margine consuntivo = ricavi effettivi − costi effettivi; margine previsto = ricavi previsti − costi previsti (spec §15). Periodo applicato a: contatti, proposte inviate, date svolte, costi e ricavi (per data della replica o dell'evento); i conteggi "stato attuale" (organizzazioni, aperte, follow-up in scadenza) ignorano il periodo e lo dichiarano nell'helper "oggi".
- **`BarList`**: `<figure>` con `<figcaption>` (titolo); `<ul role="list">` di righe: etichetta (testo), barra (`div aria-hidden`, track `sunken`, fill `accent`, larghezza proporzionale al massimo, minimo visibile 2px) e **valore numerico sempre scritto a destra** (`tabular-nums`), per cui la barra è ridondante. Righe cliccabili solo se `href`. Max 8 righe poi "Mostra tutte". "Mostra come tabella" sostituisce la lista con un `Table` (`caption` = titolo) — equivalente completo per lettori di schermo e per chi preferisce numeri. Nessuna animazione di crescita (reduced-motion safe). Un solo colore (accent) + etichette: non serve legenda.
- **Esporta CSV** (`Button secondary leadingIcon=Download trailingIcon=ChevronDown` "Esporta CSV"): menu con 3 dataset con descrizione ("Riepilogo KPI — indicatori con i filtri attuali", "Repliche e consuntivi — una riga per data", "Trattative — una riga per trattativa con fase e valore"). Rispetta periodo, progetto e responsabile correnti (testo "Con i filtri attuali" nel menu). Download immediato; stato `loading` sul menu item; Toast `ok` "CSV esportato: report-kpi-le-mani-2026-12-09.csv". Formato: UTF-8 con BOM, separatore `;`, decimali con virgola, date ISO `AAAA-MM-GG` (adatto a Excel italiano; decisione 15.3). Errore: Toast `danger` + riprova; nessun dato: voce `disabled` con motivo visibile.
- **Stati**: caricamento (`KpiCard loading` ovunque, `BarList` 4 righe skeleton, `aria-busy`, `sr-only` "Caricamento del report…"); vuoto assoluto (nessuna entità registrata) `EmptyState page` icona `ChartColumn` "Ancora nessun dato da riepilogare" "Registra organizzazioni, trattative e date: gli indicatori si calcolano da soli." primary "Vai alla pipeline"; periodo senza dati: KPI a 0/"—" con banner `Alert info` "Nessuna attività nel periodo scelto"; errore per sezione (`Alert danger` dentro `KpiSection` + Riprova locale, il resto resta); errore globale `Alert danger` + Riprova.
- **Annuncio**: cambiando filtri `role="status"` "Report aggiornato: {periodo}, {progetto}". Il periodo scelto è sempre scritto in testo sotto il titolo.

---

## 11. Impostazioni (pagina a sezioni)

`/impostazioni` resta una pagina: `PageHeader` + `Tabs variant="underline"` con `?sezione=`:

| Sezione | Contenuto |
|---|---|
| Generale | Il contenuto attuale invariato (profilo, aggiornamento automatico, siti integrati…) |
| Distribuzione | `FollowUpRulesCard` (4.2), `LossReasonsCard` (5.4) |
| Email | `EmailSettingsCard` (9.1), `EmailTemplatesCard` (9.2) |

Mockup desktop: tab sotto il titolo, contenuto in `Card as="section" padding="lg"` impilate (1 colonna, `max-w-3xl` per i form). Mobile: tab scrollabili (fade-x), card a 1 colonna; il footer di ogni card ha i pulsanti impilati. Ogni card ha il proprio "Salva" (nessun salvataggio globale); navigare tra tab con modifiche non salvate chiede "Scartare le modifiche?" (`ConfirmDialog`). Focus: cambiando tab il focus resta sulla tab (Radix). Stati per card: caricamento (campi skeleton), errore (`Alert danger` + Riprova), salvataggio (`loading`, campi disabilitati).
Tipi di dato esposti: motivi di perdita (`ConfigListItem[]`), regole (`FollowUpRules`), casella (`ImapSettings`), modelli (`EmailTemplate = { id; name; projectId: 'le-mani'|'penelope'|'both'; kind: 'initial'|'follow-up'|'other'; subject: string; body: string }`).

---

## 12. Token nuovi o estensioni (additivi, nessun valore esistente cambia)

Colori: solo token esistenti (`tokens.md`). Mappa colori-ruolo nuova:

| Ruolo | Token |
|---|---|
| Stato data Opzionata / Confermata / Svolta / Annullata | `gold-soft`+`gold-text` / `ok-soft`+`ok` / `info-soft`+`info` / outline `line-strong` + `ink-muted-strong` |
| Proposta Bozza / Inviata / Accettata / Rifiutata | outline / `info-soft`+`info` / `ok-soft`+`ok` / `danger-soft`+`danger` |
| Materiale approvato (rinforzo bordo sinistro) | `ok` (solo decorativo; il testo sta nel Badge) |
| Barra `BarList`: fill / track | `accent` / `sunken` |
| Segnaposto non risolto (anteprima email) | `warn-soft` fondo + `warn-text` testo + parentesi quadre |
| Oggi nel calendario | `accent` (cerchio) + `accent-ink` (numero) |

Layout:
| Token | Valore | Uso |
|---|---|---|
| `--cal-cell-min-h` | 7rem (>= xl), 6rem (lg) | altezza minima cella mese |
| `--cal-day-w-min` | 8rem | larghezza minima colonna vista settimana (scroll orizzontale sotto, con `region` focusabile) |
| `--bar-h` | 0.625rem (10px) | altezza barra `BarList` |
| `--container-form-settings` | 48rem (`max-w-3xl`) | larghezza form Impostazioni |

Il Drawer `lg` esiste (Fase 1 §6). Nessun nuovo z-index.

---

## 13. Audit accessibilità WCAG 2.1 AA

### 13.1 Esito: **A11Y: PASSA con 5 attenzioni di implementazione** (nessuna nuova coppia colore: tutte riusano `tokens.md` §10; da riverificare con axe al primo build)

### 13.2 Contrasto (nuove combinazioni, valori da `tokens.md`)
| Coppia | Rapporto chiaro / scuro | Esito |
|---|---|---|
| `gold-text` su `gold-soft` (Opzionata) | 5.43 / 6.25 | OK |
| `ok` su `ok-soft` (Confermata, Approvato, Accettata) | 4.97 / 6.64 | OK |
| `info` su `info-soft` (Svolta, Inviata, Risposta) | 5.60 / 7.0 | OK |
| `danger` su `danger-soft` (Rifiutata) | 5.34 / 5.79 | OK |
| `warn-text` su `warn-soft` (segnaposto email, Da chiudere) | 5.04 / 6.47 | OK |
| `accent` fill su `sunken` (barra BarList, UI 3:1) | 7.41 / 4.12 | OK |
| `accent-ink` su `accent` (oggi nel calendario, numero 12px+) | 8.54 / 4.77 | OK (non scendere sotto 12px) |
| `ink-muted-strong` su `sunken` (header settimana, giorni fuori mese) | 5.62 / 6.27 | OK |
| Bordo outline `line-strong` su `surface` (Annullata, Bozza) | 3.96 / 3.93 | OK (>= 3:1) |

### 13.3 Verifiche per requisito
| Requisito | Come è soddisfatto |
|---|---|
| 1.4.1 Uso del colore | Stato data/proposta/materiale/email = icona + testo; "oggi" = cerchio + `sr-only`; segnaposto = parentesi + colore; barre = valore scritto; margine negativo = icona + testo |
| 1.3.1 Struttura | h1 per pagina, h2 per sezioni/KPI group/giorno attivo, h3 per card proposta e thread; mese = `<table>` con `caption`, `th scope`, `time`; Lista/Materiali/Report = `Table`; costi per parte = `<table>`; `dl` per condizioni; `fieldset`/`legend` per modalità, prossimo passo, Tag di stato; `figure`/`figcaption` per `BarList` |
| 1.3.2 Ordine | DOM = visivo: calendario toolbar → alert → vista; settimana per giorno; report per sezioni; proposte: modalità → campi → costi → scadenze → stato |
| 1.4.4/1.4.10 Reflow | < md: Mese compatto + pannello del giorno, Lista di default, Settimana solo >= md (sotto, elenco verticale); KpiCard a 2 colonne; nessuno scroll bidimensionale tranne la settimana tra md e lg (`region` con `tabindex=0`, eccezione ammessa per contenuto tabellare) |
| 1.4.13 Contenuto su hover | Nessuna informazione solo in tooltip: formule in disclosure, motivi in testo, badge con testo |
| 2.1.1 Tastiera | Tutto operabile da tastiera: celle del mese tramite Tab tra chip; "Nuova data il…" raggiungibile con Tab; menu Radix con frecce/typeahead; riordino liste con pulsanti su/giù (niente drag); file input nativo; `RadioGroup` con frecce; Esc chiude solo il livello più alto (Dialog annidato) |
| 2.1.2 / 2.4.3 Focus | Dopo "Completa": focus sulla riga successiva; dopo cambio stato data: sul pulsante stato; dopo copia: resta sul pulsante; dopo collegamento email: sul thread comparso; chiusura Dialog annidato: torna al trigger nel Drawer (`onCloseAutoFocus`) |
| 2.4.6/2.4.7 | Label visibili ovunque (campi nascosti solo con `hideLabel` e Select con prima opzione esplicita); ring `focus` 2px su ogni controllo e chip |
| 2.5.8 | Bersagli >= 36px, 40px su `pointer: coarse` (chip calendario compatti 40px su mobile, `IconButton` su/giù, copia link) |
| 3.3.1–3.3.4 | Errori in italiano con correzione ("Le percentuali devono sommare 100."), riepilogo `role="alert"`, hint formati (importi, URL https, token webmail), `ConfirmDialog` prima di annullare date, eliminare proposte, scollegare thread/casella, copiare con dati mancanti; azioni "Annulla" nei Toast |
| 3.3.7-like (aiuto) | Formule e "Come si calcola" sempre disponibili; `autocomplete="off"` per importi, `new-password` per la password IMAP |
| 4.1.2 | `label` su ogni `IconButton` ("Sposta su «…»", "Copia link: …", "Mese successivo", "Rimuovi scadenza 2", "Azioni per Proposta 2"); pulsanti ripetuti con contesto; `aria-pressed` sui Tag; `aria-expanded` sulle disclosure; `aria-current="date"` sul giorno corrente |
| 4.1.3 Messaggi di stato | `role="status"`: cambio periodo calendario/report, risultati filtro, copia riuscita, collegamento email, completamento attività con follow-up creato, esito run/sync asincrone; `role="alert"` per errori di salvataggio e connessione IMAP |
| 2.3.3 Reduced motion | Nessuna animazione di barre/griglie; `Spinner` degli stati "in corso" statico con testo; `scrollIntoView` con `behavior:'auto'`; transizioni Drawer/Dialog solo fade |
| Sicurezza e a11y email | Contenuto email solo testo (niente HTML/immagini remote): evita XSS, tracking pixel e problemi di contrasto/dir del contenuto; `lang` del thread non assunto |

Attenzioni:
1. **Calendario mese**: non promettere `role="grid"`; mantenere la navigazione a Tab e la Lista come alternativa pari livello (in cima alla toolbar, nome "Lista"). Se in futuro si vorrà la navigazione a frecce, implementare tutto il pattern grid.
2. **Colore dei chip**: lo stato è nel testo/icona, mai solo nel fondo; verificare 3:1 del bordo outline "Annullata" su `canvas` e `sunken` (3.66 / 3.36 chiaro: OK).
3. **Dialog annidati** (Proposta, Consuntivo, Completa, Bozza email, Collega email): richiedono la prop `nested` di Fase 1 §9 e il ritorno del focus al trigger; verificare con più livelli (Drawer → Dialog → ConfirmDialog).
4. **BarList**: se la `<figure>` ha molte righe, "Mostra come tabella" deve essere raggiungibile prima della lista (ordine DOM: titolo → toggle → contenuto).
5. **Anteprima email**: `<mark>` per i segnaposto non deve essere l'unico segnale; anche testo `[… da completare]` e banner riepilogativo (già specificato). Copia: il testo copiato contiene il segnaposto in chiaro, non un marcatore HTML.

---

## 14. User flow

**Flusso A — Dal primo invio al secondo follow-up**
1. Scheda trattativa → "Scrivi email" → modello "Email iniziale — Le mani"; banner "Mancano dati: referente" → "Aggiungi referente" → torna alla bozza. "Copia testo" → invia dal proprio client → "Registra come inviata".
2. `CompleteActivityDialog` (Email iniziale): suggerito "Follow-up 1 il 21 dic (finestra 21–23)"; spunta "Sposta in «In attesa di risposta»" → "Segna come completata". Annuncio "Attività completata. Creato Follow-up 1 per il 21 dic."
3. Il 21 dic: Attività → "Prossimi 7 giorni / Oggi" → Completa Follow-up 1 (esito "nessuna risposta") → suggerito Follow-up 2 (finestra 7–10 g.l.). Idem. Dopo Follow-up 2: dialog di decisione → "Sposta in «Da ricontattare in futuro»" con data.
4. Se nel frattempo arriva una risposta: la timeline mostra il thread e l'Alert "Anna Rossi ha risposto" → "Sposta in «Risposta ricevuta»".

**Flusso B — Proposta e conferma data**
Tab Proposte → "Nuova proposta" → modalità "Minimo garantito + %" → minimo, prezzo biglietto, % compagnia, costi per parte → Salva. Simulazione con spettatori → margine. "Segna come inviata" → Attività "Invio proposta economica" completata (flusso A). Accettata → Alert "Sposta in «Confermato»" → conferma → tab Date → "Nuova data" (precompilata) → Opzionata → Confermata.

**Flusso C — Dopo la replica**
Calendario → banner "1 data passata ancora Confermata" → Drawer → "Segna come svolta" → Toast "Compila il consuntivo" → presenze, incasso, quota compagnia, costi → margine calcolato → Salva. Suggerita attività "Consuntivo post-evento" (se non completata). Report → "Margine consuntivo" aggiornato.

**Flusso D — Import .ics e export**
Calendario → "Importa .ics" → file → passo 2: progetto, stato iniziale Opzionata, abbinamento organizzazioni (riga senza organizzazione bloccata) → "Importa 5 date". "Esporta .ics" → "Tutte le date confermate" → download.

**Flusso E — Materiali giusti nell'email**
Materiali → "Nuova versione" del dossier (v3) → "Approva" (la v2 diventa obsoleta) → in "Scrivi email" `{{link_dossier}}` mostra "(v3, 12 gen 2027)"; un materiale "Interno" non è selezionabile.

**Flusso F — Configurare la casella**
Impostazioni > Email → server/utente/password → "Verifica connessione" (Alert ok) → "Salva casella" → "Sincronizza ora" (Toast "avviata") → i thread compaiono nelle timeline; i non abbinati in Attività → "Email non abbinate (3)" → collegare a mano.

**Flusso G — Lettura dei risultati**
Report (Tutti) → confronto progetti → scegli "Penelope" nel selettore → sezioni specifiche → "Esporta CSV" → "Repliche e consuntivi".

---

## 15. Dipendenze, assunzioni, decisioni aperte

### 15.1 Per frontend-dev
1. `Dialog` `nested` (Fase 1 §9) è bloccante per quasi tutti i nuovi flussi.
2. Componenti nuovi: `ConfigListEditor`, `BarList`, `MoneyInput` (o estrazione da `form-utils`), `OpportunityCombobox`, `MonthGrid`/`WeekView`/`PerformanceChip`, `TemplatePreview`, `WebmailButton`, `CostSplitTable`, `PaymentScheduleField`; `RadioGroup` con `description` per opzione (verificare, altrimenti `fieldset` nativo). Nessuna libreria nuova (niente libreria calendario o grafici: griglia mese e barre sono HTML/Tailwind). Date: `Intl.DateTimeFormat('it-IT')`, aritmetica su giorni lavorativi in una funzione pura testabile.
3. `CalendarPage` oggi fuori da `DistribuzioneLayout` in `App.tsx`: spostarla dentro per ereditare i Drawer host. `Settings` a sezioni con `Tabs`.
4. Icone da verificare: `ChartColumn`, `CircleCheckBig`, `FilePen`, `MailQuestion`, `PlugZap`, `Unplug`, `ClipboardList`. Fallback in §3.
5. Le funzioni di calcolo (`calcProposal`, margini, suggerimento follow-up, `addBusinessDays`) vanno in `lib/` come funzioni pure per i test di test-engineer.

### 15.2 Per backend-dev (solo esigenze UI)
Regole follow-up, motivi di perdita (con `requiresNote`, archiviazione), proposte (struttura 6.5) con "di riferimento", repliche con `actuals` e storico stato, import/export `.ics` (UID per duplicati; export con STATUS provvisorio per Opzionata, ricorrenze: policy da definire), materiali con unicità "approvata" per (progetto, tipo, lingua) e regola di obsolescenza automatica, IMAP in sola lettura con abbinamento a referenti/Message-ID, endpoint "non abbinati" e "collega/scollega", template di link webmail con token, "sync ora" asincrona, modelli email e variabili, KPI aggregati con periodo/progetto/responsabile con numeratore e denominatore, CSV (`;`, BOM). La password IMAP non deve mai uscire dall'API.

### 15.3 Decisioni aperte per il PO
1. **Formula "minimo garantito + %"**: proposta = minimo + % × max(0, incasso − soglia), soglia default = minimo. Confermare (la spec dice solo "ripartizione dell'eventuale eccedenza").
2. **Costi detratti prima della ripartizione** (modalità B): casella facoltativa; confermare se serve anche per C.
3. **Giorni lavorativi**: escludere festività italiane? Chi le fornisce (server vs libreria)?
4. **Suggerimento al 2° follow-up**: confermare "Chiedimi cosa fare" come predefinito.
5. **Registrazione dell'invio**: basta il clic manuale "Registra come inviata" o vogliamo anche il rilevamento dalla posta inviata (Alert "Hai inviato un'email…")? Confermare anche "Apri nel programma di posta" (`mailto:`) o solo copia.
6. **Webmail**: confermare quale servizio e se il link diretto al messaggio è disponibile; altrimenti vale il fallback "apri + copia oggetto".
7. **Privacy IMAP**: solo email di referenti noti, o tutta la casella con elenco "non abbinate"? (L'UI supporta entrambi: con "solo referenti noti" l'elenco non abbinate si limita ai mittenti sconosciuti nei thread già avviati.)
8. **Prossima azione "fissata a mano"**: oggi è sempre l'attività aperta più vicina; serve poter "fissare" un'altra attività come prossima?
9. **Tipi attesi nel pannello materiali** (Dossier, Sinossi, Scheda tecnica, Trailer, Video integrale, Foto) e lingue ammesse.
10. **Tournée**: esiste un raggruppamento di repliche in tournée (per il "margine per tournée" di §12.3)? Altrimenti solo per replica.
11. **Layer attività nel calendario** (calendario follow-up §17.3): confermare o rimandare.
12. **Esportazione CSV**: separatore `;` e decimale `,` per Excel italiano, o `,`/`.` standard?
