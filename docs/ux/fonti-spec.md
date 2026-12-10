# Fonti dati (`/fonti`) e "Call ricorrenti" — specifica UX per frontend-dev

Riferimenti: `docs/analysis/connectors-design.md` (§2 entità `DataSource`, `DataSourceRuns`, `PageChangeEvents`; §5.2 API `/api/sources`; §6.10 `PageMonitor` e
`CallRicorrente`), `docs/ux/shell-spec.md`, `docs/ux/tokens.md`, `docs/ux/crm-fase1-spec.md` (pattern Drawer/Table/filtri), `docs/ux/crm-fase2-spec.md`.
Nessun codice TSX: le `interface Props` sono contratti di progetto. Nei mockup `[icona]` = segnaposto `lucide-react` (niente emoji).

Indice: 1 Principi e riuso · 2 Route e URL · 3 Metadati UI (salute, stato run, policy) · 4 Schermata `/fonti` · 5 Esecuzione manuale (flusso asincrono) ·
6 Drawer fonte · 7 Cambi pagina · 8 Sotto-pagina Bandi "Call ricorrenti" · 9 Token · 10 Audit a11y · 11 User flow · 12 Dipendenze e decisioni aperte.

---

## 1. Principi e riuso

1. Riuso dei componenti reali: `PageHeader`, `PageContainer`, `KpiCard`, `Table` (+ `Column`, `SortState`), `Tabs`/`TabsContent`/`TabNav`, `Badge`, `Tag`, `Switch`, `Select`, `SearchField`,
   `Drawer`, `Dialog`/`ConfirmDialog`, `Alert`, `EmptyState`, `Skeleton`/`Spinner`, `useToast`, `ButtonLink`/`ButtonExternalLink`, `IconButton`, `ReliabilityBadge` (da `components/crm/badges`).
   Token solo quelli di `tokens.md` (nuovi: sezione 9, minimi).
2. **Onestà sullo stato**: una fonte è "in salute" solo se lo dice `GET /api/sources/health`; la UI non deduce nulla da sola (nessun calcolo di Stale/Failing lato client).
3. **Un cambio pagina è un segnale, non una verità**: il testo non dice mai "bando aperto/nuovo bando" ma "la pagina è cambiata: verifica sul sito ufficiale" (§6.10).
4. **Conformità visibile**: licenza e obblighi di attribuzione, politica robots.txt e User-Agent (con eventuali eccezioni motivate) sono sempre leggibili senza hover; le eccezioni sono evidenziate (icona + testo), mai nascoste.
5. **Esecuzione manuale asincrona**: l'API non esegue, mette in coda (`202`); la UI mostra "In coda → In esecuzione → Esito" senza bloccare e senza promettere tempi precisi.
6. Il progetto globale (Le mani/Penelope/Tutti) **non** filtra Fonti dati (come da `projectScoped={false}` di `SourcesPage`); la sotto-pagina Call ricorrenti ha un filtro locale "Per progetto".
7. Ogni schermata: caricamento (Skeleton), vuoto (`EmptyState`), errore server (`Alert danger` + "Riprova"), nessun risultato con filtri. Date it-IT, relative ("3 ore fa", "tra 2 giorni") sempre accompagnate dalla data completa nel nome accessibile (`<time datetime>` + `title`-free: la data completa è nel testo `sr-only`).

---

## 2. Route e URL

| Path | Pagina | `<h1>` | Search param |
|---|---|---|---|
| `/fonti` | `SourcesPage` (sostituisce il placeholder) | Fonti dati | `tipo=casting\|bando\|lead\|monitor`, `salute=ok,stale,failing,blocked,disabled,never`, `abilitate=1`, `q`, `sort=<col>:<dir>`, `fonte=<id>` (Drawer), `ftab=panoramica\|run\|cambi` |
| `/bandi/call-ricorrenti` | `BandiRecurringCallsPage` (nuova sotto-pagina in `BandiLayout`) | Call ricorrenti | `q`, `cat`, `prog=penelope,lemani,entrambi,nd`, `ric=annuale,alterni,triennale,nd`, `mese=1..12`, `cambi=1`, `vista=elenco\|mesi`, `call=<id>` (Drawer) |

- `BANDI_TABS` (in `lib/nav.ts`) guadagna la tab **Call ricorrenti** (icona `Repeat`; fallback `CalendarClock`) dopo "Contatti"; aggiornare anche `TITLES` di `BandiLayout` e `EXTRA_NAV` (palette: "Call ricorrenti", keywords bandi/ricorrenti/scadenze).
- Titolo documento: "Fonti dati · CastingRadar", "Call ricorrenti · Bandi · CastingRadar" (regola shell-spec §2).
- Drawer con `push` (Indietro lo chiude), filtri con `replace`; `fonte` o `call` inesistente → Drawer con `EmptyState tone="error"` "Fonte non trovata" / "Call non trovata" + "Chiudi". Ritorno del focus al pulsante che ha aperto il Drawer.
- Nav: "Fonti dati" resta in Sistema. Il contatore di cambi pagina da rivedere è mostrato come `Badge` accent sulla voce solo se > 0 (opzionale, 12.3); non sostituisce il KPI nella pagina.

---

## 3. Metadati UI (contratto di presentazione)

```ts
type SourceKind = 'Casting' | 'Bando' | 'Lead' | 'PageMonitor';
type SourceHealth = 'Ok' | 'Stale' | 'Failing' | 'Blocked' | 'Disabled' | 'NeverRun';
type RunStatus = 'Never' | 'Running' | 'Success' | 'Partial' | 'Error' | 'Blocked' | 'Skipped';
type RunTrigger = 'Schedule' | 'Manual' | 'Startup';
type ScheduleMode = 'Manual' | 'Interval' | 'Cron';
type RobotsPolicy = 'Respect' | 'ReportOnly' | 'Ignore';
type UserAgentPolicy = 'Honest' | 'Browser';

interface SourceListItem {                      // da DataSourceDto (connectors-design §5.2)
  id: number; name: string; kind: SourceKind; connectorType: string; baseUrl?: string | null;
  regione?: string | null; category?: string | null; priority: number; isOfficial: boolean;
  isEnabled: boolean; isBuiltIn: boolean; isRunning: boolean; health: SourceHealth;
  scheduleMode: ScheduleMode; intervalMinutes?: number | null; cronExpression?: string | null; nextRunAt?: string | null;
  lastRun?: { at: string; status: RunStatus; found: number; eligible: number; new: number; durationMs?: number | null; error?: string | null } | null;
  lastSuccessAt?: string | null; consecutiveFailures: number;
  license: { name?: string | null; url?: string | null; notes?: string | null };
  robotsPolicy: RobotsPolicy; robotsExceptionReason?: string | null;
  userAgentPolicy: UserAgentPolicy; userAgentExceptionReason?: string | null;
  pendingPageChanges?: number;                  // eventi non rivisti (vedi 12.2: da esporre)
}
interface SourceRun {                            // DataSourceRuns
  id: number; startedAt: string; finishedAt?: string | null; trigger: RunTrigger; status: RunStatus;
  found: number; eligible: number; new: number; merged: number; skipped: number; error?: string | null; durationMs?: number | null;
}
interface PageChangeEvent { id: number; dataSourceId: number; sourceName: string; url: string; detectedAt: string; reviewedAt?: string | null }
```

Mappatura visiva (sempre icona + testo, mai solo colore). Testo secondario dentro i badge: `ink-muted-strong`.

| Salute | Tone Badge | Icona | Testo | Riga di spiegazione (Drawer/Alert) |
|---|---|---|---|---|
| Ok | ok | `CircleCheck` | In salute | — |
| Stale | gold | `Clock` | Non aggiornata | "L'ultimo successo è più vecchio di due volte l'intervallo previsto." |
| Failing | danger | `CircleX` | In errore | "Fallita {n} volte di fila. Il prossimo tentativo è rallentato automaticamente." |
| Blocked | warn | `Ban` | Bloccata | "Il sito vieta l'accesso automatico (robots.txt). Riprova non prima di 24 ore." |
| Disabled | neutral outline | `CirclePause` | Disattivata | "Non viene eseguita finché non la riattivi." |
| NeverRun | neutral outline | `CircleDashed` | Mai eseguita | "Ancora nessun run: puoi avviarlo a mano." |

| Stato run | Tone | Icona | Testo |
|---|---|---|---|
| Never | neutral outline | `CircleDashed` | Mai eseguita |
| Running | info | `LoaderCircle` (statica se reduced-motion) | In esecuzione |
| (richiesta inviata, non ancora presa in carico) | info outline | `Hourglass` | In coda |
| Success | ok | `CircleCheck` | Riuscito |
| Partial | warn | `TriangleAlert` | Parziale |
| Error | danger | `CircleX` | Errore |
| Blocked | warn | `Ban` | Bloccato da robots.txt |
| Skipped | neutral outline | `SkipForward` | Saltato (già in esecuzione) |

| Policy | Rappresentazione |
|---|---|
| robots `Respect` | testo "robots.txt: rispettato" (neutral outline `ShieldCheck`) |
| robots `ReportOnly` | "robots.txt: solo segnalazione" (gold `Eye`), spiegazione "Registra le violazioni ma non blocca (transitorio)" |
| robots `Ignore` | **warn** `TriangleAlert` "robots.txt: ignorato (eccezione)" + motivo visibile nel Drawer |
| UA `Honest` | "User-Agent: dichiarato" (neutral outline `Bot`) |
| UA `Browser` | **warn** `TriangleAlert` "User-Agent: da browser (eccezione)" + motivo nel Drawer |
| Tipo fonte | `Casting` `Clapperboard`, `Bando` `FileText`, `Lead` `Users`, `PageMonitor` `Eye` (decorative; il tipo è sempre scritto) |

Tempi: `lastRun.at` e `nextRunAt` → relativo ("2 h fa", "tra 3 giorni") + data completa `sr-only`; `ScheduleMode=Manual` → "Solo manuale"; fonte disattivata → "Disattivata"; `Interval` → "ogni 7 giorni / ogni 12 ore" (umanizzato da `intervalMinutes`); `Cron` → l'espressione in `<code>` (il Cron è rifiutato dalla validazione finché non c'è la libreria: UI pronta ma voce non offerta nel dialog di modifica).

---

## 4. Schermata `/fonti`

### 4.1 Mockup desktop (>= lg)

```
┌─────────────────────────────────────────────────────────────────────────────────────────────────────┐
│ Fonti dati                                                             [Aggiorna elenco]            │
│ 18 fonti · 15 attive                                                                                │
│ ┌ KPI ───────────────┬───────────────────┬───────────────────┬──────────────────────┐               │
│ │ Fonti attive       │ In salute         │ Da controllare    │ Cambi pagina da      │               │
│ │ 15 di 18           │ 11                │ 4 [!]             │ rivedere  3          │               │
│ │                    │                   │ non aggiornate,   │ [link: ?ftab…]       │               │
│ └────────────────────┴───────────────────┴───────────────────┴──────────────────────┘               │
│ [Alert info] Un cambio di pagina indica che il sito è cambiato, non che ci sia un nuovo bando.      │
│ (Tutte 18)(Casting 6)(Bandi 8)(Lead 1)(Monitor pagine 3)   ← Tabs segmented con conteggio          │
│ [Cerca fonte…]  Salute [Tutte v]  (Solo attive)                                  [Reimposta filtri] │
│ ┌ Tabella "Elenco delle fonti dati" ────────────────────────────────────────────────────────────┐  │
│ │ FONTE ↕           SALUTE ↕         ULTIMO RUN ↕        PROSSIMO RUN ↕  LICENZA   POLICY   ATTIVA  AZIONI │
│ │ ANAC PVL          [✓ In salute]    2 h fa [Riuscito]   tra 4 h         CC BY 4.0 robots: rispettato  (on) [Esegui ora][⋯] │
│ │ Bando · Italia                     12 trovati · 3 nuovi                [Attribuzione]  UA: dichiarato              │
│ │ EU SEDIA          [X In errore]    ieri [Errore]       tra 6 h         CC BY 4.0 …                  (on) [Esegui ora][⋯] │
│ │ Bando · Europa    3 fallimenti     HTTP 503                                                                       │
│ │ Regione Toscana   [Clock Non agg.] 9 dic [Riuscito]    tra 5 g         n.d.     …                    (on)  … [Cambio rilevato] │
│ │ Monitor pagine                                                                                                    │
│ └────────────────────────────────────────────────────────────────────────────────────────────────┘  │
│ ┌ Gestione manuale delle fonti ────────────────────────────────────────────────────────────────┐   │
│ │ Aggiungere o modificare fonti curate: [Bandi > Impostazioni]   Siti casting: [Impostazioni]   │   │
│ └────────────────────────────────────────────────────────────────────────────────────────────────┘ │
└─────────────────────────────────────────────────────────────────────────────────────────────────────┘
```
Sopra la tabella, se ci sono cambi pagina non rivisti: sezione compatta "Cambi pagina da rivedere" (7.2). Su `xl` la tabella mostra tutte le colonne; scende per `hideBelow` come in 4.4.

### 4.2 Mockup mobile (< md)

```
┌──────────────────────────────┐
│ Fonti dati                   │
│ 18 fonti · 15 attive         │
│ [KPI grid 2x2]               │
│ [Cerca…]        [Filtri (1)] │   Drawer bottom: tipo, salute, solo attive
│ Tipo: ‹(Tutte)(Casting)(Bandi)…›  Tabs segmented scrollabile (fade-x)
│ ┌ Tabella (2 colonne) ─────┐ │
│ │ FONTE            [⋯]     │ │
│ │ ANAC PVL                 │ │
│ │ [✓ In salute]            │ │
│ │ Ultimo run 2 h fa ·      │ │
│ │ prossimo tra 4 h         │ │
│ │ [Esegui ora]             │ │
│ │ EU SEDIA                 │ │
│ │ [X In errore] [Cambio…]  │ │
│ └──────────────────────────┘ │
└──────────────────────────────┘
```
Su < md la prima colonna ("Fonte") contiene nome (pulsante che apre il Drawer), sottoriga tipo · regione, Badge salute, riga "Ultimo run … · prossimo …" e il pulsante "Esegui ora" (40px). Le altre colonne usano `hideBelow`; nessuna modifica a `Table` richiesta (stesso approccio di Fase 1 §6.2). Il Drawer fonte occupa lo schermo intero.

### 4.3 Componenti

| Componente | Scopo (uno solo) | Reale / nuovo |
|---|---|---|
| `SourcesPage` | Compone header, KPI, filtri, tabella, Drawer | esiste (placeholder da sostituire) |
| `SourcesKpis` | Riga di 4 `KpiCard` | nuovo (usa `KpiCard`) |
| `SourceKindTabs` | Selettore tipo (`Tabs variant="segmented" size="sm"` con `count`) | nuovo wrapper di `Tabs` |
| `SourcesFilterBar` | `SearchField` + `Select` Salute + `Tag` "Solo attive" + Reimposta; Drawer bottom < md | nuovo |
| `SourcesTable` | Configura `Table` (colonne, sort, stati) | nuovo wrapper |
| `SourceHealthBadge` | Badge salute (sezione 3) | nuovo |
| `RunStatusBadge` | Badge stato run (sezione 3) | nuovo |
| `PolicyBadges` | robots + UA con evidenza delle eccezioni | nuovo |
| `LicenseCell` | Licenza + link + marcatore attribuzione | nuovo |
| `RunNowButton` | "Esegui ora" con stati asincroni (sezione 5) | nuovo (usa `Button`) |
| `SourceEnabledSwitch` | `Switch` riga con ottimismo e rollback | nuovo (usa `Switch`) |
| `PageChangesPanel` | Sezione "Cambi pagina da rivedere" (7.2) | nuovo |
| `SourceDrawer` | Dettaglio con tab Panoramica / Storico run / Cambi pagina | nuovo (usa `Drawer size="lg"`) |
| `RunHistoryList` | Storico run (6.3) | nuovo |
| `ScheduleDialog` | Modifica pianificazione (6.4) | nuovo (usa `Dialog`) |
| `ManualSourcesNote` | Collegamenti a Bandi > Impostazioni e Impostazioni | nuovo (sostituisce le card-link del placeholder, `Card`) |

```ts
interface SourcesKpisProps {
  data?: { enabled: number; total: number; ok: number; needsAttention: number; pendingPageChanges: number };
  loading?: boolean; onAttentionClick?: () => void;     // applica salute=stale,failing,blocked
}
interface SourcesFilters { kind?: SourceKind; health: SourceHealth[]; enabledOnly: boolean; q: string }
interface SourcesFilterBarProps { value: SourcesFilters; onChange: (v: SourcesFilters) => void; resultCount: number }
interface SourcesTableProps {
  items: SourceListItem[]; loading?: boolean; error?: { message: string; onRetry: () => void };
  sort: SortState; onSortChange: (s: SortState) => void;
  pendingRuns: Record<number, { requestedAt: string }>;       // stato locale "In coda"
  onOpen: (id: number) => void;
  onRunNow: (id: number) => Promise<void>;
  onToggleEnabled: (id: number, enabled: boolean) => Promise<void>;
}
interface SourceHealthBadgeProps { value: SourceHealth; consecutiveFailures?: number; size?: 'sm' | 'md' }
interface RunStatusBadgeProps { value: RunStatus | 'Queued'; size?: 'sm' | 'md' }
interface PolicyBadgesProps { robots: RobotsPolicy; userAgent: UserAgentPolicy; layout?: 'stacked' | 'inline' }
interface RunNowButtonProps {
  sourceName: string; disabled?: boolean; disabledReason?: string;
  state: 'idle' | 'requesting' | 'queued' | 'running'; onClick: () => void; size?: 'sm' | 'md';
}
interface SourceDrawerProps {
  sourceId: number | null; tab: 'panoramica' | 'run' | 'cambi'; onTabChange: (t: SourceDrawerProps['tab']) => void; onClose: () => void;
}
interface RunHistoryListProps {
  runs: SourceRun[]; loading?: boolean; error?: { message: string; onRetry: () => void };
  canLoadMore?: boolean; onLoadMore?: () => void;
}
interface PageChangesPanelProps {
  events: PageChangeEvent[]; loading?: boolean; error?: { message: string; onRetry: () => void };
  onReview: (id: number) => Promise<void>; onOpenSource: (id: number) => void;
}
```

### 4.4 Specifiche

**PageHeader**: `title` "Fonti dati", `meta` "{n} fonti · {m} attive", `description` "Stato di salute, licenze e pianificazione delle fonti che alimentano Casting, Bandi e Distribuzione."; `actions` = `Button variant="secondary" leadingIcon=RefreshCw` "Aggiorna elenco" (ricarica elenco e salute; `loading`, annuncio "Elenco aggiornato"). Nessuna azione primaria di pagina (le azioni sono per fonte).

**SourcesKpis** (`KpiCard`, `grid-cols-2 lg:grid-cols-4 gap-3`): 1 "Fonti attive" (valore "15 di 18"), 2 "In salute" (tone `ok`, icona `CircleCheck`), 3 "Da controllare" (tone `danger` se > 0, icona `TriangleAlert`, helper "non aggiornate, in errore o bloccate"; `href="?salute=stale,failing,blocked"`), 4 "Cambi pagina da rivedere" (tone `warn` se > 0, icona `Eye`, helper "pagine monitorate cambiate"; link a `?ftab=cambi` se i cambi sono visibili in pagina, altrimenti scrolla/mette il focus alla sezione 7.2). Valori derivati da `/api/sources/health`; errore: `—` con `aria-label="non disponibile"`; loading: `loading`.

**Alert informativo** (`tone="info"`, dismissibile, ricordato in `localStorage cr.sources.hintDismissed`): "Un cambio di pagina indica che il sito è cambiato, non che ci sia un nuovo bando. Controlla sempre la fonte ufficiale." Visibile solo se esistono fonti `PageMonitor`.

**Filtri**: `SourceKindTabs` (conteggi per tipo), `SearchField` "Cerca fonte" (nome, tipo di connettore, regione; debounce 200 ms), `Select` Salute (Tutte / In salute / Non aggiornate / In errore / Bloccate / Disattivate / Mai eseguite; la selezione multipla arriva dal KPI "Da controllare": quando il valore URL ha più stati il Select mostra "Da controllare (3 stati)" come opzione dedicata), `Tag` toggle "Solo attive" (`aria-pressed`), `Button ghost` "Reimposta filtri" (visibile solo con filtri attivi). Annuncio `role="status"` "{n} fonti". Mobile: `SearchField` + `Button secondary leadingIcon=SlidersHorizontal` "Filtri ({n})" → `Drawer side="bottom"` (salute, solo attive; il tipo resta nelle tab) con footer "Mostra {n} risultati" e "Reimposta".

**SourcesTable** (`Table caption="Elenco delle fonti dati"`, `density="comfortable"`, `stickyHeader`):

| Colonna | id | Ordinabile | Visibile da | Contenuto |
|---|---|---|---|---|
| Fonte | `name` | sì | sempre (`isRowHeader`) | `<button>` nome (apre `?fonte=id`); sottoriga `text-caption ink-muted`: "{Tipo} · {Regione}"; badge "Integrata" (neutral outline) se `isBuiltIn`, "Ufficiale" (neutral `BadgeCheck`) se `isOfficial`; su < md include anche salute, ultimo/prossimo run e `RunNowButton` |
| Salute | `health` | sì (ordine: Failing, Blocked, Stale, NeverRun, Ok, Disabled) | `md` | `SourceHealthBadge` (+ "Cambio rilevato" accent `GitCompare`/`FileDiff` se `pendingPageChanges>0`, cliccabile → Drawer tab Cambi) |
| Ultimo run | `lastRun` | sì | `md` | tempo relativo + `RunStatusBadge size="sm"`; sottoriga "{found} trovati · {new} nuovi" (`tabular-nums`) o, in errore, l'`error` tronco a 1 riga (testo completo nel Drawer) |
| Prossimo run | `nextRunAt` | sì | `lg` | relativo, "Solo manuale" o "Disattivata" |
| Licenza | `license` | no | `lg` | `LicenseCell`: nome (o "Non indicata" `ink-muted`), link `ButtonExternalLink` sul nome se c'è `url`, Badge outline "Attribuzione" (`Quote`) se ci sono `notes` |
| Policy | `policy` | no | `xl` | `PolicyBadges layout="stacked"` |
| Attiva | `enabled` | no | `md` | `Switch` con `aria-label="Attiva {nome}"` (`label` visivamente nascosta se serve) |
| Azioni | `actions` | no | sempre | `RunNowButton size="sm"` + `IconButton MoreHorizontal` "Altre azioni per {nome}" (Apri dettagli, Esegui ora, Attiva/Disattiva, Modifica pianificazione, Vai a «{call ricorrente}» se collegata) |

Ordinamento controllato, riflesso in `?sort=`; ordine predefinito: Da controllare (Failing, Blocked, Stale) prima, poi nome. Nessuna paginazione (decine di fonti); virtualizzazione non necessaria.

**Switch "Attiva"**: ottimistico con rollback; disattivando una fonte con run in corso: `ConfirmDialog` "Disattivare «{nome}»? Il run in corso termina, poi la fonte non verrà più eseguita." Toast `ok` "«{nome}» disattivata" con "Annulla" (riattiva). Errore → rollback + Toast `danger`. Le fonti `IsBuiltIn` si possono disattivare ma non eliminare (nessuna azione Elimina in questa pagina). Ogni modifica chiama `PUT /api/sources/{id}`.

**Riga "Da controllare" (Failing/Blocked/Stale)**: oltre al badge, la sottoriga dell'ultimo run mostra la causa breve (`lastRun.error` o "Bloccata da robots.txt"), così il problema è leggibile senza aprire il Drawer. Nessun bordo colorato/opacity.

### 4.5 Stati della schermata

| Stato | Comportamento |
|---|---|
| Caricamento iniziale | KPI `loading`; tabella `loading` (6 righe skeleton); `sr-only` "Caricamento delle fonti…" (`role="status"`) |
| Aggiornamento (polling o "Aggiorna elenco") | Contenuto visibile, barra sottile/`Spinner` sul bottone; nessun flash vuoto |
| Vuoto assoluto | (improbabile: le fonti integrate sono seedate) `EmptyState variant="page"` icona `Database` "Nessuna fonte configurata" "Le fonti integrate non sono state caricate. Aggiungi una fonte curata dalle impostazioni dei bandi." primary `to="/bandi/impostazioni"` "Impostazioni bandi" |
| Nessun risultato con filtri | `Table empty` = `EmptyState variant="inline" live` icona `SearchX` "Nessuna fonte con questi filtri" + "Reimposta filtri" |
| Errore server (elenco) | `Table error` = `Alert danger` "Non riesco a caricare le fonti" + "Riprova"; KPI `—` |
| Errore `health` ma non `sources` | Elenco visibile con salute `—` (`Badge neutral` "Salute non disponibile") + `Alert warn` "Non riesco a calcolare la salute delle fonti. [Riprova]" |
| Errore azione (run/switch) | Toast `danger` + riga invariata (vedi sezione 5) |
| Drawer 404 | `EmptyState error` "Fonte non trovata" |

### 4.6 Responsive

| Breakpoint | Layout |
|---|---|
| < md | Tabella a 2 colonne con Fonte arricchita (4.2), KPI 2x2, Tabs tipo scrollabili, filtri in Drawer bottom |
| md – lg | + Salute, Ultimo run, Attiva |
| >= lg | + Prossimo run, Licenza |
| >= xl | + Policy; `PageContainer variant="wide"` |

---

## 5. Esecuzione manuale (asincrona)

Contratto: `POST /api/sources/{id}/run` → `202` (richiesta accodata; il Worker la prende in carico al ciclo successivo, circa 30 s); `409` se la fonte è disabilitata o già in esecuzione; rate limit `source-run` (proposta: 10 ogni 10 minuti) → `429`. L'esito si legge da `GET /api/sources/{id}` / elenco (`isRunning`, `lastRun`).

### 5.1 Stati di `RunNowButton`

| Stato | Aspetto | Testo / nome accessibile |
|---|---|---|
| `idle` | `Button secondary size="sm" leadingIcon=Play` | "Esegui ora" / `aria-label="Esegui ora: {nome}"` |
| `requesting` | `loading`, `aria-busy`, disabilitato | "Richiesta…" |
| `queued` | `Button` `disabled` + `Hourglass` | "In coda" / `aria-label="{nome}: richiesta in coda"` |
| `running` | `disabled` + `LoaderCircle` (statica con reduced-motion) | "In esecuzione" |
| disabilitato per fonte disattivata | `disabled` + riga di spiegazione (testo visibile sotto in Drawer; in tabella `Tooltip` **non** unico: il motivo è anche nel menu azioni "Esegui ora" `disabled` con descrizione) | "Esegui ora" |
Un pulsante `disabled` non deve essere l'unico modo per capire perché: nel Drawer compare sempre la riga `text-caption` "Non disponibile: la fonte è disattivata" / "Già in esecuzione".

### 5.2 Flusso

1. Clic su "Esegui ora" → `requesting` → `202`.
2. La UI salva localmente `pendingRuns[id] = { requestedAt }`, mostra `queued` e Toast `info` "Richiesta inviata per «{nome}». Il programma la avvierà tra pochi istanti." (nessuna promessa di durata; i run lunghi, es. file ANAC, possono richiedere minuti).
3. **Polling** dell'elenco ogni 5 s finché c'è almeno un `pendingRuns` o una fonte con `isRunning` (con tetto di 10 minuti per fonte, poi rallenta a 30 s). Il polling si ferma a pagina in background (`document.hidden`) e riparte al ritorno. Nessun polling a vuoto.
4. Transizioni: `isRunning=true` → `running`; `lastRun.at >= requestedAt` e `isRunning=false` → `idle` + esito: Toast `ok` "«{nome}»: {new} nuovi su {found} trovati" (Success), `warn` "«{nome}»: completato con avvisi" (Partial), `danger` "«{nome}»: errore — {causa}" (Error), `warn` "«{nome}»: bloccata da robots.txt" (Blocked); annuncio equivalente in `role="status"` (le notifiche non devono richiedere il Toast).
5. **Non preso in carico** entro 3 minuti dalla richiesta (`requestedAt` vecchio, niente `isRunning`, niente nuovo `lastRun`): `queued` resta ma compare `Alert warn` nel Drawer / `Badge warn` "In coda da {n} min" in tabella con testo "Il programma di aggiornamento potrebbe non essere attivo. Riprova più tardi." (non annulla la richiesta: non esiste "annulla" nel contratto).
6. Errori di richiesta: `409` → Toast `warn` "Già in esecuzione o disattivata" e refresh dell'elenco; `429` → Toast `warn` "Troppe richieste ravvicinate. Riprova tra qualche minuto."; rete/5xx → Toast `danger` "Richiesta non riuscita" con azione "Riprova"; il pulsante torna `idle`.
7. Ricaricando la pagina: `pendingRuns` non persiste; lo stato `running` ricompare da `isRunning`; una richiesta in coda non ancora presa in carico non è visibile (limite noto: 12.2 propone di esporre `manualRunRequestedAt` nel DTO).
8. Focus: il pulsante resta il bersaglio del focus per tutta la sequenza; all'esito non si sposta il focus (l'annuncio è live region).

---

## 6. Drawer fonte (`?fonte=<id>`)

### 6.1 Mockup desktop (`Drawer size="lg"`)

```
┌ Drawer (role=dialog) ───────────────────────────────────────────────────────[X]┐
│ ANAC PVL                                                                          │
│ Bando · anac-pvl                                                                  │
│ [✓ In salute] [Integrata] [Ufficiale]                         (headerExtra)       │
├──────────────────────────────────────────────────────────────────────────────────┤
│ Panoramica | Storico run (20) | Cambi pagina (1)                    ← Tabs underline │
├──────────────────────────────────────────────────────────────────────────────────┤
│ [Alert warn] Bloccata — Il sito vieta l'accesso automatico… (solo se pertinente)  │
│ ┌ Origine ──────────────────────────┐ ┌ Pianificazione ────────────────────────┐ │
│ │ Indirizzo  https://… ↗             │ │ Modalità   Intervallo · ogni 12 ore     │ │
│ │ Regione    Italia   Categoria P1   │ │ Prossimo run  tra 4 h (9 dic, 18:20)    │ │
│ │ Priorità   10   Ufficiale  Sì      │ │ Ultimo run    oggi 06:20 · Riuscito     │ │
│ └────────────────────────────────────┘ │ Ultimo successo oggi 06:20              │ │
│ ┌ Licenza e attribuzione ────────────┐ │ Fallimenti di fila   0                  │ │
│ │ CC BY 4.0 · [Testo della licenza ↗]│ └─────────────────────────────────────────┘ │
│ │ [Alert info] Attribuzione richiesta│ ┌ Politica di accesso ──────────────────────┐ │
│ │ «Dati: ANAC, CC BY 4.0»  [Copia]   │ │ robots.txt   Rispettato                   │ │
│ └────────────────────────────────────┘ │ User-Agent   Dichiarato                   │ │
│                                         │ Ritardo minimo tra richieste  1000 ms     │ │
│                                         └───────────────────────────────────────────┘ │
│ [v] Dettagli tecnici (sola lettura)  ← disclosure: tipo connettore, opzioni JSON      │
├──────────────────────────────────────────────────────────────────────────────────┤
│ footer sticky: [Modifica pianificazione]  [Attiva (Switch)]          [Esegui ora]  │
└──────────────────────────────────────────────────────────────────────────────────┘
```
Mobile (< sm): schermo intero; le Card impilate a 1 colonna (container query `@2xl:` per 2 colonne come Fase 1 §5); footer con tre azioni in colonna: "Esegui ora" (primary, 40px), "Modifica pianificazione", Switch Attiva.

### 6.2 Tab Panoramica

- **Alert di contesto in cima** (uno solo, il più grave): Blocked (`warn`), Failing (`danger`, "Fallita {n} volte di fila. Ultimo errore: {error}"), Stale (`info`/gold, "Nessun successo da {data}"), Disabled (`info`), richiesta in coda da > 3 min (5.2.5), eccezioni di conformità attive (robots Ignore / UA Browser): `Alert warn` "Questa fonte usa un'eccezione: {motivo}".
- `<dl>` per gruppo. Campi assenti: "Non indicato" (testo `ink-muted`), mai valori finti.
- **Licenza e attribuzione**: nome (o "Non indicata"), link alla licenza (`ButtonExternalLink` testuale), note di attribuzione in `Alert tone="info" title="Attribuzione richiesta"` con il testo in `<blockquote>` e `Button ghost size="sm" leadingIcon=Copy` "Copia testo di attribuzione" (Toast `ok` "Testo copiato"). Se non ci sono note ma la licenza è "n.d.": `Alert tone="warn"` "Licenza non indicata: verifica le condizioni d'uso prima di riutilizzare i dati."
- **Politica di accesso**: `PolicyBadges layout="inline"` + motivo di eccezione sempre visibile se `Ignore`/`Browser` ("Motivo: …").
- **Dettagli tecnici** (disclosure chiusa): `connectorType`, `Name`, `OptionsJson` formattato in `<pre>` a scorrimento con `tabIndex=0` e `aria-label`; nessuna modifica in questa fase.
- **Collegamenti**: se la fonte è `PageMonitor` collegata a una call ricorrente: riga "Call ricorrente: {nome}" con `Button ghost` → `/bandi/call-ricorrenti?call=id`.
- Footer: `Button primary leadingIcon=Play` "Esegui ora" (`RunNowButton size="md"`), `Button secondary` "Modifica pianificazione" (apre `ScheduleDialog`), `Switch` "Attiva".

### 6.3 Tab Storico run (`RunHistoryList`)

```
│ Ultimi 20 run: 17 riusciti, 2 parziali, 1 errore               [Mostra più vecchi]       │
│ ┌ 9 dic 2026, 06:20 · 42 s · Pianificato ──────────────────[✓ Riuscito]  3 nuovi ──[v]┐ │
│ │ Trovati 12 · Idonei 8 · Nuovi 3 · Uniti 2 · Saltati 3                                │ │
│ ├ 8 dic 2026, 18:20 · 12 s · Manuale ──────────────────────[X Errore]  HTTP 503 ───[v]┤ │
│ │ Errore: HTTP 503 (Service Unavailable)                                               │ │
```
- `<ol>` di `Card`-like righe (non `Table`: il dettaglio per riga è lungo e a < md la tabella perderebbe le colonne). Riga = `<button aria-expanded>` che riassume: data/ora (`<time>`), durata ("42 s", "3 min"), origine (Pianificato / Manuale / All'avvio), `RunStatusBadge`, esito sintetico ("3 nuovi" / errore tronco); aprendo la riga: `<dl>` con Trovati, Idonei, Nuovi, Uniti (`merged`), Saltati (`skipped`), Errore completo (testo selezionabile, `break-words`).
- Riga riassuntiva di testo sopra la lista (non grafico): "Ultimi {n} run: {x} riusciti, {y} parziali, {z} in errore". Nessuna strip colorata (evita il solo colore).
- Dati: `GET /api/sources/{id}/runs?take=20`; "Mostra più vecchi" ricarica con `take` 50 (il server conserva al massimo 50). Dopo l'esecuzione manuale la lista si aggiorna da sola (polling di sezione 5).
- Stati: caricamento 4 righe skeleton; vuoto `EmptyState compact` icona `History` "Nessun run registrato" "Avvia un run manuale per vedere il primo esito." + `RunNowButton` (se abilitata); errore `Alert danger` + Riprova.

### 6.4 `ScheduleDialog` — "Modifica pianificazione" (`Dialog size="md"`, `nested`)

| Campo | Controllo | Regole |
|---|---|---|
| Modalità * | `RadioGroup` "Solo manuale" / "A intervalli" (Cron non offerto finché non c'è la libreria: voce assente, non disabilitata) | default valore attuale |
| Intervallo * (se "A intervalli") | `Input type=number` + `Select` unità (ore / giorni) | intero >= minimo del server (proposta 60 minuti): "L'intervallo minimo è {min}." Anteprima: "Prossimo run dopo l'ultimo: ..." solo testo informativo dal server dopo il salvataggio |
| Attiva | `Switch` | stesso stato dello Switch del Drawer |
Footer: `Annulla` / `Salva pianificazione`; `PUT /api/sources/{id}`; errori 422 mappati sui campi; Toast `ok` "Pianificazione aggiornata". Politiche robots/UA, licenza e URL **non** sono modificabili da questa UI (richiedono motivazione tracciata: fuori ambito, 12.3).

---

## 7. Cambi pagina (`PageChangeEvent`)

### 7.1 Dove compaiono
1. **Badge in tabella** "Cambio rilevato" (accent `FileDiff`; con numero se > 1) sulle fonti `PageMonitor` con eventi non rivisti; apre il Drawer sul tab "Cambi pagina".
2. **KPI** "Cambi pagina da rivedere".
3. **Sezione "Cambi pagina da rivedere"** (`PageChangesPanel`, sopra la tabella, `Card as="section"`, `h2`): visibile solo con eventi non rivisti; mostra al massimo 5 + `Button ghost` "Mostra tutti ({n})" che applica il filtro Monitor pagine e apre la prima fonte.
4. **Tab "Cambi pagina"** del Drawer fonte (solo `PageMonitor` o fonti con eventi).
5. Nel registro Call ricorrenti (sezione 8).

### 7.2 Mockup `PageChangesPanel` (desktop)

```
┌ Cambi pagina da rivedere (3) ──────────────────────────────────────────────────────────┐
│ Il sito è cambiato: potrebbe esserci una novità, oppure solo un aggiornamento grafico.    │
│ [FileDiff] Regione Toscana — Bandi        rilevato 8 dic 2026, 14:02   [Da rivedere]      │
│            https://www.regione.toscana.it…           [Apri pagina ↗] [Segna come rivisto] │
│ [FileDiff] MiC — DG Spettacolo            rilevato 6 dic 2026, 09:40   [Da rivedere]      │
│            …                                                                              │
└───────────────────────────────────────────────────────────────────────────────────────────┘
```
Mobile: righe impilate, azioni su riga propria (40px, 50/50).

### 7.3 Specifiche
- **Elemento evento** (`PageChangeItem`, `<li>`): icona `FileDiff` (decorativa), nome fonte (`<button>` apre il Drawer), data/ora (`<time>`), URL come `ButtonExternalLink` ("Apri pagina", dominio visibile, `sr-only` "si apre in una nuova scheda"), Badge "Da rivedere" (accent) o "Rivisto il {data}" (neutral outline `CircleCheck`). Gli hash (`PreviousHash`/`NewHash`) **non** si mostrano (sono incomprensibili); in "Dettagli tecnici" opzionale, tronchi.
- **"Segna come rivisto"**: `Button secondary size="sm" leadingIcon=Check`, `aria-label="Segna come rivisto: {fonte}, {data}"`; ottimistico + Toast `ok` "Cambio segnato come rivisto" con "Annulla" (rimette `ReviewedAt=null`); la riga esce dal pannello "da rivedere" e resta nel tab Cambi pagina come "Rivisto". Dopo l'azione il focus va al pulsante della riga successiva (o al titolo della sezione se vuota); annuncio `role="status"` "Cambio segnato come rivisto. Ne restano {n}".
- **Primo rilievo (baseline)**: non genera evento (§6.10): se una fonte monitor non ha eventi, il tab dice "Nessun cambio rilevato dalla prima osservazione ({data})".
- Stati: caricamento 3 righe skeleton; errore `Alert danger` + Riprova; vuoto del pannello: il pannello non si mostra; vuoto del tab: `EmptyState compact` icona `FileDiff` "Nessun cambio rilevato" + testo sopra.
- Testo di cautela fisso nel pannello e nel tab (vedi mockup): non usare mai "nuovo bando".

---

## 8. Sotto-pagina Bandi — "Call ricorrenti" (`/bandi/call-ricorrenti`)

Registro delle call che si ripetono (22 righe seedate; entità `CallRicorrente`, §6.10). Servono a sapere **quando andare a controllare**, non a dichiarare bandi aperti: tutte le date sono stime da verificare.

### 8.1 Mockup desktop

```
┌──────────────────────────────────────────────────────────────────────────────────────────────┐
│ Call ricorrenti                                                                               │
│ Registro delle call che si ripetono. Le aperture sono stime: verifica sempre sul sito ufficiale.│
│ Archivio | Internazionali | Contatti | [Call ricorrenti] | Impostazioni      ← TabNav (aria-current)
│ 22 call · 3 con cambio pagina da rivedere · 22 da verificare                                  │
│ [Cerca call…]  Categoria [Tutte v]  Per progetto [Tutti v]  Ricorrenza [Tutte v]  Apre a [Qualsiasi mese v] │
│ (Con cambio da rivedere 3)                                (Elenco)(Per mese)       [Reimposta]│
│ ┌ Tabella "Registro delle call ricorrenti" ──────────────────────────────────────────────────┐│
│ │ CALL ↕                CATEGORIA   APERTURA TIPICA        PER PROGETTO  ULTIMO CONTROLLO  AFFIDABILITÀ ││
│ │ Residenze artistiche  Residenza   feb→mar [Stima]        [Entrambi]    8 dic 2026        [! Da verificare]   ││
│ │ Regione Toscana       Contributo  Annuale                [Penelope]    Mai               [Cambio da rivedere] [! Da verificare] ││
│ └────────────────────────────────────────────────────────────────────────────────────────────┘│
└──────────────────────────────────────────────────────────────────────────────────────────────┘
```
Vista "Per mese" (>= lg, opzionale in v1: 12.3):
```
│ CALL                    gen feb mar apr mag giu lug ago set ott nov dic │
│ Residenze artistiche    ·   ●   ●   ·   ·   ·   ·   ·   ·   ·   ·   ·   │   ● = apertura tipica (stima)
│ Premio X (estate→ott)   ·   ·   ·   ·   ·   ·   ●   ●   ●   ●   ·   ·   │
│ Senza periodo definito: Triennale… (elenco testuale sotto la matrice)     │
```
### 8.2 Mockup mobile

```
┌──────────────────────────────┐
│ Call ricorrenti              │
│ Le aperture sono stime…      │
│ Sezioni Bandi: ‹Archivio … [Call ricorrenti] …›   TabNav scrollabile
│ 22 call · 3 con cambi        │
│ [Cerca…]        [Filtri (1)] │
│ ┌ Tabella (2 colonne) ─────┐ │
│ │ CALL            AFFID.   │ │
│ │ Residenze art.  [! Da    │ │
│ │ Residenza ·      verif.] │ │
│ │ feb→mar (stima)          │ │
│ │ [Cambio da rivedere]     │ │
│ └──────────────────────────┘ │
└──────────────────────────────┘
```
"Per mese" non è offerto < lg (il toggle sparisce; la vista resta "Elenco").

### 8.3 Componenti

| Componente | Scopo | Reale / nuovo |
|---|---|---|
| `BandiRecurringCallsPage` | Header, filtri, elenco/mesi, Drawer | nuovo, route figlia di `BandiLayout` |
| `RecurringCallsFilterBar` | SearchField + 4 Select + Tag "Con cambio da rivedere" + toggle vista (Drawer bottom < md) | nuovo |
| `RecurringCallsTable` | Configura `Table` | nuovo wrapper |
| `OpeningMonthsMatrix` | Matrice mesi (>= lg) | nuovo (opzionale v1) |
| `RecurrenceBadge`, `TargetProjectBadge` | Badge ricorrenza / progetto | nuovi (usano `Badge`) |
| `ReliabilityBadge` | Affidabilità (già esistente in `components/crm/badges`) | **riuso** |
| `PageChangeFlag` | Badge "Cambio da rivedere" (stesso del 7) | riuso da `/fonti` |
| `CallDrawer` | Dettaglio call + verifica | nuovo (`Drawer size="md"`) |
| `CallEditDialog` | Modifica apertura tipica, note, affidabilità, data verifica | nuovo (`Dialog size="md"`) |

```ts
type Recurrence = 'Annuale' | 'AnniAlterni' | 'Triennale' | 'NonDefinita';
type TargetProject = 'Penelope' | 'LeMani' | 'Entrambi' | 'NonSpecificato';
interface RecurringCall {                      // da CallRicorrente + stato ultimo cambio (GET /api/calls-ricorrenti)
  id: number; name: string; category: string;
  apertureText: string; apertureFromMonth?: number | null; apertureToMonth?: number | null;
  recurrence: Recurrence; isEstimate: boolean; url?: string | null;
  targetProject: TargetProject; targetNote?: string | null;
  dataSourceId?: number | null;
  lastCheckedAt?: string | null; lastChangeDetectedAt?: string | null; hasUnreviewedChange?: boolean;
  verifiedAt?: string | null; reliability: 'to-verify' | 'verified' | 'outdated';
  notes?: string | null; origin?: string | null;
}
interface RecurringCallsFilters {
  q: string; category?: string; target: TargetProject[]; recurrence: Recurrence[]; month?: number; changedOnly: boolean; view: 'list' | 'months';
}
interface RecurringCallsTableProps {
  items: RecurringCall[]; loading?: boolean; error?: { message: string; onRetry: () => void };
  sort: SortState; onSortChange: (s: SortState) => void; onOpen: (id: number) => void;
}
interface CallDrawerProps {
  callId: number | null; onClose: () => void;
  onSaved: (c: RecurringCall) => void;         // PUT /api/calls-ricorrenti/{id}
}
interface CallEditDialogProps {
  open: boolean; onOpenChange: (o: boolean) => void; call: RecurringCall; onSaved: (c: RecurringCall) => void;
}
```

### 8.4 Specifiche

**Header**: `BandiLayout` fornisce `PageHeader` e `TabNav` (aggiungere titolo/descrizione in `TITLES`): titolo "Call ricorrenti", descrizione "Registro delle call che si ripetono. Le aperture sono stime: verifica sempre sul sito ufficiale." Meta sotto la tabs: "{n} call · {c} con cambio pagina da rivedere · {v} da verificare".

**Filtri**: `SearchField` "Cerca call"; `Select` Categoria (valori presenti nei dati: contributo, rassegna, premio, festival, mobilità, residenza, distribuzione…); `Select` "Per progetto" (Tutti / Penelope / Le mani / Entrambi / Non specificato; la scelta "Le mani" **include** anche "Entrambi" — testo d'aiuto "Include le call per entrambi i progetti"); `Select` Ricorrenza (Annuale / Anni alterni / Triennale / Non definita); `Select` "Apre a" (Qualsiasi mese, gennaio–dicembre: filtra le call con mesi noti il cui intervallo contiene il mese, attraversando l'anno se `from > to`; le call senza mesi (periodo non definito) non compaiono con questo filtro e il testo lo dichiara: "Escluse {n} call senza periodo definito"); `Tag` toggle "Con cambio da rivedere"; toggle vista `Tabs segmented` "Elenco | Per mese". Annuncio `role="status"` "{n} call". Mobile: Drawer bottom come altrove.

**Tabella** (`Table caption="Registro delle call ricorrenti"`, `density="comfortable"`):

| Colonna | id | Ordinabile | Visibile da | Contenuto |
|---|---|---|---|---|
| Call | `name` | sì | sempre (`isRowHeader`) | `<button>` che apre `?call=id`; sottoriga < md: "{Categoria} · {apertura tipica}"; link esterno icona `ExternalLink` con `aria-label="Apri il sito di {nome}"` se `url` (non nella stessa cella del button: colonna Link su `lg`) |
| Categoria | `category` | sì | `md` | `Badge neutral` |
| Apertura tipica | `apertureText` | sì (per mese di inizio) | `md` | testo originale (`apertureText`) + `Badge outline` "Stima" (`isEstimate`) + `RecurrenceBadge` se non annuale ("Anni alterni", "Triennale") |
| Per progetto | `target` | sì | `lg` | `TargetProjectBadge` (outline: Penelope / Le mani / Entrambi / "Non specificato"); la nota originale ("Adatta a") in `text-caption` |
| Ultimo controllo | `lastCheckedAt` | sì | `lg` | data relativa o "Mai controllata"; per call senza fonte monitorata: "Non monitorata" (neutral) |
| Ultimo cambio | `lastChange` | sì | `xl` | data o "Nessuno"; `PageChangeFlag` se `hasUnreviewedChange` |
| Affidabilità | `reliability` | sì | sempre | `ReliabilityBadge` (tutte "Da verificare" al seed; `verifiedAt` nel nome accessibile) + `PageChangeFlag` sotto (< md) |
Ordine predefinito: con cambio da rivedere prima, poi per mese di apertura imminente (da oggi, ciclico), poi nome. Nessuna paginazione (22 righe; gestire fino a ~100 senza paginare).

**`OpeningMonthsMatrix`** (>= lg, vista "Per mese"): `<table>` con `<caption>` "Periodo tipico di apertura per mese", righe = call con mesi noti, `<th scope="col">` per i 12 mesi (abbreviati con `abbr` e nome completo), celle `<td>` con `●` (`Circle` pieno, decorativo) e testo `sr-only` "apertura tipica" nelle sole celle attive; intestazione di riga = nome call (link al Drawer); un `<td>` vuoto non porta testo. Il mese corrente è marcato con bordo + `sr-only` "mese corrente". Colore: `accent` pieno su `surface` (non è l'unico segnale: la forma ● è presente solo nei mesi attivi e il testo `sr-only`/`apertureText` è nella prima cella). Call senza mesi: elenco "Senza periodo definito" sotto la matrice (testo `apertureText`, es. "primavera", "triennale", "n.d."). Scroll orizzontale non necessario a >= lg.

**`CallDrawer`** (`Drawer size="md"`, `?call=`): `title` nome, `description` "{Categoria} · {ricorrenza}", `headerExtra`: `ReliabilityBadge size="md"`, `TargetProjectBadge`, `PageChangeFlag`.
- `Alert tone="warn" title="Periodi da verificare"`: "Le date sono stime della ricerca del {origine}. Prima di candidarti controlla l'avviso ufficiale." (sempre, finché `reliability` ≠ verificato); con `reliability=outdated`: `Alert tone="info"` "Dati non aggiornati dal {data}".
- `<dl>`: Apertura tipica (testo + "Stima"), Mesi noti ("da febbraio a marzo" o "Non definiti"), Ricorrenza, Per progetto (+ nota), Sito ufficiale (`ButtonExternalLink` con dominio, o "Non indicato"), Ultimo controllo, Ultimo cambio rilevato, Fonte monitorata (link `Button ghost` → `/fonti?fonte={dataSourceId}&ftab=cambi` con `SourceHealthBadge` della fonte; assente: "Non monitorata"), Verificata il (data o "Mai verificata"), Note, Origine.
- Se `hasUnreviewedChange`: `Alert tone="warn" title="La pagina è cambiata"` "Il {data} abbiamo rilevato una modifica alla pagina. Potrebbe esserci una novità: controlla l'avviso ufficiale." con azioni "Apri pagina ↗" e "Segna come rivisto" (stessa API degli eventi, sezione 7) .
- **Footer**: `Button secondary` "Modifica" (apre `CallEditDialog`) · `Button primary leadingIcon=ShieldCheck` "Segna come verificata" (apre `ConfirmDialog`-like con `Checkbox` obbligatorio "Ho controllato la pagina ufficiale" e data di verifica = oggi modificabile, non futura; effetto: `Reliability=Verificato`, `VerifiedAt`; Toast `ok` "Call segnata come verificata"; il Drawer si aggiorna). Se già verificata: `Button` "Aggiorna verifica". Non si può "creare una candidatura" da qui (fuori ambito: collegamento a modulo bandi, §10 spec distribuzione: 12.3).

**`CallEditDialog`**: campi `Apertura tipica` (`Input`, testo libero max 100, hint "Come appare sul sito, es. «feb→mar»"), `Affidabilità` (`Select`), `Data verifica` (`Input type=date`, non futura; se "Verificato" obbligatoria: "Per segnare come verificata indica la data di verifica."), `Note` (`Textarea` max 2000). Nome, categoria, URL, ricorrenza **non** modificabili (il contratto `PUT` ammette solo note, `VerifiedAt`, `Reliability`, `ApertureText`). Errori: riepilogo `role="alert"`, focus al primo errore; chiusura con modifiche → "Scartare le modifiche?".

**Stati della sotto-pagina**:

| Stato | Comportamento |
|---|---|
| Caricamento | `Table loading` (6 righe skeleton); meta "—" |
| Vuoto assoluto | (improbabile: 22 righe seedate) `EmptyState page` icona `Repeat` "Nessuna call ricorrente" "Il registro si compila da solo all'avvio dell'app. Se vuoto, verifica che l'aggiornamento iniziale sia stato eseguito." + `ButtonLink` "Vai a Fonti dati" |
| Nessun risultato | `Table empty` `EmptyState inline live` icona `SearchX` "Nessuna call con questi filtri" + Reimposta |
| Errore server | `Table error` `Alert danger` "Non riesco a caricare le call ricorrenti" + Riprova |
| Errore salvataggio (PUT) | `Alert danger` nel dialog, form invariato |
| Drawer 404 | `EmptyState error` "Call non trovata" |

---

## 9. Token

Nessun nuovo colore. Riuso: salute/esito = `ok`, `gold`, `danger`, `warn`, `info`, outline `line-strong`; "Cambio rilevato/Da rivedere" = `accent-soft`+`accent-text`; testo secondario nei badge `ink-muted-strong`; matrice mesi: `accent` su `surface`; focus `focus`.

| Token | Valore | Uso |
|---|---|---|
| `--matrix-cell-w` | 2.25rem (36px) | larghezza minima cella mese in `OpeningMonthsMatrix` (bersaglio/lettura) |
| `--container-drawer-lg` | già esistente (Fase 1) | `SourceDrawer` |

Nessun nuovo z-index: `ScheduleDialog` e il dialog di verifica sono annidati sul Drawer e usano `nested` (Fase 1 §9).

---

## 10. Audit accessibilità WCAG 2.1 AA

### 10.1 Esito: **A11Y: PASSA con 4 attenzioni di implementazione** (coppie da `tokens.md` §10; riverificare con axe al primo build)

### 10.2 Contrasto (tutti i valori riusati da `tokens.md`)
| Coppia | Chiaro / scuro | Esito |
|---|---|---|
| `ok` su `ok-soft` (In salute, Riuscito) | 4.97 / 6.64 | OK |
| `gold-text` su `gold-soft` (Non aggiornata) | 5.43 / 6.25 | OK |
| `danger` su `danger-soft` (In errore, Errore) | 5.34 / 5.79 | OK |
| `warn-text` su `warn-soft` (Bloccata, Parziale, eccezioni, Da verificare) | 5.04 / 6.47 | OK |
| `info` su `info-soft` (In esecuzione, In coda) | 5.60 / 7.0 | OK |
| `accent-text` su `accent-soft` (Cambio rilevato / Da rivedere) | 6.94 / 5.33 | OK |
| `ink-muted-strong` su `sunken` (testo secondario in badge/tab segmented) | 5.62 / 6.27 | OK |
| `ink-muted` su `surface` (sottoriga) | 5.28 / 6.89 | OK |
| Bordo outline / controlli `line-strong` su `surface` (Disattivata, Mai eseguita, Switch off) | 3.96 / 3.93 | OK (>= 3:1) |
| Cella attiva matrice `accent` su `surface` (UI 3:1) | 8.72 / 4.53 | OK |

### 10.3 Verifiche per requisito
| Requisito | Come è soddisfatto |
|---|---|
| 1.4.1 Uso del colore | Salute, esito run, policy ed eccezioni, affidabilità, cambio rilevato = icona + testo; matrice mesi = forma ● + `sr-only`; nessun bordo/opacity come unico segnale; disattivata non è "grigia": è badge testuale |
| 1.3.1 Struttura | h1 per pagina, h2 per "Cambi pagina da rivedere" e per le sezioni del Drawer (`Card` con titolo), `Table` con `caption`/`th scope`/`aria-sort`, `dl` per i dettagli, `ol` per storico run e cambi, `blockquote` per l'attribuzione, `fieldset`+legenda per modalità di pianificazione |
| 1.3.2 Ordine | Tabella: Fonte → Salute → Ultimo run → Prossimo → Licenza → Policy → Attiva → Azioni; Drawer: alert → origine → pianificazione → licenza → policy → tecnici → footer |
| 1.4.10 Reflow | < md tabella a 2 colonne con info essenziali nella prima; matrice mesi non offerta < lg; `pre` con scroll interno focusabile |
| 1.4.13 | Nessuna informazione solo in tooltip: motivi di disabilitazione, eccezioni, formule e testi di attribuzione sono in testo visibile |
| 2.1.1 Tastiera | Ogni azione per riga è un `button`/`Switch` raggiungibile con Tab; menu Radix con frecce/typeahead; Tabs con frecce; nessun hover-only; polling non toglie il focus |
| 2.1.2 / 2.4.3 | Radix gestisce trap e ritorno focus; focus restituito al trigger alla chiusura del Drawer/Dialog (`onCloseAutoFocus`); dopo "Segna come rivisto" focus alla riga successiva; durante il polling il focus non si sposta |
| 2.2.2 Pausa, stop, nascondi | Il polling aggiorna testi di stato ma non muove il contenuto sotto il cursore: la riga non cambia posizione (ordinamento ricalcolato solo su azione utente o "Aggiorna elenco"); nessuna animazione continua |
| 2.4.6/2.4.7 | Ring `focus` su ogni controllo; label visibili nei form; `Select` con prima opzione esplicita ("Salute: tutte") |
| 2.5.8 | Bersagli >= 36px, 40px su `pointer: coarse` (Esegui ora, Switch, IconButton, Segna come rivisto) |
| 3.3.1–3.3.4 | Errori del dialog pianificazione/modifica call in italiano con correzione; `ConfirmDialog` per disattivare fonte in esecuzione e verificare call; "Annulla" nei Toast di disattivazione e di "rivisto" |
| 4.1.2 | `aria-label` su `Switch` ("Attiva {nome}"), "Esegui ora: {nome}", "Altre azioni per {nome}", "Segna come rivisto: {fonte}, {data}", "Apri il sito di {nome}"; Tabs/TabNav Radix e `aria-current`; `aria-expanded` su righe run e disclosure; `aria-sort` |
| 4.1.3 Messaggi di stato | `role="status"`: conteggio filtri, "Elenco aggiornato", richiesta inviata, run terminato con esito, "Cambio segnato come rivisto"; `role="alert"` per errori di richiesta/salvataggio |
| 2.3.3 Reduced motion | `LoaderCircle`/`Spinner` statici con testo "In esecuzione"; nessuna animazione sulle barre/matrice; transizioni Drawer/Dialog solo fade |

Attenzioni:
1. **Polling e live region**: annunciare solo transizioni significative (inizio manuale, esito), non ogni refresh; un'unica live region per pagina, con debounce, per non sommergere i lettori di schermo.
2. **Switch in tabella**: etichetta accessibile con il nome della fonte (non solo "Attiva"); ripetuta decine di volte: verificare che l'elenco ausiliario dei moduli non risulti rumoroso.
3. **Eccezioni di conformità**: la loro evidenza (warn + motivo) è informazione importante: il motivo deve stare nel Drawer in testo, non solo nel badge breve.
4. **Matrice mesi**: se la resa a 12 colonne con celle da 36px risulta stretta a 1024px, mantenere la sola vista Elenco sotto `xl`; non ridurre sotto 36px.

---

## 11. User flow

**Flusso A — Controllo mattutino**
1. `/fonti`: KPI "Da controllare 4". Clic → filtro `salute=stale,failing,blocked`; annuncio "4 fonti". La tabella mostra per ognuna la causa breve (es. "HTTP 503").
2. Tab fino a "EU SEDIA" → Enter → Drawer: Alert "Fallita 3 volte di fila. Ultimo errore: HTTP 503". Tab "Storico run": conferma la serie di errori.
3. "Esegui ora" → Toast "Richiesta inviata"; il pulsante diventa "In coda" → "In esecuzione"; al termine annuncio "«EU SEDIA»: 5 nuovi su 18 trovati". Esc chiude il Drawer: il focus torna alla riga.

**Flusso B — Rivedere un cambio pagina**
1. KPI "Cambi pagina da rivedere 3" → sezione "Cambi pagina da rivedere". "Apri pagina" (nuova scheda) per controllare sul sito.
2. "Segna come rivisto" → riga rimossa dal pannello, Toast con "Annulla", annuncio "Ne restano 2".
3. Da Bandi > Call ricorrenti, la stessa call non mostra più "Cambio da rivedere".

**Flusso C — Verificare una call ricorrente**
`/bandi/call-ricorrenti` → filtro "Apre a: marzo" + "Per progetto: Le mani" → "Residenze artistiche Regione Toscana" → Drawer (Alert "Periodi da verificare"), "Apri sito" per controllare → "Segna come verificata" → conferma "Ho controllato la pagina ufficiale" → badge "Verificato". La call resta "stima" finché non si modifica "Apertura tipica" ("Modifica").

**Flusso D — Disattivare una fonte rumorosa**
Tabella → Switch "Attiva Giovanisì" off → Toast "«Giovanisì» disattivata" [Annulla]; salute → "Disattivata"; KPI "Fonti attive" 14 di 18.

**Flusso E — Primo uso (nessun run)**
Fonti con "Mai eseguita" ovunque → "Esegui ora" su una fonte → polling → esito; il resto parte secondo pianificazione (Prossimo run con jitter).

---

## 12. Dipendenze, assunzioni e decisioni aperte

### 12.1 Per frontend-dev
1. Sostituire `SourcesPage` (placeholder `PlaceholderPage`) e aggiungere la route `bandi/call-ricorrenti` in `App.tsx`; aggiornare `BANDI_TABS`, `TITLES` di `BandiLayout`, `EXTRA_NAV` e la palette comandi (azione "Aggiorna fonti ora" esistente resta distinta: è lo scrape globale).
2. Componenti nuovi minimi: i badge (`SourceHealthBadge`, `RunStatusBadge`, `PolicyBadges`, `RecurrenceBadge`, `TargetProjectBadge`), `RunNowButton` con macchina a stati, hook `useSourcesPolling` (intervallo 5 s con stop su `document.hidden` e tetto per fonte) — nessuna libreria nuova.
3. `ReliabilityBadge` e `DueBadge`-like esistono in `components/crm/badges`: riusarli (spostare in `ui/` se si vuole evitare l'import da `crm`).
4. Verificare icone lucide: `Ban`, `Hourglass`, `LoaderCircle`, `SkipForward`, `FileDiff`, `GitCompare`, `Repeat`, `BadgeCheck`, `Quote`, `Eye`, `CirclePause`. Fallback: `CircleOff`, `Clock`, `Loader2`, `ChevronsRight`, `GitCompare`, `RefreshCw`, `CheckCircle`, `MessageSquareQuote`, `EyeOff`/`Pause`.
5. `Table` con `hideBelow` copre il responsive; nessun `mobile="cards"` (non implementato).

### 12.2 Per backend-dev (esigenze UI sul contratto di `connectors-design.md` §5.2)
1. **Mancano due endpoint**: elenco `PageChangeEvent` (per fonte e globale non rivisti, con `reviewedAt`) e "segna come rivisto" (`PUT`/`POST`, non PATCH: F19). Proposta: `GET /api/sources/page-changes?reviewed=false` e `GET /api/sources/{id}/page-changes`, `PUT /api/sources/page-changes/{id}` con `{ reviewed: true|false }` (necessario anche per "Annulla" del Toast).
2. `DataSourceDto`: aggiungere `pendingPageChanges` (int), `manualRunRequestedAt` (per mostrare "In coda" dopo il ricaricamento), `lastRun.trigger`, `callRicorrenteId?`. `GET /api/calls-ricorrenti` deve includere `hasUnreviewedChange`, `lastCheckedAt`, `lastChangeDetectedAt`, `dataSourceId`, `targetProject`, `targetNote`, tutti i campi di 8.3.
3. `DataSourceRuns`: l'elenco `/runs?take=` deve poter arrivare a 50 e includere `merged`, `skipped`, `trigger`, `durationMs`.
4. `POST /api/sources/{id}/run` risponde `202`/`409`/`429` con corpo `{ message }` leggibile (la UI mostra il messaggio nel Toast).
5. I testi di spiegazione della salute (sezione 3) sono della UI; il server fornisce solo il codice di `health`.

### 12.3 Decisioni aperte per il PO
1. **Modifica delle policy** (robots/UA/licenza) dalla UI: oggi read-only; abilitarla richiede campo "motivo" obbligatorio e tracciamento (Q6 di `connectors-design.md`).
2. **Vista "Per mese"** delle call: tenerla in v1 o rimandarla (la tabella con filtro "Apre a" copre il caso d'uso base).
3. **Notifiche/contatore in nav** per i cambi pagina e per le call in apertura (Q11 del design): per ora solo KPI e badge in pagina.
4. **Collegamento call → candidatura** (creare un'opportunità bando dal registro): fuori da questa spec; propone `ButtonLink` futuro nel Drawer.
5. **Campo "Apre a" per call senza mesi**: oggi escluse dal filtro con avviso; alternativa: mostrarle sempre in fondo.
6. **Aggiunta/eliminazione fonti** resta nelle pagine esistenti (Bandi > Impostazioni, Impostazioni casting): confermare che `/fonti` sia solo monitoraggio e pianificazione.
