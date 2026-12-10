# CRM "Distribuzione" Fase 1 — specifica UX per frontend-dev

Riferimenti: `docs/specs/2026-12-08-distribuzione-voci-fuori-campo.md` (§4, §5, §6.1-6.2, §17), `docs/ux/shell-spec.md`,
`docs/ux/tokens.md`, `docs/ux/design-direction.md`. Stile di riferimento funzionale: Microsoft Dynamics (barra delle fasi nella scheda,
sezioni Riepilogo/Attività, timeline).
Nessun codice TSX: le `interface Props` sono contratti di progetto. Nei mockup i simboli tra parentesi quadre `[icona]` sono segnaposto
per icone `lucide-react` (niente emoji nel prodotto).

Indice: 1 Principi e riuso · 2 Route e URL · 3 Dati e metadati UI · 4 Pipeline · 5 Scheda trattativa (Drawer) · 6 Organizzazioni ·
7 Attività · 8 Form e dialog · 9 Token nuovi · 10 Audit a11y · 11 User flow · 12 Dipendenze e decisioni aperte.

---

## 1. Principi e riuso

1. Riuso al 100% dei componenti reali già in `frontend/src/components/ui` e `shell`: `Button`/`ButtonLink`, `IconButton`, `Badge`, `Tag`, `Card*`,
   `KpiCard`, `Field`, `Input`, `Select`, `Checkbox`, `Switch`, `SearchField`, `Tabs`/`TabsContent`, `Dialog`/`ConfirmDialog`, `Drawer`, `Table`,
   `EmptyState`, `Skeleton`/`Spinner`, `Alert`, `useToast` (`ToastProvider`), `Tooltip`, `PageHeader`, `PageContainer`, `ProjectSwitcher`,
   menu Radix con `menuContent`/`menuItem` da `ui/menu-styles`. Token: solo quelli di `tokens.md` (nuovi in sezione 9).
2. Il progetto (`Le mani | Penelope | Tutti`, `project-context`, ids `le-mani | penelope | tutti`) filtra TUTTE le tre pagine e i form
   (valore di default dei campi "Progetto/Campagna"). Titolo pagina: "Pipeline · Le mani" (con "Tutti": "Pipeline · Tutti i progetti").
3. Nessun dato inventato: campo non noto = "Da completare" (testo `ink-muted`), mai valori finti. Dati non verificati sempre evidenti (badge "Da verificare").
4. Ogni schermata ha: caricamento (Skeleton), vuoto (EmptyState), errore server (Alert danger con "Riprova"), più lo stato "nessun risultato con i filtri".
5. Tastiera prima di tutto: il kanban NON richiede drag and drop. Il cambio fase è sempre possibile da menu "Sposta in fase" (card e scheda).
6. Azione primaria di pagina nel `PageHeader.actions` (non nello slot topbar `primaryAction`, che oggi non ha un meccanismo per-pagina e su mobile
   resterebbe troppo stretto). Una sola `Button variant="primary"` per vista.
7. Date in formato it-IT (`12 gen 2027`, relative "tra 3 giorni"), importi `Intl.NumberFormat('it-IT', { style:'currency', currency:'EUR' })`,
   `tabular-nums`. La valuta segue le convenzioni dell'app (oggi EUR).

---

## 2. Route e URL

| Path | Pagina | `<h1>` | Search param (stato condivisibile) |
|---|---|---|---|
| `/distribuzione/pipeline` | `PipelinePage` | Pipeline · {progetto} | `opp=<id>` (Drawer aperto), `tab=riepilogo\|attivita\|storico`, `prio=alta,media,bassa`, `scadute=1`, `q=<testo>` |
| `/distribuzione/organizzazioni` | `OrganizationsPage` | Organizzazioni · {progetto} | `org=<id>`, `orgtab=dettagli\|referenti\|trattative`, `cat`, `reg`, `prov`, `aff`, `camp`, `q`, `sort=<col>:<dir>` |
| `/distribuzione/attivita` | `ActivitiesPage` | Attività · {progetto} | `tipo`, `ass` (assegnatario), `q`; anche `opp=<id>` |

- `OpportunityDrawerHost`: la scheda trattativa si apre da QUALSIASI pagina Distribuzione con `?opp=<id>` (es. da Attività o da una riga trattativa
  nel dettaglio organizzazione). Va montato una volta nel layout Distribuzione.
- Apertura Drawer = `navigate` con push (il tasto Indietro lo chiude); chiusura = rimuove `opp`/`tab` mantenendo gli altri param.
  Ritorno del focus all'elemento che l'ha aperto (la card, il pulsante riga) tramite `onCloseAutoFocus`.
- `opp` o `org` inesistenti (404): Drawer aperto con `EmptyState tone="error"` "Trattativa non trovata" + `Button` "Chiudi".
- I filtri vivono nell'URL (replace, non push) così sono ritrovabili e condivisibili; il progetto vive nel contesto (come già implementato).
- Titolo documento e annuncio di pagina: regole di shell-spec §2 ("Pipeline · Le mani · CastingRadar").

---

## 3. Dati e metadati UI (contratto di presentazione)

Le fasi sono configurabili (spec §2.1 punto 8): la UI le riceve dall'API ordinate e con un `kind`; i default sono i 12 stati di §5.1.

```ts
type StageKind = 'open' | 'won' | 'lost' | 'later' | 'paused';
interface Stage {
  id: string;                    // stabile (non il nome)
  name: string;                  // "Da qualificare" ...
  order: number;                 // 1..12
  kind: StageKind;               // 1-8 open, 9 won, 10 lost, 11 later, 12 paused
  reasonRequired?: boolean;      // 10 Perso: true
}
type Priority = 'high' | 'medium' | 'low';        // UI: Alta / Media / Bassa
type Reliability = 'to-verify' | 'verified' | 'outdated'; // Da verificare / Verificato / Non aggiornato
```

Mappatura visiva (sempre icona + testo, mai solo colore):

| Elemento | Tone Badge | Icona lucide | Testo |
|---|---|---|---|
| Fase `open` 1-2 | neutral | `CircleDashed` | nome fase |
| Fase `open` 3-6 | info | `CircleDot` | nome fase |
| Fase `open` 7-8 | gold | `CircleDot` | nome fase |
| Fase `won` (9 Confermato) | ok | `CircleCheck` | Confermato |
| Fase `lost` (10 Perso) | danger | `CircleX` | Perso |
| Fase `later` (11) | warn | `RotateCcw` | Da ricontattare |
| Fase `paused` (12) | neutral outline | `CirclePause` | Sospeso |
| Priorità Alta | accent | `ArrowUp` | Alta |
| Priorità Media | neutral | `Minus` | Media |
| Priorità Bassa | neutral outline | `ArrowDown` | Bassa |
| Affidabilità Da verificare | warn (size `md`) | `TriangleAlert` | Da verificare |
| Affidabilità Verificato | ok | `ShieldCheck` | Verificato |
| Affidabilità Non aggiornato | gold | `History` | Non aggiornato |
| Prossima azione scaduta | danger | `CalendarX` | Scaduta da {n} g / Scaduta ieri |
| Prossima azione oggi | warn | `CalendarClock` | Oggi |
| Prossima azione entro 7 g | gold | `CalendarClock` | Tra {n} g |
| Prossima azione senza data | neutral | `CalendarOff` | Senza data |
| Trattativa senza prossima azione | warn outline | `CircleAlert` | Nessuna azione pianificata |

Icone per tipo di attività (§6.1, verificare esistenza nella versione installata di lucide): Ricerca interlocutore `Search`, Verifica dati `ShieldCheck`,
Email iniziale `Mail`, Telefonata `Phone`, Messaggio social `MessageCircle`, Follow-up `BellRing`, Invio dossier `FileText`, Invio trailer/video `Video`,
Incontro `Users`, Sopralluogo `MapPin`, Invio proposta economica `Banknote`, Negoziazione `Handshake`, Candidatura a bando/call `Send`,
Conferma data `CalendarCheck`, Promozione evento `Megaphone`, Consuntivo post-evento `ClipboardCheck`, Altro `CircleEllipsis`.

---

## 4. Schermata 1 — `/distribuzione/pipeline`

### 4.1 Mockup desktop (>= lg, sidebar espansa; board a scroll orizzontale)

```
┌ topbar: [Le mani | Penelope | Tutti]  [Cerca pagine e azioni…  Ctrl K]  (timer) (tema) ─────────────────────┐
│ Pipeline · Le mani                                           [Compatta colonne vuote ( )] [+ Nuova trattativa]│
│ 24 trattative aperte                                                                                          │
│ ┌ KPI ──────────────┬───────────────────┬───────────────────┬───────────────────┐                           │
│ │ Trattative aperte │ Valore previsto   │ Azioni scadute    │ Confermate        │                           │
│ │ 24                │ € 18.400          │ 5   [!]           │ 3                 │  (KPI Azioni scadute = link│
│ │                   │ su 14 con valore  │ da gestire        │ questo trimestre  │   che attiva il filtro)    │
│ └───────────────────┴───────────────────┴───────────────────┴───────────────────┘                           │
│ [Cerca organizzazione…]  Priorità: (Alta) (Media) (Bassa)   (Prossima azione scaduta)   [Reimposta filtri]   │
│ ─ region "Pipeline, colonne per fase" (scroll orizzontale, tabindex 0) ───────────────────────────────────── │
│ ┌ 1 Da qualificare 6 [<] ┐┌ 2 Da contattare 4 [<] ┐┌ 3 Primo contatto 3 [<] ┐ … ┌3┐ ┌ Chiuse e in pausa ┐ │
│ │┌──────────────────────┐││┌──────────────────────┐││┌──────────────────────┐│     │ │ │ Perso 3           │ │
│ ││ Teatro Verdi         │││││ Circuito CLAPS       │││││ Piemonte dal Vivo    ││     │ │ │ Da ricontattare 2 │ │
│ ││ [Alta] [Da verificare]│││││ [Media]              │││││ [Alta]               ││     │ │ │ Sospeso 1         │ │
│ ││ Resp. Chiara · € —   │││││ € 2.500   [...menu]  │││││ € 3.000    [...menu] ││     │ │ │ [Espandi  >]      │ │
│ ││ [Scaduta da 3 g] [⋯] │││││ Tra 2 g              │││││ Oggi                 ││     │ │ └───────────────────┘ │
│ │└──────────────────────┘││└──────────────────────┘││└──────────────────────┘│     │ │                       │
│ └──────────────────────────┘└─────────────────────────┘└──────────────────────────┘ └─┘                       │
└──────────────────────────────────────────────────────────────────────────────────────────────────────────────┘
```
Colonna compattata (3rem): rail verticale con conteggio e nome ruotato; "Chiuse e in pausa" espansa mostra le tre colonne Perso / Da ricontattare / Sospeso
inline in coda (stesse regole di larghezza e compattazione).

### 4.2 Mockup mobile (< md): una fase alla volta

```
┌──────────────────────────────┐
│ [≡] CastingRadar   (🔍)(◔)(☾)│   (icone: segnaposto)
│ [ Progetto: Le mani      v ]│   ProjectSwitcher variant="menu"
├──────────────────────────────┤
│ Pipeline · Le mani           │
│ 24 aperte    [+ Nuova trattativa] │   (azione primaria sotto il titolo, full width < sm)
│ [KPI 2x2 scroll? no: grid-cols-2]│
│ [Cerca…] [Filtri (2)]        │   Filtri -> Drawer side="bottom"
│ Fase:  ‹ (3 Primo contatto) (4 In attesa) (5 Risposta) … ›   ← Tabs segmented scrollabile (fade-x)
│ ┌──────────────────────────┐ │
│ │ Piemonte dal Vivo   [⋯]  │ │   card a tutta larghezza
│ │ [Alta] · € 3.000         │ │
│ │ [Oggi] Chiara            │ │
│ └──────────────────────────┘ │
└──────────────────────────────┘
```
Sotto `md` il board a colonne non è usabile: si mostra UNA fase per volta, scelta con `Tabs variant="segmented" size="sm"` (con `count`),
etichetta `aria-label="Fase della pipeline"`; le 3 fasi di coda compaiono come ultime tab ("Perso", "Da ricontattare", "Sospeso").
Il pannello è la stessa `<ul>` di card della colonna desktop. Tab scelta persistita in `?fase=<stageId>`.

### 4.3 Componenti

| Componente | Scopo (uno solo) |
|---|---|
| `PipelinePage` | Compone header, KPI, filtri, board; legge progetto/filtri/URL; coordina cambio fase |
| `PipelineKpis` | Riga di 4 `KpiCard` (grid `grid-cols-2 lg:grid-cols-4 gap-3`) |
| `PipelineFilterBar` | SearchField + Tag priorità + Tag "scaduta" + Reimposta; su < md in `Drawer side="bottom"` |
| `PipelineBoard` | Contenitore scroll orizzontale, stato compattazione, fasi in coda |
| `StageColumn` | Una fase: header (h2, conteggio, comprimi) + lista card |
| `StageGroupPanel` | Gruppo "Chiuse e in pausa" collassabile (contiene 3 `StageColumn`) |
| `OpportunityCard` | Card sintetica con apertura scheda e menu azioni |
| `MoveToStageMenu` | `DropdownMenu` Radix "Sposta in fase" (radio dei 12 stati) |
| `StageChangeDialog` | `Dialog` per nota/motivo di perdita/data di ricontatto (sezione 8.5) |
| `StageTabsMobile` | Selettore di fase < md (wrapper di `Tabs`) |

```ts
interface PipelineKpisProps {
  data?: { open: number; expectedValue: number | null; expectedValueCount: number; overdueActions: number; confirmed: number };
  loading?: boolean;
  onOverdueClick?: () => void;          // attiva il filtro scadute (aggiorna URL)
}
interface PipelineFilters { q: string; priorities: Priority[]; overdueOnly: boolean }
interface PipelineFilterBarProps {
  value: PipelineFilters;
  onChange: (v: PipelineFilters) => void;
  resultCount: number;                  // per annuncio live
}
interface OpportunityCardData {
  id: string; organizationName: string; projectId: 'le-mani' | 'penelope'; stageId: string;
  priority: Priority; expectedValue: number | null;
  primaryContactName?: string; ownerName?: string;
  nextAction?: { title: string; dueDate: string | null };   // ISO
  reliability?: Reliability;           // per badge "Da verificare" dell'organizzazione
}
interface OpportunityCardProps {
  opportunity: OpportunityCardData;
  stages: Stage[];
  showProject: boolean;                 // true se progetto = Tutti
  highlighted?: boolean;                // appena spostata
  onOpen: (id: string) => void;
  onRequestMove: (id: string, toStageId: string) => void;   // la pagina decide: spostamento diretto o dialog
  onAddActivity?: (id: string) => void;
}
interface StageColumnProps {
  stage: Stage; items: OpportunityCardData[]; collapsed: boolean;
  onToggleCollapsed: () => void;
  totalValue: number | null;            // somma valori della colonna (mostrata nell'header se > 0)
  loading?: boolean;
  /* + props da passare alle card */
}
interface MoveToStageMenuProps {
  stages: Stage[]; currentStageId: string; organizationName: string;
  onSelect: (stageId: string) => void;
  trigger?: ReactNode;                  // default: IconButton "Azioni per {org}"
}
```

### 4.4 Specifiche per componente

**PageHeader**: `title` "Pipeline · {progetto}", `meta` = "{n} trattative aperte", `actions` = `Switch` "Compatta colonne vuote" (>= md) + `Button variant="primary"
leadingIcon=Plus` "Nuova trattativa" (apre `OpportunityFormDialog`, 8.3).

**PipelineKpis** (`KpiCard`): 1 "Trattative aperte" (valore = fasi `open`; helper "{x} confermate" no), 2 "Valore previsto" (somma valori trattative aperte;
helper "su {n} con valore indicato"; `—` se nessuna ha valore), 3 "Azioni scadute" (tone `danger` se > 0, icona `CalendarX`, helper "da gestire";
come link `href="?scadute=1"` per applicare il filtro), 4 "Confermate" (helper "date confermate"). Valori derivati dai dati, mai manuali (spec §12.2).
Loading: `loading` su ogni card. Errore: valore `—` (`aria-label="non disponibile"`).

**PipelineFilterBar**: `SearchField` (label "Cerca organizzazione", debounce 200 ms) · due gruppi di `Tag` toggle (`aria-pressed`): "Priorità" (Alta, Media, Bassa; gruppo con `role="group"`
`aria-label="Priorità"`) e `Tag` "Prossima azione scaduta" (icona `CalendarX`) · `Button variant="ghost"` "Reimposta filtri" (visibile solo con filtri attivi).
Annuncio live (`role="status"`): "{n} trattative". Con filtri attivi le colonne mostrano solo le card corrispondenti; i conteggi di colonna riflettono il filtro
("3 di 6" se filtrato: testo visibile "3/6", `sr-only` "3 di 6 trattative"). Mobile < md: `SearchField` sempre visibile + `Button variant="secondary" leadingIcon=SlidersHorizontal`
"Filtri ({n})" che apre `Drawer side="bottom"` con i Tag e "Mostra {n} risultati" nel footer.

**PipelineBoard**
- Contenitore `role="region" aria-label="Pipeline, colonne per fase" tabIndex={0}` (frecce scorrono, come `Table`), `overflow-x-auto`, `gap-3`, `pb-3`, snap `scroll-snap-type: x proximity`.
- Larghezza colonna `--kanban-col-w` 18rem (288px); compattata `--kanban-col-w-collapsed` 3rem. Altezza colonna `max-h-[calc(100dvh-var(--topbar-h)-14rem)]` con scroll verticale interno (>= md);
  header colonna `sticky top-0` dentro la colonna.
- Ordine DOM = ordine visivo = ordine fasi (importante per lettura e Tab). Le 3 fasi di coda sono sempre dopo la fase 9.
- Persistenza (localStorage): `cr.pipeline.collapsed` (array di `stage.id`), `cr.pipeline.compactEmpty` (bool), `cr.pipeline.tailOpen` (bool, default false).
- "Compatta colonne vuote" = comprime automaticamente le colonne con 0 card (non altera le scelte manuali; le colonne con card tornano espanse).
- Spostamento focus dopo cambio fase: vedi 4.5.

**StageColumn**
- `<section aria-labelledby="col-{id}">` con `<h2 id="col-{id}" class="text-h3">` "{ordine} {nome}" + conteggio `Badge tone="neutral"` e, se presente, somma valore (`text-caption ink-muted-strong`, `tabular-nums`).
  Sfondo colonna `bg-sunken rounded-xl p-2`; testi secondari nell'header `ink-muted-strong` (regola 10.3.1 di tokens.md).
- Header con `IconButton` (icona `ChevronsLeft`/`ChevronsRight`) `label` "Comprimi colonna {nome}" / "Espandi colonna {nome}", `aria-expanded`. Colonna compattata = rail con un `button`
  che include conteggio e nome (testo ruotato con `writing-mode: vertical-rl`), nome accessibile "Espandi colonna {nome}, {n} trattative".
- Corpo: `<ul role="list">` di `<li>` con `OpportunityCard`; `gap-2`.
- Stati: default; loading (3 `CardSkeleton`, `aria-busy`); vuota ("Nessuna trattativa" `text-caption ink-muted-strong` in riquadro `border-dashed border-line-strong rounded-lg p-3`, nessun role); con filtri senza match (stesso riquadro, "Nessuna corrispondenza").

**StageGroupPanel** ("Chiuse e in pausa")
- Chiuso (default): pannello `sunken rounded-xl` largo 14rem con `Button variant="ghost"` a tutta area: riga "Chiuse e in pausa" + tre righe "Perso 3 / Da ricontattare 2 / Sospeso 1" + `ChevronRight` "Espandi".
  Nome accessibile: "Mostra chiuse e in pausa, 6 trattative: Perso 3, Da ricontattare 2, Sospeso 1"; `aria-expanded`, `aria-controls`.
- Aperto: tre `StageColumn` consecutive + `Button variant="ghost" size="sm"` "Comprimi gruppo". Se si sposta una card in una fase del gruppo mentre è chiuso: il pannello resta chiuso e il toast riporta la destinazione
  ("Spostata in Perso") con azione "Mostra" che apre il gruppo e porta il focus sulla card.

**OpportunityCard**
- Base `Card as="li" padding="sm" interactive`, pattern "stretched link" di shell-spec §4.4: il nome organizzazione è un `<button>` (`font-medium`, `text-body`, tronca a 2 righe) con `::after` a copertura totale; apre il Drawer (`?opp=id`).
  Il `MoveToStageMenu` trigger e i link interni hanno `relative z-10`. Mai `div role="button"`.
- Anatomia (alto -> basso): riga 1 nome org (button) + trigger menu a destra · riga 2 Badge priorità + Badge progetto (solo se `showProject`: neutral outline "Le mani"/"Penelope") + Badge "Da verificare" (se
  l'organizzazione è `to-verify`) · riga 3 valore (`font-display`, `tabular-nums`, "€ 3.000" oppure "Valore da definire" `ink-muted`) · riga 4 referente e responsabile (`text-caption ink-muted`, icona `User`) ·
  riga 5 prossima azione: badge urgenza (tabella 3) + titolo troncato 1 riga (`text-caption`); se non c'è: badge "Nessuna azione pianificata".
- Stati: default · hover (bordo `line-strong`, solo `hover: hover`) · focus-visible (ring 2px `focus` sul pseudo-elemento del bottone titolo = intera card; il trigger menu ha il proprio ring) ·
  scaduta (nessun bordo colorato: solo badge danger, non basta il colore) · appena spostata (`highlighted`: fondo `accent-soft` per 2 s, nessuna animazione; con reduced-motion identico) · loading (`CardSkeleton`, stesse altezze).
- Trigger menu: `IconButton icon=MoreHorizontal size="sm"` `label` "Azioni per {organizzazione}" (40px su `pointer-coarse`).

**MoveToStageMenu** (Radix DropdownMenu, `menuContent`/`menuItem`, `z-(--z-popover)`)
```
┌ Azioni per Teatro Verdi ─────────┐
│ Apri scheda                      │
│ Aggiungi attività…               │
│ ──────────────────────────────── │
│ SPOSTA IN FASE  (label, non selezionabile)
│ ( ) 1 Da qualificare             │
│ (•) 2 Da contattare   ✓ attuale  │
│ ( ) 3 Primo contatto effettuato  │
│ … fino a 9 Confermato            │
│ ──────────────────────────────── │
│ ( ) 10 Perso …                   │
│ ( ) 11 Da ricontattare           │
│ ( ) 12 Sospeso                   │
└──────────────────────────────────┘
```
Struttura: `DropdownMenu.Item` "Apri scheda" e "Aggiungi attività…"; `DropdownMenu.Label` "Sposta in fase"; `DropdownMenu.RadioGroup` con i 12 `RadioItem` (come `ProjectSwitcher` variante `menu`: `ItemIndicator` `Check`).
Separatore prima di Perso/Da ricontattare/Sospeso. Contenuto con `max-h` e scroll (typeahead nativo Radix). Scegliere la fase attuale = nessuna azione. Tastiera: Enter/Space apre, frecce, digitazione del nome, Esc chiude e riporta il focus
al trigger. NON si usa un sottomenu (più passaggi per tastiera/touch).

**Regola di spostamento** (decisa dalla pagina in `onRequestMove`):
| Destinazione | Comportamento |
|---|---|
| Fasi `open` (1-8) e `won` (9) | Spostamento immediato (ottimistico) + Toast `ok` "Spostata in {fase}" con azione "Annulla" (ri-sposta alla fase precedente, entra comunque nello storico) e azione secondaria nel Drawer "Aggiungi nota". |
| `lost` (Perso) | `StageChangeDialog` con **motivo di perdita obbligatorio** |
| `later` (Da ricontattare) | `StageChangeDialog`: nota facoltativa + "Ricontatta il" (data facoltativa, se compilata crea la prossima azione) |
| `paused` (Sospeso) | `StageChangeDialog`: nota facoltativa + "Riprendi il" (facoltativa) |
| Dal Drawer "Cambia fase…" | Sempre `StageChangeDialog` (nota facoltativa) per tutte le fasi |
Ogni cambio è tracciato con data, utente, nota (spec §5.1): la UI invia sempre `fromStageId`, `toStageId`, `note?`, `lossReasonId?`.

### 4.5 Gestione focus e annunci dopo lo spostamento (kanban senza drag)

1. Dopo uno spostamento riuscito la card sparisce dalla colonna di origine e compare nella destinazione. Il focus NON deve andare a `body`: va al pulsante titolo della card nella nuova colonna
   (se la colonna è compattata o nel gruppo chiuso: al pulsante di espansione della colonna/gruppo).
2. Live region `role="status"` unica della pagina: "{org} spostata in {fase}. Ora in {fase}, posizione {k} di {n}." (polite). Errore server: rollback ottimistico + Toast `danger` persistente + annuncio `role="alert"`
   "Spostamento non riuscito: {messaggio}"; il focus torna alla card nella colonna originaria.
3. Ordinamento in colonna: per prima la prossima azione più vicina (scadute in cima), poi priorità, poi nome (decisione di UI, l'API può ordinare). Non si annuncia l'ordine; la posizione è indicata solo nell'annuncio sopra.

### 4.6 Stati della schermata

| Stato | Comportamento |
|---|---|
| Caricamento iniziale | KPI `loading`; board con tutte le colonne in `aria-busy="true"`, 3 `CardSkeleton` per colonna espansa; `<span role="status" class="sr-only">Caricamento della pipeline…</span>` |
| Cambio progetto | Board `aria-busy`, contenuto precedente atteso sotto skeleton leggero (no flash vuoto); il `ProjectSwitcher` annuncia già "Progetto: X" |
| Vuoto assoluto (0 trattative per il progetto) | Al posto del board: `EmptyState variant="inline"` icona `Columns3`, "Nessuna trattativa per {progetto}", "Crea la prima trattativa da un'organizzazione già in anagrafica.", primary "Nuova trattativa", secondary `to="/distribuzione/organizzazioni"` "Vai alle organizzazioni". KPI visibili con 0 |
| Nessun risultato con filtri | Board visibile con colonne vuote ("Nessuna corrispondenza"); sopra il board `EmptyState variant="compact" live` "Nessuna trattativa con questi filtri" + "Reimposta filtri" |
| Errore server (caricamento) | `Alert tone="danger" title="Non riesco a caricare la pipeline"` + `action` "Riprova"; KPI `—`; board nascosto |
| Errore server (spostamento) | Vedi 4.5.2 (rollback + Toast) |
| Colonna vuota | Riquadro tratteggiato "Nessuna trattativa" |
| Colonna compattata / gruppo chiuso | Rail con conteggio |

### 4.7 Responsive

| Breakpoint | Layout |
|---|---|
| < md | Una fase per volta (`StageTabsMobile`), card a tutta larghezza, filtri in Drawer bottom, KPI `grid-cols-2`, azione primaria full width sotto il titolo (< sm) |
| md - lg | Board a colonne 16rem (`--kanban-col-w` ridotto), sidebar a rail, KPI 4 colonne compatte, Switch "Compatta" visibile |
| >= lg | Board a colonne 18rem, come mockup 4.1 |
| >= xl | Stessi valori; il board sfrutta l'ampiezza (`PageContainer variant="wide"`) |

---

## 5. Schermata 2 — Scheda trattativa (Drawer largo, `?opp=<id>`)

Si usa il `Drawer` reale con un nuovo `size="xl"` (56rem, `max-w-drawer-xl`; sotto `sm` resta a schermo intero come oggi). Dipendenza per frontend-dev: aggiungere la chiave `xl` in `Drawer.tsx` e il token `--container-drawer-xl` (sezione 9).
Dentro il Drawer il layout usa **container query** (`@container` sul corpo, `@2xl:`) e non i breakpoint di viewport, così non dipende da quale pagina lo monta.

### 5.1 Mockup desktop (Drawer 56rem a destra)

```
┌ Drawer (role=dialog, aria-labelledby titolo) ─────────────────────────────────────────────┐
│ Teatro Verdi                                                              [X Chiudi]       │  h2 = nome organizzazione
│ Trattativa · Le mani · Resp. Chiara Cappelli                                              │  description
│ [Alta] [Trattativa] [Da verificare]                                                       │  headerExtra (Badge)
├───────────────────────────────────────────────────────────────────────────────────────────┤
│ BARRA FASI (sticky nel corpo)                          ol aria-label="Avanzamento trattativa"│
│ (✓ Da qualif.)>(✓ Da contatt.)>(✓ Primo cont.)>(✓ In attesa)>(✓ Risposta)>(✓ Approf.)>      │
│ [ 7 Trattativa ]>( 8 Proposta )>( 9 Confermato )                                          │
│ Fase 7 di 9 · in fase da 12 giorni              [Avanza a «Proposta inviata»] [Cambia fase v]│
├───────────────────────────────────────────────────────────────────────────────────────────┤
│ Riepilogo | Attività (4) | Storico fasi (7)                              ← Tabs underline  │
├───────────────────────────────────────────────────────────────────────────────────────────┤
│ ┌ Prossima azione ───────────────────────────────┐ ┌ Economia ────────────────────────┐  │
│ │ Invio proposta economica                       │ │ Valore previsto   € 3.000        │  │
│ │ [Scaduta da 3 g]  12 gen 2027 · Chiara         │ │ Costi previsti    € 1.200        │  │
│ │ [Completa] [Riprogramma]                       │ │ Margine previsto  € 1.800 (calc.)│  │
│ └────────────────────────────────────────────────┘ │ Probabilità       60%            │  │
│ ┌ Organizzazione ───────────── [Apri scheda] ────┐ └──────────────────────────────────┘  │
│ │ Teatro Verdi · Teatro comunale, Rassegna       │ ┌ Dettagli ────────────────────────┐  │
│ │ Firenze (FI), Toscana · [Da verificare]        │ │ Primo contatto    3 dic 2026     │  │
│ └────────────────────────────────────────────────┘ │ Ultimo contatto   9 dic 2026     │  │
│ ┌ Referenti (2) ─────────── [+ Aggiungi] ────────┐ │ Fonte lead        Passaparola    │  │
│ │ Anna Rossi  [Direttrice artistica] Principale  │ │ Priorità          [Alta]         │  │
│ │ a.rossi@…  ·  055 123456                       │ │ Responsabile      Chiara C.      │  │
│ │ Luca Bianchi [Programmatore]                   │ └──────────────────────────────────┘  │
│ └────────────────────────────────────────────────┘                                        │
├───────────────────────────────────────────────────────────────────────────────────────────┤
│ footer sticky:  [Modifica trattativa]                       [Aggiungi attività]  (primary)│
└───────────────────────────────────────────────────────────────────────────────────────────┘
```

Tab "Attività":
```
│ ┌ Aggiungi attività… ────────────────────────────────────────────────────────────────┐ │
│ │ (•) Già fatta  ( ) Da pianificare     Tipo [Telefonata v]                           │ │
│ │ [Titolo/nota rapida……………………………………………………………]            Quando [09/12/2026]       │ │
│ │ [Aggiungi]  [Annulla]   ·   [Altri campi…] (apre ActivityFormDialog)               │ │
│ └─────────────────────────────────────────────────────────────────────────────────────┘ │
│ DA FARE (2)                                                                              │
│  [Invio proposta economica]  [Scaduta da 3 g] 12 gen · Chiara   [Completa][Riprogramma][⋯]│
│  [Follow-up]                 [Tra 5 g]       18 gen · Chiara    [Completa][Riprogramma][⋯]│
│ STORICO                                                                                  │
│  ● Telefonata · 9 dic 2026 · Chiara   Esito: richiesto dossier                           │
│  ● Email iniziale · 3 dic 2026 · Chiara   "Inviata presentazione…"  [Mostra tutto]       │
```

Tab "Storico fasi":
```
│  Da «Risposta ricevuta» a «Trattativa»   9 dic 2026, 11:20 · Chiara Cappelli             │
│  Nota: hanno chiesto date a marzo                                                        │
│  Da «In attesa di risposta» a «Risposta ricevuta»   5 dic 2026 · Chiara Cappelli         │
│  Trattativa creata in «Da qualificare»   1 dic 2026 · Chiara Cappelli                    │
```

### 5.2 Mockup mobile (< sm: Drawer a schermo intero)

```
┌──────────────────────────────┐
│ [←]  Teatro Verdi            │   header: freccia "Chiudi dettaglio" (già nel Drawer)
│ Trattativa · Le mani         │
│ [Alta] [Trattativa]          │
├──────────────────────────────┤
│ Fase 7 di 9 · Trattativa     │   barra fasi compatta: testo + barra di avanzamento (aria-hidden)
│ ▓▓▓▓▓▓▓░░                    │
│ [Avanza a «Proposta inv.»]   │   full width
│ [Cambia fase v]              │
├──────────────────────────────┤
│ Riepilogo | Attività | Storico│  Tabs scrollabili (fade-x)
│ (card impilate a 1 colonna)  │
├──────────────────────────────┤
│ [Modifica]  [Aggiungi attiv.]│   footer sticky
└──────────────────────────────┘
```

### 5.3 Componenti

| Componente | Scopo |
|---|---|
| `OpportunityDrawer` | Compone `Drawer` + header + `StageBar` + `Tabs`; carica la trattativa per id |
| `StageBar` | Barra fasi stile Dynamics (sola visualizzazione + 2 azioni) |
| `OpportunitySummary` | Tab Riepilogo: 4 sezioni a Card |
| `NextActionCard` | Prossima azione con Completa/Riprogramma |
| `EconomicsCard` | Valore/costi/margine/probabilità |
| `ContactsList` | Referenti con ruolo e recapiti (riusato nella scheda organizzazione) |
| `ActivityTimeline` | Lista attività (Da fare + Storico) |
| `QuickAddActivity` | Aggiunta rapida in cima alla timeline |
| `ActivityTimelineItem` | Singola attività |
| `StageHistoryList` | Storico cambi fase |
| `CompleteActivityDialog`, `RescheduleActivityDialog` | Dialog azioni attività (8.6, 8.7) |

```ts
interface OpportunityDrawerProps {
  opportunityId: string | null;              // da ?opp
  tab: 'riepilogo' | 'attivita' | 'storico';
  onTabChange: (t: OpportunityDrawerProps['tab']) => void;
  onClose: () => void;
}
interface StageBarProps {
  stages: Stage[];                           // tutte e 12, ordinate
  currentStageId: string;
  enteredCurrentStageAt?: string;            // per "in fase da N giorni"
  lossReason?: string;                       // se kind = lost
  onAdvance: (nextStageId: string) => void;  // apre StageChangeDialog
  onChangeStage: (stageId: string) => void;  // da menu
  disabled?: boolean; loading?: boolean;
}
interface ContactsListProps {
  contacts: { id: string; name: string; role?: string; email?: string; phone?: string; isPrimary?: boolean; source?: string }[];
  onAdd?: () => void; onEdit?: (id: string) => void;
  emptyHint?: string;
}
interface ActivityTimelineProps {
  opportunityId: string;
  items: ActivityItem[]; loading?: boolean; error?: { message: string; onRetry: () => void };
  onComplete: (id: string) => void; onReschedule: (id: string) => void;
  onEdit: (id: string) => void; onCancel: (id: string) => void;
}
interface QuickAddActivityProps {
  opportunityId: string;
  onCreated: (a: ActivityItem) => void;
}
interface ActivityItem {
  id: string; type: string; title: string; status: 'todo' | 'in-progress' | 'done' | 'cancelled';
  dueAt?: string | null; completedAt?: string | null; assigneeName?: string; contactName?: string;
  outcome?: string; notes?: string;
}
```

### 5.4 Specifiche

**Header Drawer**: `title` = nome organizzazione; `description` "Trattativa · {progetto}"; `headerExtra`: Badge priorità, Badge fase (tabella 3), Badge "Da verificare" se pertinente.
Il pulsante Chiudi è già fornito dal `Drawer`. `loading` mostra la barra sottile mentre si aggiorna (contenuto già visibile).

**StageBar (stile Dynamics)**
- Sola visualizzazione: `<ol aria-label="Avanzamento della trattativa">` con le 9 fasi del flusso principale (1-9). Ogni `<li>` ha forma a chevron (`clip-path`, decorativa) e contiene numero + nome (`text-caption`).
  Stato per `<li>` (non solo colore): **completata** = fondo `accent-soft`, testo `accent-text`, icona `Check`, `sr-only` "completata"; **corrente** = fondo `accent`, testo `accent-ink` 600, `aria-current="step"`, `sr-only` "fase attuale";
  **da fare** = fondo `sunken`, testo `ink-muted-strong`, `sr-only` "da fare". Contrasti in 10.2.
- Fasi di coda (Perso, Da ricontattare, Sospeso): la barra mostra tutte le fasi come "da fare" attenuate (nessuna opacity: fondo `sunken`) e sopra la barra compare un `Alert` (`tone` danger/warn/info) "Trattativa persa — Motivo: Nessuna risposta dopo follow-up" / "Da ricontattare dal {data}" / "Sospesa". Nessuna fase corrente evidenziata.
- Riga sotto la barra: "Fase {k} di 9 · in fase da {n} giorni" (`text-caption ink-muted`).
- Azioni: `Button variant="primary" size="sm" trailingIcon=ArrowRight` "Avanza a «{fase successiva}»" (fasi 1-8; assente in 9 e nelle fasi di coda: in quel caso `Button variant="secondary"` "Riapri trattativa" -> dialog con fase di destinazione) +
  `Button variant="secondary" size="sm" trailingIcon=ChevronDown` "Cambia fase" (menu radio delle 12 fasi, come `MoveToStageMenu`). Entrambe aprono `StageChangeDialog` (8.5).
- Sticky `top-0` nel corpo scrollabile (`bg-surface border-b border-line z-10`). < sm: variante compatta (testo "Fase 7 di 9 · Trattativa" + barra di avanzamento `aria-hidden` ad altezza 6px, fondo `sunken`, riempimento `accent`; il testo porta l'informazione).
- Overflow a larghezza ridotta (Drawer 30-40rem): `<ol>` con `overflow-x-auto` e la fase corrente portata in vista (`scrollIntoView({inline:'center'})`, `behavior:'auto'` con reduced-motion).
- Perché NON cliccabile: evita cambi di fase accidentali con un click sulla barra; la tracciatura (nota/motivo) passa sempre da dialog.

**Tab Riepilogo** (`TabsContent`; a `@2xl` griglia 2 colonne `gap-4`, sotto 1 colonna; ordine DOM = ordine di lettura: Prossima azione, Economia, Organizzazione, Referenti, Dettagli):
1. `NextActionCard`: titolo "Prossima azione"; contenuto = titolo azione, Badge urgenza, data, assegnatario; pulsanti `Completa` (icona `Check`) e `Riprogramma` (icona `CalendarClock`) -> dialog 8.6/8.7. Vuota: `Alert tone="warn"` "Nessuna prossima azione pianificata" + `Button` "Pianifica azione" (apre `ActivityFormDialog` in modalità "Da pianificare"). Spec §5.2.
2. `EconomicsCard`: `<dl>` Valore previsto, Costi previsti, **Margine previsto = valore − costi** (calcolato, sola lettura, etichetta "(calcolato)"; se manca uno dei due: "Da definire" `ink-muted`), Probabilità (%). Importi `tabular-nums`, `text-right` in 2 colonne. Pulsante `Button variant="ghost" size="sm"` "Modifica" -> `OpportunityFormDialog`.
3. `Organizzazione` (`Card`): nome (link `/distribuzione/organizzazioni?org=id`), categorie (Badge neutral), località, Badge affidabilità; fonte e data verifica (`text-caption`). Se `to-verify`: testo "Dati non verificati" sempre visibile (Badge warn).
4. `Referenti` (`ContactsList`): per ogni referente nome (600), Badge ruolo (neutral), "Principale" (Badge accent con icona `Star`), email `mailto:` e telefono `tel:` come link con `aria-label` ("Scrivi a Anna Rossi"). Pulsante `Button variant="ghost" size="sm" leadingIcon=Plus` "Aggiungi referente" (apre `ContactFormDialog` con organizzazione preselezionata). Vuota: `EmptyState variant="compact"` "Nessun referente" + azione.
5. `Dettagli`: primo contatto, ultimo contatto, fonte lead, priorità, responsabile, produzione/campagna, e (se Perso) motivo di perdita. Dati assenti = "Da completare".

**Tab Attività — `ActivityTimeline`**
- Struttura: `QuickAddActivity` in cima; sezione "Da fare" (attività `todo`/`in-progress`, ordinate per scadenza crescente, scadute prima); sezione "Storico" (`done`/`cancelled` per data decrescente). Titoli di sezione `h3` `text-overline`.
- `<ol>` con linea verticale `border-line` (decorativa) e pallino con icona del tipo (icone tabella 3). Annullate: titolo barrato? NO (peggiora la leggibilità): Badge neutral "Annullata" + `ink-muted-strong`.
- `ActivityTimelineItem`: riga 1 titolo (600) + tipo (Badge neutral) ; riga 2 data/ora (per le pianificate Badge urgenza) · assegnatario · referente; riga 3 esito/note (troncate a 3 righe con `Button variant="ghost" size="sm"` "Mostra tutto" `aria-expanded`); azioni per le "Da fare": `Completa`, `Riprogramma`, e menu `IconButton MoreHorizontal` "Altre azioni per {titolo}" (Modifica, Annulla attività -> `ConfirmDialog`). Storico: solo menu (Modifica, Elimina esito non previsto in Fase 1).
- Stati: caricamento (3 righe `Skeleton`, `aria-busy`); vuoto totale `EmptyState variant="compact"` icona `ListChecks` "Ancora nessuna attività" "Registra il primo contatto o pianifica un follow-up." (il form rapido sta già sopra, nessun doppione di CTA); errore `Alert danger` + "Riprova".
- Aggiunta o completamento: la lista si aggiorna, annuncio `role="status"` "Attività aggiunta" / "Attività completata"; dopo "Completa" il focus va alla riga successiva "Da fare" (o al titolo sezione se non ce ne sono).

**`QuickAddActivity`**: collassato = pulsante largo (sembra un input) "Aggiungi attività…" (`Button variant="secondary" fullWidth leadingIcon=Plus`, `aria-expanded`). Espanso (focus sul campo Titolo):
`RadioGroup` (Radix o nativo) "Stato": "Già fatta" (default) / "Da pianificare"; `Select` Tipo (17 tipi, default "Telefonata"; ricorda l'ultimo usato in `localStorage cr.crm.lastActivityType`); `Input` Titolo (obbligatorio, placeholder = tipo; se vuoto usa il nome del tipo); `Input type=date` "Quando"
(obbligatorio; "Già fatta": default oggi; "Da pianificare": vuoto); `Button primary size="sm"` "Aggiungi" (Enter nel campo Titolo invia), `Button ghost size="sm"` "Annulla" (Esc richiude, focus sul trigger), `Button ghost` "Altri campi…" (apre `ActivityFormDialog` portando i valori).
Errori inline con `Field.error`. Stato `loading` sul pulsante. Errore server: `Alert danger` sopra i pulsanti, form invariato.

**Tab Storico fasi — `StageHistoryList`**: `<ol>` in ordine decrescente; ogni voce: "Da «{from}» a «{to}»" (voce di creazione: "Trattativa creata in «{fase}»"), data/ora (`<time dateTime>`), utente, nota (se presente). Badge fase con tone di tabella 3. Vuoto non applicabile (c'è sempre la creazione). Loading: 3 righe skeleton. Errore: Alert + Riprova.

**Footer Drawer** (sticky): `Button variant="secondary"` "Modifica trattativa" · `Button variant="primary"` "Aggiungi attività" (apre `ActivityFormDialog` con opportunità preselezionata). Mobile: due bottoni 50/50.

**Stati del Drawer**: loading iniziale (Skeleton: barra fasi + 3 card, `aria-busy`); aggiornamento (prop `loading`); errore (`Alert danger` "Non riesco a caricare la trattativa" + Riprova); 404 (EmptyState); salvataggio in corso (campi del dialog disabilitati; il Drawer resta).

---

## 6. Schermata 3 — `/distribuzione/organizzazioni`

### 6.1 Mockup desktop

```
┌──────────────────────────────────────────────────────────────────────────────────────────────┐
│ Organizzazioni · Le mani                [Importa da contatti teatri]  [+ Nuova organizzazione]│
│ 128 organizzazioni · 34 da verificare                                                         │
│ [Cerca per nome, città…]  Categoria [Tutte v]  Regione [Tutte v]  Provincia [Tutte v]         │
│ Affidabilità [Tutte v]  (Campagna [Tutte v] solo con "Tutti")   (Da verificare 34)  [Reimposta]│
│ Filtri attivi: (Teatro comunale x) (Toscana x)                                                │
│ ┌ Tabella "Elenco organizzazioni" ──────────────────────────────────────────────────────────┐ │
│ │ NOME ↕              LOCALITÀ ↕        CATEGORIE        CAMPAGNE   AFFIDABILITÀ ↕   TRATT. │ │
│ │ Teatro Verdi        Firenze (FI)      Teatro comunale  [Le mani]  [! Da verificare]  2    │ │
│ │ Circolo ARCI Isolotto Firenze (FI)    Circolo/ARCI     [Penelope] [! Da verificare]  0    │ │
│ │ Piemonte dal Vivo   Torino (TO)       Circuito reg.    [Le mani]  [✓ Verificato]     1    │ │
│ └───────────────────────────────────────────────────────────────────────────────────────────┘ │
│ 3 di 128                                                          ‹ Precedente  Successiva › │
└──────────────────────────────────────────────────────────────────────────────────────────────┘
```
Il filtro rapido `Tag` "Da verificare ({n})" (toggle) è sempre visibile accanto ai Select: è il percorso più corto per lavorare i lead non verificati.

### 6.2 Mockup mobile

```
┌──────────────────────────────┐
│ Organizzazioni · Le mani     │
│ 128 · 34 da verificare       │
│ [+ Nuova organizzazione]     │
│ [Importa da contatti teatri] │
│ [Cerca…]        [Filtri (2)] │
│ ┌ Tabella (2 colonne) ─────┐ │
│ │ NOME            AFFID.   │ │
│ │ Teatro Verdi     [! Da   │ │
│ │ Firenze (FI) ·   verif.] │ │
│ │ Teatro comunale          │ │
│ │ Piemonte dal V.  [✓ Ver.]│ │
│ └──────────────────────────┘ │
│ ‹ Precedente  Successiva ›   │
└──────────────────────────────┘
```
Su < md il componente `Table` reale mostra solo "Nome" (con sottoriga località · categoria) e "Affidabilità" tramite `hideBelow` sulle altre colonne: nessuna modifica a `Table` richiesta (la prop `mobile="cards"` di shell-spec NON è implementata e non serve).
Il badge "Da verificare" resta visibile anche a 320px (si va a capo sotto il nome se manca spazio).

### 6.3 Componenti

| Componente | Scopo |
|---|---|
| `OrganizationsPage` | Header, filtri, tabella, paginazione, Drawer |
| `OrganizationFilterBar` | SearchField + Select + Tag + chip filtri attivi (Drawer bottom su < md) |
| `OrganizationsTable` | Configura `Table` (colonne, sort, stati) |
| `ReliabilityBadge` | Badge affidabilità (tabella 3) |
| `ActiveFilterTags` | Chip rimovibili (`Tag onRemove`) + "Reimposta" |
| `OrganizationDrawer` | Dettaglio con tab Dettagli/Referenti/Trattative |
| `ImportTheaterContactsDialog` | Importazione da contatti teatri (sezione 6.5) |
| `Pagination` (nuovo, semplice) | Precedente/Successiva + "N di M" |

```ts
interface OrganizationRow {
  id: string; name: string; categories: string[]; city?: string; province?: string; region?: string;
  campaigns: ('le-mani' | 'penelope')[]; reliability: Reliability; verifiedAt?: string | null;
  opportunitiesCount: number; source?: string;
}
interface OrganizationFilters {
  q: string; category?: string; region?: string; province?: string;
  reliability?: Reliability; campaign?: 'le-mani' | 'penelope'; toVerifyOnly?: boolean;
}
interface OrganizationFilterBarProps {
  value: OrganizationFilters; onChange: (v: OrganizationFilters) => void;
  options: { categories: string[]; regions: string[]; provinces: string[] };   // provinces dipende dalla regione scelta
  projectLocked: boolean;      // true se il progetto non è "Tutti": il Select Campagna non compare
  toVerifyCount: number; resultCount: number;
}
interface ReliabilityBadgeProps { value: Reliability; verifiedAt?: string | null; size?: 'sm' | 'md' }
interface PaginationProps { page: number; pageSize: number; total: number; onPageChange: (p: number) => void }
interface OrganizationDrawerProps {
  organizationId: string | null; tab: 'dettagli' | 'referenti' | 'trattative';
  onTabChange: (t: OrganizationDrawerProps['tab']) => void; onClose: () => void;
}
interface ImportTheaterContactsDialogProps {
  open: boolean; onOpenChange: (o: boolean) => void;
  onImported: (result: { created: number; skipped: number }) => void;
}
```

### 6.4 Specifiche

**Tabella** (`Table`, `caption` "Elenco organizzazioni", `density="comfortable"`, `stickyHeader`):
| Colonna | id | Ordinabile | Visibile da | Contenuto |
|---|---|---|---|---|
| Nome | `name` | si | sempre (`isRowHeader`) | `<button>` che apre il Drawer (`?org=id`), sottoriga `text-caption ink-muted`: su < md "Località · Categoria"; la prima cella ha anche il focus ring |
| Località | `location` | si | `md` | Città (Prov.) · Regione |
| Categorie | `categories` | no | `lg` | fino a 2 Badge neutral + "+N" (`Badge` con `title`-free: la lista completa è nel Drawer) |
| Campagne | `campaigns` | no | `lg` | Badge outline "Le mani" / "Penelope" |
| Affidabilità | `reliability` | si | sempre | `ReliabilityBadge` (`size="md"` se `to-verify`) |
| Trattative | `opportunities` | si | `md` | numero, `text-right` |
| Verifica | `verifiedAt` | si | `xl` | data o "Mai verificata" |
Ordinamento controllato (`sort`/`onSortChange`) e riflesso in `?sort=name:asc`. Ordine predefinito: "Da verificare" prima, poi nome. Paginazione server-side (20/50 per pagina) con `Pagination` sotto la tabella.
Riga "Da verificare": oltre al badge `warn` con icona `TriangleAlert` (size `md`, testo "Da verificare"), la prima cella mostra a destra del nome la microcopy `text-caption warn-text` "Controlla la fonte". Nessun bordo colorato né opacity.

**Filtri**: `SearchField` (label "Cerca organizzazioni", cerca in nome/città/referente); `Select` Categoria, Regione, Provincia (disabilitato finché non si sceglie Regione, con `hint` "Scegli prima la regione"), Affidabilità (Tutte / Da verificare / Verificato / Non aggiornato),
Campagna (solo se progetto = Tutti; altrimenti il filtro è implicito dal progetto e il sottotitolo recita "Collegate a Le mani"); ogni `Select` ha `Field hideLabel` con label visibile come prima opzione "Categoria: tutte". Filtri attivi in `ActiveFilterTags` con `Tag onRemove` (`removeLabel` "Rimuovi filtro Categoria Teatro comunale") e `Button ghost` "Reimposta filtri".
Annuncio `role="status"`: "{n} organizzazioni". Mobile < md: `SearchField` + `Button secondary` "Filtri (n)" -> `Drawer side="bottom"` con i Select impilati, footer "Mostra {n} risultati" + "Reimposta".

**Azioni pagina** (`PageHeader.actions`): `Button variant="primary" leadingIcon=Plus` "Nuova organizzazione" (apre `OrganizationFormDialog`, 8.1); `Button variant="secondary" leadingIcon=Download` "Importa da contatti teatri" (6.5).

**OrganizationDrawer** (`Drawer size="lg"`): `title` nome; `description` "{categorie principali} · {Città (Prov.)}"; `headerExtra`: `ReliabilityBadge size="md"`, Badge campagne. Tab `Dettagli | Referenti ({n}) | Trattative ({n})` (`Tabs`, tab in `?orgtab`).
- **Dettagli**: se `to-verify`, in cima `Alert tone="warn" title="Dati non verificati"` "Controlla la fonte prima di contattare questa organizzazione." con `action` "Segna come verificato" (richiede fonte e, se assente, apre il form modifica sul campo Fonte; imposta data verifica = oggi, Toast "Segnata come verificata"). Se `outdated`: `Alert tone="info"` "Dati non aggiornati dal {data}" + "Segna come verificato".
  Poi `<dl>` a 2 colonne (`@2xl`): **Fonte** (URL come link esterno con testo del dominio + `sr-only` "(si apre in una nuova scheda)", oppure testo; assente: "Da completare"), **Data verifica** (assente: "Mai verificata"), Indirizzo, Sito web, Email generale, Telefono, Capienza, Programmazione, Note, Campagne collegate. Campi vuoti = "Da completare".
- **Referenti**: `ContactsList` completa + `Button primary size="sm"` "Aggiungi referente". Vuota: `EmptyState compact` "Nessun referente" "Aggiungi un referente con recapiti professionali pubblici." + azione. Modifica referente dal menu riga.
- **Trattative**: lista `<ul>` di `Card as="li"`: Badge fase, progetto, valore, prossima azione (Badge urgenza), link "Apri trattativa" -> `/distribuzione/pipeline?opp=id` (con `ButtonLink variant="ghost" size="sm"`). Vuota: `EmptyState compact` "Nessuna trattativa" + `Button primary` "Crea trattativa".
- **Footer**: `Button secondary` "Modifica" · `Button primary leadingIcon=Plus` "Crea trattativa" (apre `OpportunityFormDialog` con organizzazione bloccata e campagna da quelle dell'organizzazione).

### 6.5 `ImportTheaterContactsDialog`
Dialog `size="lg"` "Importa da contatti teatri" (descrizione: "Seleziona i contatti raccolti in Bandi > Contatti teatri. Verranno creati come «Da verificare», con la fonte originale.").
```
┌ Importa da contatti teatri ─────────────────────────────────────────────┐
│ [Cerca nei contatti…]            Mostra solo non ancora importati ( )   │
│ [ ] Seleziona tutti i risultati visibili (24)        Selezionati: 3     │
│ [x] Teatro Verdi · Firenze · teatroverdi.it                             │
│ [ ] Teatro Goldoni · Livorno · …      [Già presente]  (checkbox disab.) │
│ …                                                                       │
│ Campagna da collegare*  (•) Le mani ( ) Penelope ( ) Entrambe           │
│                                [Annulla]   [Importa 3 organizzazioni]   │
└─────────────────────────────────────────────────────────────────────────┘
```
- Elenco con `Checkbox` (`label` = nome, `description` = città · dominio fonte); duplicati rilevati (stesso nome normalizzato + città) = `Badge neutral` "Già presente" e checkbox `disabled` con link "Apri" all'organizzazione esistente.
- "Seleziona tutti i risultati visibili" = `Checkbox` con stato indeterminato (`aria-checked="mixed"`).
- Campagna da collegare obbligatoria (preselezionata dal progetto, se non "Tutti").
- Footer: `Button primary` "Importa {n} organizzazioni" (disabilitato con 0 selezionati; `aria-disabled` + hint "Seleziona almeno un contatto"), `loading` durante l'import; esito: Toast `ok` "{c} organizzazioni importate, {s} già presenti" e la tabella si aggiorna con filtro "Da verificare" suggerito (azione toast "Mostra").
- Stati: caricamento (5 righe skeleton), vuoto "Nessun contatto da importare" "Raccogli prima i contatti in Bandi > Contatti teatri." + `ButtonLink` "/bandi/contatti"; errore `Alert danger` + Riprova; import parziale: Alert warn con elenco dei saltati.

### 6.6 Stati della schermata

| Stato | Comportamento |
|---|---|
| Caricamento | `Table loading` (5 righe skeleton), conteggi nel header "—" |
| Vuoto assoluto | `EmptyState variant="page"` icona `Landmark` "Nessuna organizzazione" "Aggiungi organizzazioni a mano o importale dai contatti teatri già raccolti." primary "Nuova organizzazione", secondary "Importa da contatti teatri" |
| Nessun risultato | `Table empty` = `EmptyState variant="inline" live` icona `SearchX` "Nessuna organizzazione con questi filtri" + "Reimposta filtri" |
| Errore server | `Table error={{ message, onRetry }}` (Alert danger "Non riesco a caricare i dati" + Riprova) |
| Drawer 404 | EmptyState error "Organizzazione non trovata" |

---

## 7. Schermata 4 — `/distribuzione/attivita`

### 7.1 Mockup desktop

```
┌────────────────────────────────────────────────────────────────────────────────────────────┐
│ Attività · Le mani                                                    [+ Nuova attività]   │
│ 7 da fare · 2 scadute                                                                      │
│ [Cerca attività…]   Tipo [Tutti v]   Assegnata a [Tutti v]            [Reimposta filtri]   │
│                                                                                            │
│ [CalendarX] Scadute (2)                                                                    │
│ ┌────────────────────────────────────────────────────────────────────────────────────────┐ │
│ │ [Mail]  Follow-up a Teatro Verdi                               [Scaduta da 3 g]        │ │
│ │         Teatro Verdi · Trattativa · Chiara C.                  12 gen 2027             │ │
│ │                                                  [✓ Completa] [Riprogramma] [⋯]        │ │
│ ├────────────────────────────────────────────────────────────────────────────────────────┤ │
│ │ [Phone] Telefonata a Circuito CLAPS                            [Scaduta ieri]  …       │ │
│ └────────────────────────────────────────────────────────────────────────────────────────┘ │
│ [CalendarClock] Questa settimana (3)                                                       │
│ │ [FileText] Invio dossier a Piemonte dal Vivo     [Oggi]  … [Completa] [Riprogramma]    │ │
│ │ [Users]    Incontro con ATER                      [Gio 14 gen]                          │ │
│ [ListChecks] Da fare (2)   (oltre questa settimana o senza data)                           │
│ │ …                                                                                      │ │
└────────────────────────────────────────────────────────────────────────────────────────────┘
```

### 7.2 Mockup mobile

```
┌──────────────────────────────┐
│ Attività · Le mani           │
│ 7 da fare · 2 scadute        │
│ [+ Nuova attività]           │
│ [Cerca…]        [Filtri (1)] │
│ Scadute (2)                  │
│ ┌──────────────────────────┐ │
│ │ [Mail] Follow-up a Teatro│ │
│ │ Verdi                    │ │
│ │ [Scaduta da 3 g]         │ │
│ │ Teatro Verdi · Chiara C. │ │
│ │ [✓ Completa][Riprogramma]│ │  due bottoni 50/50, 40px
│ └──────────────────────────┘ │
│ Questa settimana (3) …       │
└──────────────────────────────┘
```

### 7.3 Componenti e regole

| Componente | Scopo |
|---|---|
| `ActivitiesPage` | Header, filtri, tre sezioni |
| `ActivityFilterBar` | SearchField + Select Tipo + Select Assegnatario (+ Drawer bottom su < md) |
| `ActivitySection` | `<section>` con titolo h2, conteggio, lista, stato vuoto |
| `ActivityRow` | Riga/card attività con azioni |
| `DueBadge` | Badge di scadenza relativa (tabella 3, righe "Prossima azione") |

```ts
interface ActivityRowData {
  id: string; title: string; type: string; status: 'todo' | 'in-progress';
  dueAt: string | null; assigneeName?: string;
  organizationName?: string; opportunityId?: string; opportunityStageName?: string; projectId?: 'le-mani' | 'penelope';
}
interface ActivitySectionProps {
  id: 'overdue' | 'week' | 'todo'; title: string; items: ActivityRowData[];
  tone?: 'danger' | 'default'; emptyText: string; showProject: boolean;
  onComplete: (id: string) => void; onReschedule: (id: string) => void; onOpenOpportunity: (oppId: string) => void;
}
interface DueBadgeProps { dueAt: string | null; today?: Date }
```
Raggruppamento (calcolato lato UI sulla data locale, settimana lun-dom): **Scadute** = `dueAt` < inizio di oggi; **Questa settimana** = da oggi a domenica (quelle di oggi con Badge warn "Oggi", ordinate per ora); **Da fare** = dopo domenica o senza data.
Solo attività `todo`/`in-progress`; le completate/annullate non compaiono qui (restano nello storico della trattativa).
Ordine in sezione: scadenza crescente; senza data per ultime.

**`ActivityRow`**: `<li>` dentro `<ul>` in `Card padding="none"` con divisori `border-line`. Contenuto: icona tipo in cerchio `sunken` (aria-hidden, il tipo è nel testo `text-caption`) · titolo (`<button>` se ha `opportunityId`: apre `?opp=` e il tab Attività; altrimenti testo) · sottoriga "{Organizzazione} · {fase} · {assegnatario}" ·
`DueBadge` + data a destra (`tabular-nums`). Azioni: `Button variant="secondary" size="sm" leadingIcon=Check` "Completa" e `Button variant="ghost" size="sm" leadingIcon=CalendarClock` "Riprogramma"; il nome accessibile include il titolo: `aria-label="Completa: {titolo}"`, `"Riprogramma: {titolo}"`.
Mobile: azioni su riga propria, grid 2 colonne, target 40px.
Con `showProject` (progetto = Tutti): Badge outline progetto accanto al titolo.

**Azioni**: `Completa` -> `CompleteActivityDialog` (8.6); `Riprogramma` -> `RescheduleActivityDialog` (8.7). Dopo il completamento la riga esce dalla lista, Toast `ok` "Attività completata" (azione "Annulla" ripristina a "da fare"), il conteggio si aggiorna, il focus va al pulsante "Completa" della riga successiva nella stessa sezione o al titolo della sezione se vuota. Annuncio `role="status"`.

**Stati**
| Stato | Comportamento |
|---|---|
| Caricamento | 3 sezioni con titolo e 3 righe skeleton ciascuna, `aria-busy`, `sr-only` "Caricamento delle attività…" |
| Sezione vuota | "Scadute": `EmptyState compact` icona `CircleCheck` "Nessuna attività scaduta" (tono positivo, `ok`); "Questa settimana": "Niente in programma questa settimana"; "Da fare": "Nessuna altra attività" |
| Vuoto assoluto | `EmptyState variant="page"` icona `ListChecks` "Nessuna attività da fare" "Pianifica un follow-up o registra un contatto dalla scheda di una trattativa." primary "Nuova attività", secondary `to="/distribuzione/pipeline"` "Vai alla pipeline" |
| Nessun risultato filtri | `EmptyState inline live` "Nessuna attività con questi filtri" + Reimposta |
| Errore server | `Alert danger` "Non riesco a caricare le attività" + Riprova |
| Errore azione | Toast `danger` + riga invariata |

Il titolo di sezione "Scadute" usa icona `CalendarX` + testo `danger` (non solo colore) e il conteggio in `Badge tone="danger"`; le altre sezioni `ink`. Sezione "Scadute" sempre per prima, aperta; nessuna sezione comprimibile in Fase 1.

---

## 8. Schermata 5 — Form e dialog

Regole comuni (tutti i form sono `Dialog size="md"`; l'import `lg`):
- `Field` con `label` sempre visibile, `required` (asterisco + `required` sul controllo), `hint`, `error`. Obbligatori minimi indicati con "*"; legenda in cima al form: "* campo obbligatorio" (`text-caption ink-muted`).
- Validazione: al submit tutti i campi; poi `onBlur` per i campi già toccati; re-validazione `onChange` solo dopo il primo errore. Al submit con errori: `Alert tone="danger" role="alert"` in cima al corpo "Controlla {n} campi" con elenco di link ai campi (`<a href="#id">` che spostano il focus) e il focus va al primo campo non valido.
- Layout campi: `grid-cols-1 sm:grid-cols-2 gap-4`; campi lunghi (note, indirizzo) `sm:col-span-2`. Il corpo scorre dentro il Dialog (`max-h-85dvh`), il footer resta visibile.
- Footer: `Button secondary` "Annulla" + `Button primary` con verbo specifico ("Crea organizzazione", "Salva modifiche"). `loading` sul primario, tutti i campi `disabled`, `dismissible={false}` finché salva.
- Chiusura con modifiche non salvate (Esc/X/click fuori/Annulla): `ConfirmDialog` "Scartare le modifiche?" "Le modifiche non salvate andranno perse." conferma "Scarta modifiche" (tone danger), annulla "Continua a modificare". Nessun confirm se il form è intatto.
- Errore server: `Alert danger` in cima ("Non siamo riusciti a salvare. {messaggio}") + il form resta compilato; errori di campo del server (422) mappati sui `Field.error`. Conflitto duplicato (409): `Alert warn` "Esiste già «{nome}» a {città}" + `Button ghost` "Apri esistente" (chiude il form, apre il Drawer).
- Successo: Dialog chiuso, Toast `ok` ("Organizzazione creata", azione "Apri" se pertinente), lista aggiornata, focus sull'elemento d'origine o sul nuovo elemento.
- Dialog aperto DA un Drawer (es. "Aggiungi referente" nella scheda): usa lo z-index annidato (sezione 9) così overlay e contenuto stanno sopra il Drawer; alla chiusura il focus torna al pulsante che l'ha aperto nel Drawer.
- Importi: `Input inputMode="decimal"` con prefisso `€`; accetta `1200`, `1.200,50`, `1200,5`; formatta al blur ("€ 1.200,50"); invalido: "Inserisci un importo valido, ad esempio 1200,50"; negativo: "L'importo non può essere negativo".
- Date: `Input type="date"` (nativo: tastiera e mobile). Orario facoltativo `type="time"`.
- Privacy: dove ci sono recapiti, `hint` "Inserisci solo recapiti professionali pubblici" (spec §4.2/§16).

### 8.1 `OrganizationFormDialog` — "Nuova organizzazione" / "Modifica organizzazione"

```
┌ Nuova organizzazione ─────────────────────────────────────────────[X]┐
│ * campo obbligatorio                                                  │
│ Nome *                           [____________________________]      │
│ Categorie *  (almeno una)                                             │
│   [x] Teatro comunale   [ ] Teatro indipendente   [ ] Festival …      │
│ Campagne *   [x] Le mani   [ ] Penelope                               │
│ Città [__________]  Provincia [__]  Regione [Seleziona v]             │
│ Fonte [https://… oppure riferimento]   Data verifica [gg/mm/aaaa]     │
│ Affidabilità [Da verificare v]                                        │
│ [v] Altri dettagli (indirizzo, sito, email, telefono, capienza, …)    │
│                                  [Annulla]  [Crea organizzazione]     │
└───────────────────────────────────────────────────────────────────────┘
```
| Campo | Controllo | Regole |
|---|---|---|
| Nome * | `Input` | obbligatorio, 2-200 car., trim. "Inserisci il nome dell'organizzazione." Controllo duplicati on blur (API): `Alert warn` non bloccante "Potrebbe esistere già: «{nome}» a {città}. [Apri]" |
| Categorie * | `fieldset` + legenda, griglia di `Checkbox` (2 col da `sm`) | almeno 1. "Scegli almeno una categoria." Elenco da configurazione (spec §4.1: valori iniziali diversi per Penelope/Le mani: si mostrano prima quelle della campagna selezionata, poi le altre) |
| Campagne * | `fieldset`, due `Checkbox` | almeno 1. "Collega almeno una campagna." Preselezione dal progetto corrente (non "Tutti") |
| Città, Provincia, Regione | `Input`, `Input maxLength=2` (maiuscolo automatico, `^[A-Z]{2}$`: "Usa la sigla di 2 lettere, ad esempio FI"), `Select` | facoltativi ma consigliati (hint "Serve per i filtri per zona") |
| Fonte | `Input` | facoltativo, max 500; se contiene `http` deve essere URL valido: "Inserisci un indirizzo valido che inizi con https://" |
| Data verifica | `Input type=date` | non nel futuro: "La data di verifica non può essere futura." |
| Affidabilità | `Select` | default "Da verificare". Se "Verificato": Fonte e Data verifica diventano obbligatorie: "Per segnare come verificato indica la fonte e la data di verifica." |
| Altri dettagli (disclosure `Button ghost` con `aria-expanded`, aperta in modifica se ci sono dati) | Indirizzo (via, CAP, nazione), Sito web (URL), Email generale (email), Telefono, Capienza (intero >= 0), Programmazione, Note (`textarea`, max 2000) | Email: "Inserisci un indirizzo email valido." Sito: "Inserisci un indirizzo valido che inizi con https://". Telefono: cifre, spazi, `+ ( ) -` (min 6 cifre) "Inserisci un numero di telefono valido." Capienza: "Inserisci un numero intero positivo." |

Minimi per creare: **Nome, almeno una Categoria, almeno una Campagna**. Tutto il resto resta "Da completare". Nuove organizzazioni nascono "Da verificare" se non si dichiara altro.

### 8.2 `ContactFormDialog` — "Nuovo referente" / "Modifica referente"
| Campo | Controllo | Regole |
|---|---|---|
| Organizzazione * | `Select`/combobox (bloccato e solo lettura se aperto dalla scheda organizzazione/trattativa) | obbligatorio: "Scegli l'organizzazione." |
| Nome * | `Input` | obbligatorio, 1-100 |
| Cognome | `Input` | facoltativo (spec §4.3 lo prevede ma non è sempre noto; hint "Se non lo conosci lascia vuoto") |
| Ruolo | `Input` con suggerimenti (`datalist`: Direttore artistico, Programmatore, Gestore, Ufficio cultura, Altro) | facoltativo, max 100 |
| Email professionale | `Input type=email` | formato valido |
| Telefono professionale | `Input type=tel` | come 8.1 |
| Fonte del contatto | `Input` | facoltativo; hint "Dove hai trovato il recapito (sito ufficiale, passaparola…)" |
| Referente principale | `Checkbox` | se un altro referente è principale, hint "Sostituirà «{nome}» come principale" |
| Note professionali | `textarea` | max 1000 |
Messaggio non bloccante: `Alert tone="info"` se mancano sia email sia telefono: "Senza email o telefono non potrai contattare questa persona dall'app." Minimi: **Organizzazione e Nome**.

### 8.3 `OpportunityFormDialog` — "Nuova trattativa" / "Modifica trattativa"
```
┌ Nuova trattativa ────────────────────────────────────────────────────[X]┐
│ Organizzazione *  [ Cerca organizzazione…                         v ]    │
│ Progetto *   (•) Le mani   ( ) Penelope                                  │
│ Priorità [Media v]     Fase iniziale [Da qualificare v]                  │
│ Valore previsto [€ ____]   Costi previsti [€ ____]   Probabilità [__ %]  │
│ Margine previsto: da definire (calcolato)                                │
│ Fonte lead [Seleziona v]    Responsabile [Chiara Cappelli v]             │
│ Prossima azione [________________]   Data prossima azione [gg/mm/aaaa]   │
│ Referenti coinvolti   [x] Anna Rossi  [ ] Luca Bianchi                   │
│ Note [______________________________________]                           │
│                                      [Annulla]  [Crea trattativa]        │
└──────────────────────────────────────────────────────────────────────────┘
```
| Campo | Controllo | Regole |
|---|---|---|
| Organizzazione * | `OrganizationCombobox` (cmdk dentro Popover Radix, ricerca per nome/città, ruolo `combobox`+`listbox`; ultima voce "Crea nuova organizzazione…") | obbligatorio: "Scegli un'organizzazione." Bloccato se aperto dal suo Drawer. "Crea nuova…" chiude il form e apre `OrganizationFormDialog`; al salvataggio riapre questo form con l'organizzazione preselezionata |
| Progetto * | `RadioGroup` | obbligatorio; preselezionato dal selettore progetto (non "Tutti") o dall'unica campagna dell'organizzazione; limitato alle campagne dell'organizzazione ("Questa organizzazione non è collegata a Penelope": opzione disabilitata con hint) |
| Priorità | `Select` Alta/Media/Bassa | default Media |
| Fase iniziale | `Select` 12 fasi | default "Da qualificare"; solo in creazione (in modifica la fase si cambia dalla barra fasi) |
| Valore / Costi previsti | `Input inputMode=decimal` | facoltativi, >= 0 |
| Margine previsto | testo calcolato (`text-body`, non campo) | valore − costi, "Da definire" se manca uno; negativo in `danger` + icona `TrendingDown` + testo "Margine negativo" |
| Probabilità | `Input type=number` 0-100 | facoltativo, intero: "Inserisci un numero da 0 a 100." (configurabile, spec §5.2) |
| Fonte lead | `Select`: Ricerca web, Passaparola, Rete, Candidatura, Contatto in ingresso, Altro | facoltativo |
| Responsabile | `Select` utenti | default utente corrente |
| Prossima azione / Data | `Input` + `Input type=date` | se c'è una prossima azione serve la data: "Indica entro quando va fatta."; se c'è la data serve il testo (default: "Prossima azione"). Crea un'attività "da fare" collegata |
| Referenti | `Checkbox` dell'organizzazione scelta | facoltativo; se vuota: hint "Potrai aggiungerli dopo" |
| Note | `textarea` | max 2000 |
Minimi: **Organizzazione e Progetto**. Una trattativa duplicata (stessa organizzazione + progetto già aperta) è bloccata dal server (409): `Alert warn` "C'è già una trattativa aperta per questa organizzazione in {progetto}." + "Apri esistente".
"Motivo di perdita" non compare qui (si imposta con il cambio fase).

### 8.4 `ActivityFormDialog` — "Nuova attività" / "Modifica attività"
| Campo | Controllo | Regole |
|---|---|---|
| Tipo * | `Select` 17 tipi | obbligatorio, default "Altro" (o ultimo usato) |
| Titolo * | `Input` | obbligatorio, 2-200; default = nome del tipo se vuoto al submit: "Scrivi un titolo per l'attività." solo se tipo "Altro" |
| Stato * | `RadioGroup` Da fare / Già fatta (+ In corso e Annullata solo in modifica) | default "Da fare" da Attività, "Già fatta" da QuickAdd |
| Scadenza / Data * | `Input type=date` + `Input type=time` (facoltativo) | "Da fare": obbligatoria "Indica quando va fatta."; passata: hint warn "La data è passata: l'attività risulterà scaduta." |
| Trattativa | combobox trattative aperte (filtrate per progetto) | facoltativa; se scelta, imposta organizzazione, progetto e campagna e li blocca |
| Organizzazione / Referente | combobox + `Select` referenti | facoltativi; senza trattativa: organizzazione facoltativa |
| Progetto * | `RadioGroup` | obbligatorio SOLO se non c'è una trattativa e il progetto corrente è "Tutti" |
| Assegnatario | `Select` utenti | default utente corrente |
| Esito | `textarea` | visibile solo se "Già fatta"; max 1000 |
| Note | `textarea` | max 2000 |
Minimi: **Tipo, Titolo (anche automatico), Data** (e Progetto se serve). Allegati e promemoria: fuori Fase 1 (nessun campo finto).

### 8.5 `StageChangeDialog`
Dialog `size="md"`. Titolo "Sposta in «{fase}»", descrizione "{organizzazione} · da «{fase attuale}» a «{fase nuova}»". Footer: `Annulla` + `Button primary` "Sposta in {fase}" (per Perso `variant="danger"`: "Segna come persa").
| Destinazione | Campi |
|---|---|
| Qualsiasi (da Drawer) / 1-9 | `Field` "Nota" `textarea` (facoltativa, hint "Resterà nello storico delle fasi") |
| Perso | `Select` "Motivo di perdita *" (configurabile; default: Non interessato, Nessuna risposta dopo i follow-up, Calendario pieno, Budget insufficiente, Spazio non adatto, Altro) obbligatorio "Scegli il motivo."; Nota (obbligatoria se "Altro": "Specifica il motivo.") |
| Da ricontattare | `Input type=date` "Ricontatta il" (facoltativo; se presente crea la prossima azione "Ricontattare"); Nota |
| Sospeso | `Input type=date` "Riprendi il" (facoltativo); Nota |
| Riapertura (da Perso/Sospeso/Da ricontattare) | `Select` "Torna alla fase" (solo fasi 1-9, default l'ultima fase aperta); Nota |
Focus iniziale: primo campo (Motivo se Perso, altrimenti Nota). `Ctrl+Enter` invia dal textarea. Errore server in `Alert`. Dopo il salvataggio: vedi 4.5 (focus + annuncio).

### 8.6 `CompleteActivityDialog`
Titolo "Completa attività", descrizione = titolo attività. Campi: Esito (`textarea`, facoltativo, focus iniziale), `Checkbox` "Pianifica un follow-up" (se spuntata: `Input type=date` "Quando" preimpostata a +{N} giorni lavorativi con N dalla configurazione — spec §6.3, default 5 —, `Input` "Titolo" preimpostato "Follow-up"; la data è modificabile; nessun invio email automatico).
Footer: "Annulla" / `Button primary` "Segna come completata". Il follow-up viene creato come nuova attività "da fare" sulla stessa trattativa.

### 8.7 `RescheduleActivityDialog`
Titolo "Riprogramma attività", descrizione = titolo + scadenza attuale. Campi: scorciatoie `Tag` toggle ("Domani", "Tra 3 giorni", "Prossima settimana": impostano la data), `Input type=date` "Nuova data *" (obbligatoria; deve essere diversa dall'attuale: "Scegli una data diversa."), `Input type=time` facoltativo, Nota facoltativa (motivo). Footer "Annulla" / "Riprogramma". Se la nuova data è passata: hint warn.

---

## 9. Token nuovi o estensioni (da confermare dal PO, aggiuntivi: nessun valore esistente cambia)

Tutti i colori riusano token esistenti di `tokens.md`. Estensioni layout/stack:

| Token | Valore chiaro / scuro | Uso |
|---|---|---|
| `--container-drawer-xl` (`max-w-drawer-xl`) | 56rem (uguale nei due temi) | Drawer scheda trattativa (`Drawer size="xl"`) |
| `--kanban-col-w` | 18rem (16rem tra md e lg) | larghezza colonna fase |
| `--kanban-col-w-collapsed` | 3rem | colonna compattata (rail) |
| `--kanban-gap` | 0.75rem (`gap-3`) | spazio tra colonne |
| `--z-overlay-nested` | 55 | scrim di un Dialog aperto sopra un Drawer |
| `--z-modal-nested` | 56 | contenuto di un Dialog aperto sopra un Drawer (resta sotto `--z-popover` 60) |

Problema da correggere (frontend-dev): oggi `Dialog` usa `z-(--z-overlay)` (40) per lo scrim e `z-(--z-modal)` (50) per il contenuto, esattamente come `Drawer`. Un Dialog aperto dal Drawer (form referente, completa attività, cambio fase)
avrebbe lo scrim DIETRO il pannello del Drawer (40 < 50) e il contenuto allo stesso livello (vince l'ordine di montaggio). Soluzione: prop `nested?: boolean` su `Dialog` che usa i due z-index nuovi. I menu (`--z-popover` 60) e i Toast (80) restano sopra.

Mappa colori-ruolo usata dalle nuove schermate (nessun nuovo esadecimale):
| Ruolo | Token |
|---|---|
| Sfondo pagina / colonna / card | `canvas` / `sunken` / `surface` |
| Testo secondario nell'header colonna e nel rail (su `sunken`) | `ink-muted-strong` |
| Testo secondario su card | `ink-muted` |
| Fase barra: completata / corrente / da fare | `accent-soft`+`accent-text` / `accent`+`accent-ink` / `sunken`+`ink-muted-strong` |
| Scaduto / oggi / imminente / ok | `danger-soft`+`danger` / `warn-soft`+`warn-text` / `gold-soft`+`gold-text` / `ok-soft`+`ok` |
| Da verificare / verificato / non aggiornato | `warn-soft`+`warn-text` / `ok-soft`+`ok` / `gold-soft`+`gold-text` |
| Card appena spostata | `accent-soft` |
| Focus | `focus` (ring 2px offset 2px) |

---

## 10. Audit accessibilità WCAG 2.1 AA

### 10.1 Esito: **A11Y: PASSA con 3 attenzioni di implementazione** (le coppie sono calcolate da `tokens.md` §10; da riverificare con axe al primo build)

### 10.2 Contrasto (testo 4.5:1, UI 3:1; valori chiaro / scuro già calcolati in `tokens.md`)
| Coppia | Rapporto | Esito |
|---|---|---|
| `ink` su `canvas`/`surface`/`sunken` | 14.5-15.6 / 13.3-15.8 | OK |
| `ink-muted` su `surface` (card, testi secondari) | 5.28 / 6.89 | OK |
| `ink-muted-strong` su `sunken` (header colonna, rail, StageBar "da fare") | 5.62 / 6.27 | OK |
| `accent-text` su `accent-soft` (fasi completate, badge) | 6.94 / 5.33 | OK |
| `accent-ink` su `accent` (fase corrente, bottone primario) | 8.54 / 4.77 | OK (scuro al limite: non usare corpo < 12px) |
| `danger` su `danger-soft` (Scaduta) | 5.34 / 5.79 | OK |
| `warn-text` su `warn-soft` (Da verificare, Oggi) | 5.04 / 6.47 | OK |
| `gold-text` su `gold-soft` (Tra n g, Non aggiornato) | 5.43 / 6.25 | OK |
| `ok` su `ok-soft` (Verificato) | 4.97 / 6.64 | OK |
| `info` su `info-soft` (fasi 3-6) | 5.60 / 7.0 | OK |
| Bordo controlli `line-strong` su `surface` (Input/Select/Checkbox/Tag toggle) | 3.96 / 3.93 | OK (>= 3:1) |
| Focus ring `focus` su `canvas`/`surface`/`sunken`/`accent-soft` | 8.07-6.94 / 4.81-3.80 | OK (>= 3:1) |
| Bordo card `line` | 1.31-1.39 | Decorativo: il confine della card non è necessario per capire il contenuto (testo + struttura DOM) |
Attenzione 1: StageBar "corrente" scuro `accent-ink` su `accent` = 4.77 (soglia 4.5): mantenere `text-caption` 600 a 12px minimo, mai più piccolo.

### 10.3 Verifiche per requisito
| Requisito | Come è soddisfatto |
|---|---|
| 1.4.1 Uso del colore | Ogni stato ha icona + testo: scaduta/oggi/tra n g, fasi, affidabilità, priorità, fase barra (check, `aria-current`, `sr-only`), margine negativo. Nessun bordo o opacity come unico segnale |
| 1.3.1 Struttura | h1 pagina; colonne kanban `section` + h2; sezioni attività `section` + h2; timeline `ol`; storico `ol`; dati `dl`; tabella con `caption`, `th scope`, `aria-sort`; gruppi di Tag/Checkbox in `fieldset`/`role="group"` con legenda |
| 1.3.2 Ordine | Ordine DOM = visivo: colonne per fase, card per ordinamento, Drawer: titolo, barra fasi, tab, contenuto, footer |
| 1.4.10 Reflow / 1.4.4 | Nessuno scroll bidimensionale tranne il board (contenuto kanban, eccezione ammessa); < md una fase per volta, nessun contenuto perso a 320px e zoom 200% |
| 1.4.11 Contrasto UI | `line-strong` sui controlli; badge con testo; rail e card raggiungibili |
| 2.1.1 Tastiera | Nessuna azione solo-drag/solo-hover. Kanban: Tab tra titolo card e menu; menu Radix con frecce/typeahead; board region `tabindex=0` scorre con frecce; Drawer/Dialog con trap e Esc; QuickAdd con Enter/Esc |
| 2.1.2 Niente trappole | Radix gestisce trap e ritorno focus; Dialog annidato: Esc chiude solo il livello superiore |
| 2.4.3 Ordine del focus | Dopo spostamento fase: focus sulla card nella nuova colonna (4.5); dopo completa: riga successiva; dopo chiusura Drawer/Dialog: elemento d'origine; dopo "Nuova trattativa" creata: Toast con azione "Apri" e focus sul trigger |
| 2.4.6/2.4.7 Etichette e focus visibile | Ring `focus` su tutti i controlli; card con ring sull'intero rettangolo; `Field` con label visibile |
| 2.5.5 (AAA, buona pratica) / 2.5.8 | Target >= 36px, 40px su `pointer: coarse` (IconButton menu card, Tag, bottoni riga); bottoni "Completa"/"Riprogramma" 40px mobile |
| 3.3.1/3.3.2/3.3.3 Errori | `Field` con `aria-invalid` + `aria-describedby`, messaggio in italiano con come correggere; riepilogo errori `role="alert"` con link ai campi; focus al primo errore; hint per formati (importi, date, sigla provincia) |
| 3.3.4 Prevenzione errori | `ConfirmDialog` per annulla attività e scarta modifiche; cambio a Perso con motivo; "Annulla" nel Toast dopo spostamento/completamento |
| 4.1.2 Nome, ruolo, valore | Icon-button con `label`: "Azioni per {org}", "Comprimi colonna {nome}", "Altre azioni per {titolo}", "Cancella ricerca", "Chiudi"; bottoni ripetuti con contesto ("Completa: {titolo}"); Tag `aria-pressed`; menu radio; Tabs Radix; `aria-expanded` su disclosure |
| 4.1.3 Messaggi di stato | Live region `role="status"` per: conteggio risultati filtri, spostamento fase (con posizione), completamento/riprogrammazione, import, caricamento; `role="alert"` per errori di salvataggio |
| 2.3.3 / reduced motion | Colonne: compattazione istantanea (nessuna transizione di larghezza se `prefers-reduced-motion`); Drawer/Dialog solo fade; `scrollIntoView` con `behavior: 'auto'`; skeleton statico; evidenziazione card spostata è solo colore di fondo, senza animazione |
| 1.3.4 / 1.3.5 | `autocomplete` appropriati nei form referente (`name`, `email`, `tel`, `organization-title` per ruolo) |

Attenzione 2 (kanban e lettori di schermo): con molte card per colonna la navigazione a Tab è lunga. Mitigazioni specificate: heading h2 per colonna (navigazione per titoli del lettore), il board è una `region` etichettata, il conteggio è nel nome del titolo. Opzionale futuro (non Fase 1): scorciatoia "J/K" tra card, non necessaria alla conformità.
Attenzione 3 (Dialog annidati): garantire il z-index nested (sezione 9) e verificare che `aria-hidden`/`inert` di Radix sul Drawer sottostante non rimuova la possibilità di tornare al trigger alla chiusura (`onCloseAutoFocus` -> elemento nel Drawer, non `body`).

---

## 11. User flow

**Flusso A — Lavorare la pipeline di mattina**
1. `/distribuzione/pipeline`, progetto "Le mani". KPI: "Azioni scadute 5". Click sul KPI -> filtro `?scadute=1`; le colonne mostrano solo le trattative con azione scaduta; annuncio "5 trattative".
2. Tab sul titolo della prima card, Enter -> Drawer `?opp=...` (focus nel Drawer sul titolo/primo controllo). Tab Attività -> "Completa" sulla telefonata scaduta -> dialog: esito "richiesto dossier", spunta "Pianifica follow-up" -> "Segna come completata".
3. Barra fasi: "Avanza a «Approfondimento richiesto»" -> dialog con nota -> conferma. Toast "Spostata". Chiusura Drawer (Esc): focus torna alla card (ora in nuova colonna).

**Flusso B — Spostare una card senza mouse**
1. Tab fino al pulsante "Azioni per Teatro Verdi" -> Enter -> menu. Scrivere "Prop" (typeahead) -> `3 Proposta inviata` -> Enter. Spostamento immediato, Toast "Spostata in Proposta inviata" [Annulla], annuncio con posizione; focus sulla card nella nuova colonna.
2. Stesso menu, voce "Perso" -> dialog "Segna come persa": motivo obbligatorio "Nessuna risposta dopo i follow-up" -> conferma. La card entra nel gruppo "Chiuse e in pausa" (chiuso): Toast "Spostata in Perso" [Mostra].

**Flusso C — Importare e qualificare organizzazioni**
1. `/distribuzione/organizzazioni` -> "Importa da contatti teatri" -> seleziona 12 contatti (3 "Già presente" disabilitati), campagna "Le mani" -> "Importa 12 organizzazioni". Toast con "Mostra".
2. Filtro "Da verificare". Apre una riga -> Drawer: Alert "Dati non verificati" -> verifica la fonte sul sito -> "Segna come verificato" (data verifica = oggi). Aggiunge referente (ruolo "Direttore artistico").
3. "Crea trattativa" dal footer del Drawer -> form con organizzazione bloccata, progetto "Le mani", prossima azione "Email iniziale" entro venerdì -> "Crea trattativa". Toast "Trattativa creata" [Apri].

**Flusso D — Smaltire le attività**
`/distribuzione/attivita` -> "Scadute (2)" -> "Riprogramma: Follow-up a Teatro Verdi" -> scorciatoia "Tra 3 giorni" -> "Riprogramma"; la riga passa in "Questa settimana"; annuncio "Attività riprogrammata a {data}"; focus sulla riga successiva.

**Flusso E — Primo uso (tutto vuoto)**
Pipeline vuota -> EmptyState "Nessuna trattativa" -> "Vai alle organizzazioni" -> vuoto -> "Importa da contatti teatri" o "Nuova organizzazione" -> Flusso C.

---

## 12. Dipendenze, assunzioni e decisioni aperte

Per frontend-dev:
1. `Drawer`: aggiungere `size="xl"` (56rem) e usare `@container` nel corpo. `Dialog`: prop `nested` con z-index dedicati (sezione 9).
2. Nuovi componenti piccoli non esistenti: `Pagination`, `RadioGroup` (o usare `role="radiogroup"` come in `ProjectSwitcher`), `Textarea` (stile di `controlStyles`), `OrganizationCombobox` (cmdk + Popover Radix, già nello stack). Nessuna nuova libreria: il drag and drop NON è previsto in Fase 1 (eventuale Fase 2: `@dnd-kit`, da approvare, mantenendo comunque il menu).
3. `Table` reale non ha `onRowActivate` né `mobile`: si usa un `<button>` nella prima cella e le colonne `hideBelow` (nessuna modifica richiesta).
4. `Topbar.primaryAction` non ha oggi un meccanismo per-pagina: le azioni primarie stanno in `PageHeader.actions`.
5. `ProjectSwitcher` e `project-context` restano invariati: i valori `le-mani | penelope | tutti` vanno passati come filtro ai componenti (con "tutti" = nessun filtro).
6. Verificare esistenza delle icone lucide elencate (`CirclePause`, `Handshake`, `CircleEllipsis`, `History`, `Megaphone`) nella versione installata; sostituti: `PauseCircle`, `Users`, `MoreHorizontal`, `Clock`, `Volume2`.

Per backend-dev (solo esigenze UI, la struttura API resta a loro): elenco fasi configurabili con `kind`; KPI aggregati per progetto (aperte, valore previsto + quante con valore, azioni scadute, confermate nel periodo); trattative con prossima azione, priorità, valore, referente principale e `reliability` dell'organizzazione;
`PATCH` fase con `note`, `lossReasonId`, `reopenToStageId`, `followUpDate` e storico fasi con utente/data/nota; paginazione + ordinamento lato server per organizzazioni; rilevamento duplicati (409 con id esistente + endpoint di ricerca per il controllo on blur); import dai contatti teatri con elenco "già presente";
attività con raggruppamento calcolabile (`dueAt`, `status`), creazione di follow-up al completamento; configurazione di motivi di perdita, categorie, giorni di follow-up; utenti assegnabili.

Decisioni aperte per il PO:
- Barra fasi non cliccabile (scelta di sicurezza): confermare o preferire il comportamento Dynamics (click sulla fase = cambio).
- Spostamento immediato per le fasi 1-9 senza nota (con Toast "Annulla"): confermare o imporre sempre il dialog.
- Fuori Fase 1 (nessuna UI): calendario repliche, bandi/call collegati, modelli email, economia di dettaglio per replica, allegati e promemoria sulle attività, import/export CSV.
- Esattamente 4 KPI nella pipeline: confermare quali (alternativa: tasso di risposta e proposte inviate, spec §12.1).
