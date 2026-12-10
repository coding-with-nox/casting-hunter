# Shell applicativo e kit componenti base — specifica per frontend-dev

Riferimenti vincolanti: `docs/ux/design-direction.md`, `docs/ux/mockup-teatrale.html`, token in `docs/ux/tokens.md`
(nomi utility Tailwind usati sotto: `bg-surface`, `text-ink`, `border-line`, `rounded-lg`, `shadow-card`, ecc.).
Stack: Tailwind 4, react-router, lucide-react, Radix (dialog, dropdown-menu, popover, tooltip, tabs), cmdk, @fontsource.
Nessun codice TSX qui: le `interface Props` sono contratti di progetto, adattabili ai tipi reali.

Indice: 1 Principi · 2 Mappa route · 3 Shell · 4 Componenti · 5 Pagine esistenti (mapping) · 6 BandiPhase3 ·
7 Pagine placeholder · 8 User flow · 9 Audit a11y · 10 Decisioni aperte e dipendenze.

---

## 1. Principi

1. Un URL per pagina. Lo stato che l'utente vorrebbe condividere o ritrovare (sotto-sezione Bandi, bando aperto) sta nell'URL.
2. Le funzioni esistenti NON cambiano: stessi hook (`useCastingCalls`, `useFilters`, `useAutoRefresh`), stessi dati, stessi handler.
   Cambiano pelle, struttura e accessibilità.
3. Niente emoji: icone `lucide-react` (`aria-hidden="true"` se decorative; il nome accessibile sta sul controllo).
4. Niente `alert()`/`confirm()`/`title=` come unico canale: Toast, ConfirmDialog, Tooltip + `aria-label`.
5. Ogni schermata prevede sempre: caricamento (Skeleton), vuoto (EmptyState), errore server (Alert con "Riprova" dove esiste un `refetch`).
6. Tema chiaro e scuro sempre via token; nessun `dark:` per i colori.

---

## 2. Mappa route (URL)

| Path | Pagina / componente | Voce nav (gruppo) | `<h1>` | Stato | Progetto? |
|---|---|---|---|---|---|
| `/` | redirect -> `/casting` | - | - | - | - |
| `/dashboard` | redirect -> `/casting` (compat. vecchio nome) | - | - | - | - |
| `/casting` | `Dashboard.tsx` (ex Dashboard) | Radar > Casting | Casting | esistente | no |
| `/casting/preferiti` | `Favorites.tsx` | Radar > Preferiti | Preferiti | esistente | no |
| `/bandi` | `BandiLayout` + indice Archivio | Radar > Bandi | Bandi | esistente | no |
| `/bandi/internazionali` | sotto-pagina di Bandi | (Bandi attivo) | Bandi internazionali | esistente | no |
| `/bandi/contatti` | sotto-pagina di Bandi | (Bandi attivo) | Contatti teatri | esistente | no |
| `/bandi/impostazioni` | sotto-pagina di Bandi (scrape, registry, parole escluse) | (Bandi attivo) | Impostazioni bandi | esistente | no |
| `/bandi?bando=<id>` | Drawer dettaglio bando aperto (search param, non route) | - | - | esistente | no |
| `/distribuzione/pipeline` | `PipelinePage` | Distribuzione > Pipeline | Pipeline | placeholder | si |
| `/distribuzione/organizzazioni` | `OrganizationsPage` | Distribuzione > Organizzazioni | Organizzazioni | placeholder | si |
| `/distribuzione/attivita` | `ActivitiesPage` | Distribuzione > Attività | Attività | placeholder | si |
| `/distribuzione/calendario` | `CalendarPage` | Distribuzione > Calendario | Calendario | placeholder | si |
| `/fonti` | `SourcesPage` | Sistema > Fonti dati | Fonti dati | placeholder | no |
| `/impostazioni` | `Settings.tsx` | Sistema > Impostazioni | Impostazioni | esistente | no |
| `*` | `NotFoundPage` | - | Pagina non trovata | nuovo | - |

Note di routing (decisione finale a frontend-dev/architect):
- `/distribuzione` senza sottopercorso -> redirect a `/distribuzione/pipeline`.
- Sotto-pagine Bandi come route annidate con `BandiLayout` (carica i dati una volta, mostra `TabNav`, `<Outlet/>`).
- Voce nav "Casting" è attiva solo su `/casting` esatto (`end`), "Preferiti" solo su `/casting/preferiti`.
- Il vecchio `tab` (state in `App.tsx`) sparisce. I badge restano: Casting = `newCount`, Preferiti = `favoriteCount`.
  Non mostrare numeri finti (il "12/4/3" del mockup è solo illustrativo): badge solo se `count > 0`.
- Produzione: serve fallback SPA (`index.html` per qualsiasi path) nel server/proxy che serve il bundle.
- `/fonti` oggi è placeholder, ma la gestione fonti esiste già (Settings: siti casting; Bandi > Impostazioni: registry bandi).
  Per non perdere funzioni, quelle sezioni restano dove sono; `/fonti` le linka (vedi 7.5).

Annuncio cambio pagina (SPA): ad ogni navigazione aggiornare `document.title` ("<h1> · CastingRadar"), spostare il focus
sul `<main id="contenuto" tabIndex={-1}>` (o sull'h1) e annunciare il titolo in una live region `role="status"` visualmente nascosta.

---

## 3. Shell

### 3.1 Struttura (desktop >= lg, sidebar espansa)

```
┌────────────────────────────────────────────────────────────────────────────┐
│▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒ striscia sipario 6px (aria-hidden) ▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒│
├──────────────┬─────────────────────────────────────────────────────────────┤
│ [C] CastingRadar │  topbar 56px (sticky)                                   │
│              │ [Le mani|Penelope|Tutti]  [🔍 Cerca…        Ctrl K] (◔ 42) (☾) [+ Azione] │
│ RADAR        ├─────────────────────────────────────────────────────────────┤
│ ◎ Casting 12 │  PageHeader: h1 "Casting"               [azioni pagina]    │
│ ☆ Preferiti 3│  descrizione/contatore                                      │
│ ▤ Bandi      │                                                             │
│              │  contenuto (scroll interno a <main>)                        │
│ DISTRIBUZIONE│                                                             │
│ ▥ Pipeline   │                                                             │
│ ⌂ Organizz.. │                                                             │
│ ☑ Attività   │                                                             │
│ ▦ Calendario │                                                             │
│              │                                                             │
│ SISTEMA      │                                                             │
│ ⛁ Fonti dati │                                                             │
│ ⚙ Impostaz.  │                                                             │
│ ─────────    │                                                             │
│ « Comprimi   │                                                             │
└──────────────┴─────────────────────────────────────────────────────────────┘
```
(Tutti i simboli dei mockup ASCII, inclusi lente, luna, stelle e frecce, sono segnaposto per icone lucide: nel prodotto non ci sono emoji. Il ProjectSwitcher compare solo nelle pagine "Progetto? = si".)
Nota di ordine: in 3.5 l'ordine DOM della topbar è Hamburger, ProjectSwitcher, SearchTrigger, RefreshTimer, ThemeToggle, azione primaria.

Radar: nel mockup il gruppo ha Casting e Bandi; aggiungo **Preferiti** subito dopo Casting perché `/casting/preferiti`
deve essere raggiungibile (richiede approvazione PO come minima estensione).

### 3.2 Sidebar rail (md - lg, o scelta utente)

```
┌────┬──────────────────────────┐
│ C  │ topbar                   │
│ ── │                          │
│ ◎¹ │  (icona + puntino/numero)│
│ ☆  │  tooltip a destra: label │
│ ▤  │                          │
│ ── │                          │
│ ▥  │                          │
│ ⌂  │                          │
│ ☑  │                          │
│ ▦  │                          │
│ ── │                          │
│ ⛁  │                          │
│ ⚙  │                          │
│ »  │                          │
└────┴──────────────────────────┘
```

### 3.3 Mobile (< md): drawer

```
┌──────────────────────────┐        ┌──────────────────────────┐
│▒▒▒▒▒▒▒ sipario ▒▒▒▒▒▒▒▒▒▒│        │▒▒▒▒ sipario ▒▒▒▒▒▒░░░░░░░░│
│ [≡] CastingRadar  (🔍)(◔)(☾)│     │ [C] CastingRadar     [✕]  │░ scrim
├──────────────────────────┤        │ RADAR                    │░
│ [Le mani|Penelope|Tutti]  │ (se pertinente: seconda riga)    │░
│ h1 Casting                │        │ ◎ Casting          12    │░
│ 24 casting   [Ordina ▾]   │        │ ☆ Preferiti         3    │░
│ [🔍 Cerca…] [Filtri (2)]  │        │ ▤ Bandi                  │░
│ ┌──────────────────────┐ │        │ DISTRIBUZIONE …          │░
│ │ card                 │ │        │ SISTEMA …                │░
│ └──────────────────────┘ │        └──────────────────────────┘
└──────────────────────────┘          drawer 288px (max 85vw)
```

### 3.4 Comportamento

| Aspetto | Specifica |
|---|---|
| Stato di default | < md: drawer chiuso; md-lg: rail; >= lg: espansa. L'utente può forzare espansa/rail >= md col pulsante in fondo alla sidebar; preferenza in `localStorage` `cr.sidebar` = `expanded|collapsed` |
| Transizione larghezza | `--duration-slow` `ease-out-soft`; con reduced-motion istantanea |
| Drawer mobile | Radix Dialog (side left, largh. `min(18rem, 85vw)`): trap focus, Esc chiude, click su scrim chiude, focus iniziale sulla voce attiva, ritorno focus all'hamburger. Si chiude alla navigazione (focus -> `main`) e al resize >= md |
| Voce attiva | `aria-current="page"`; stile: bg `accent-soft`, testo `accent-text` 600, barra sinistra 3px `accent` (non solo colore) |
| Hover/focus voce | bg `hover`; focus ring `focus` 2px offset -2px (interno, per non essere tagliato) |
| Rail | label nascosta (`sr-only`, il nome accessibile resta), Tooltip a destra (ritardo 300ms, anche su focus), badge = pallino con numero `sr-only` |
| Gruppi | `<nav aria-label="Principale">`, per gruppo un titolo `text-overline text-ink-muted` (in rail: `sr-only` + divisore) e `<ul>` con `aria-labelledby` |
| Scroll | sidebar scorre da sola se altezza insufficiente; la striscia sipario resta sopra |
| Marchio | quadrato 30px `rounded-md`, gradiente `curtain-a -> curtain-b`, lettera "C" `font-display` colore `accent-ink` (niente emoji 🎬) |

### 3.5 Topbar

Sticky in cima all'area contenuto (`z-sticky`), altezza 56px, sfondo `canvas` all'85% + `backdrop-blur`, bordo inferiore `line`.

Ordine DOM = ordine visivo (importante per tastiera): `[Hamburger <md]` -> `[ProjectSwitcher (se pertinente)]` -> `[SearchTrigger]`
-> `[RefreshTimer]` -> `[ThemeToggle]` -> `[Azione primaria della pagina (slot)]`.

| Elemento | Desktop | Mobile < md |
|---|---|---|
| Hamburger | nascosto | `IconButton` "Apri menu di navigazione" `aria-expanded`, `aria-controls` |
| ProjectSwitcher | segmented (Le mani / Penelope / Tutti), solo route Distribuzione | seconda riga a tutta larghezza sotto la topbar, variante `menu` (dropdown) se > 3 progetti o < sm |
| SearchTrigger | bottone largo (flex-1, max 28rem) "Cerca pagine e azioni…" + kbd `Ctrl K` (su Mac `⌘K`) | `IconButton` "Cerca" (nessun kbd) |
| RefreshTimer | ex `TimerButton`, sempre visibile (le pagine casting dipendono dall'auto refresh) | idem, 36px |
| ThemeToggle | IconButton + menu 3 voci | idem |
| Azione primaria | `Button variant="primary"` con icona + testo (es. "Nuova trattativa") | solo icona con `aria-label`, oppure spostata nel PageHeader |

Le pagine esistenti non hanno azione primaria globale: lo slot resta vuoto (nessun bottone finto). Anche nelle pagine placeholder
Distribuzione lo slot resta vuoto: il "Nuova trattativa" del mockup compare solo quando la funzione esisterà (niente azioni disabilitate o inesistenti).

### 3.6 Componenti dello shell

#### AppShell
Scopo: layout radice (sipario + sidebar + topbar + main), provider (tema, progetto, toast, palette), skip link, route announcer.
```ts
interface AppShellProps { children?: never } // usa <Outlet/> di react-router
```
Stati: sidebar expanded/rail/drawer; caricamento iniziale auth gestito prima (`initAuth` in `main.tsx`, invariato).
Contiene la logica oggi in `App.tsx`: `useCastingCalls()` per i badge + `useAutoRefresh(handleRefresh)` per il timer.
A11y: ordine landmark `banner`(topbar) / `navigation` / `main`; skip link come primo elemento focusabile.

#### SkipLink
"Vai al contenuto" visibile solo a focus (in alto a sinistra, `bg-surface`, bordo `focus`), target `#contenuto`.

#### Sidebar / SidebarGroup / SidebarItem
```ts
interface SidebarItemProps {
  to: string;
  label: string;
  icon: LucideIcon;
  end?: boolean;            // match esatto (Casting)
  count?: number;           // 0 / undefined => nessun badge
  countLabel?: string;      // es. "nuovi" => sr: "12 nuovi"
  collapsed: boolean;
  onNavigate?: () => void;  // chiude il drawer mobile
}
interface SidebarGroupProps { label: string; collapsed: boolean; children: ReactNode }
interface SidebarProps { collapsed: boolean; onToggleCollapsed: () => void; counts: { castingNew: number; favorites: number } }
```
Stati voce: default, hover, focus-visible, attiva, con badge, rail (tooltip). Nessuno stato disabled/loading (i badge assenti finché i dati arrivano).
Icone: Casting `Radar`, Preferiti `Star`, Bandi `FileText`, Pipeline `Columns3`, Organizzazioni `Landmark`, Attività `ListChecks`,
Calendario `CalendarDays`, Fonti dati `Database`, Impostazioni `Settings`, comprimi `PanelLeftClose`/`PanelLeftOpen`. (Verificare esistenza nella versione installata.)
Pulsante comprimi: `aria-label` "Comprimi barra laterale"/"Espandi barra laterale", `aria-expanded`.

#### MobileNavDrawer
Usa `Drawer` (4.10) con `side="left"`, titolo `sr-only` "Menu di navigazione", contiene la stessa `Sidebar` forzata espansa.

#### Topbar
```ts
interface TopbarProps {
  onOpenNav: () => void;        // solo <md
  showProjectSwitcher: boolean; // derivato dalla route
  primaryAction?: ReactNode;    // slot per pagina
}
```

#### PageHeader
```ts
interface PageHeaderProps {
  title: string;                 // unico <h1>
  description?: string;
  meta?: ReactNode;              // contatore, badge "In arrivo"
  actions?: ReactNode;           // bottoni a destra (wrap sotto su mobile)
  backTo?: { to: string; label: string };
}
```
Layout: titolo `text-h1` (`text-h1-compact` < sm), descrizione `text-body text-ink-muted`; azioni a destra >= sm, sotto il titolo < sm.

#### PageContainer
`max-w-content` centrato, gutter responsivi (tokens.md 4). `variant="wide"` senza limite (Pipeline), `variant="fill"` per pagine a
altezza piena (nessuna al momento).

#### RefreshTimer (ex TimerButton)
```ts
interface RefreshTimerProps {
  secondsLeft: number;
  totalSeconds: number;
  refreshing: boolean;
  onClick: () => void;
}
```
Props identiche a `TimerButton`. Visual: anello 32px SVG, traccia `line`, progresso `gold` (in refresh: `ink-muted`), numero `text-caption`
600 `tabular-nums` colore `gold-text` (refresh: icona `RefreshCw` che ruota). `>99` -> "99+".
Stati: default, hover (`hover`), focus-visible, refreshing (`aria-busy`, spin; reduced-motion: icona statica), disabled durante refresh (`aria-disabled`).
Tooltip: "Prossimo aggiornamento tra {n} s. Clic per aggiornare ora" / "Aggiornamento in corso…".
A11y: `aria-label` STATICO "Aggiorna le fonti ora" (non ricomposto ogni secondo, evita spam lettore); il numero è `aria-hidden`;
una live region `role="status"` separata annuncia solo "Aggiornamento in corso" e "Aggiornamento completato" (transizioni di `refreshing`).
Target >= 36px (40 su `pointer: coarse`).

#### NotificationBadge (riuso)
```ts
interface NotificationBadgeProps {
  count: number;
  max?: number;      // default 99
  label?: string;    // testo sr-only, es. "nuovi"
  size?: 'sm' | 'md';
}
```
Retro-compatibile (`count` unico obbligatorio). `count <= 0` -> `null`. Stile: pillola `gold-soft` + testo `gold-text`
(5.43 / 6.25) come nel mockup (non più oro pieno con testo nero 20px fissi). Testo `text-caption` 600, `min-w-5 h-5 px-1.5 rounded-full`.
Annuncio: `<span aria-hidden>12</span><span class="sr-only">12 nuovi</span>`.

---

## 4. Libreria componenti

Convenzioni comuni: tutti accettano `className` (merge con `cn`), `ref` forwardato e gli attributi HTML nativi dell'elemento; focus
sempre `:focus-visible` ring 2px `focus` offset 2px; target >= 36px (>= 40px su `@media (pointer: coarse)`); testo >= 12px; stati hover solo su
`@media (hover: hover)`. Cartella suggerita `frontend/src/components/ui/`.

Dipendenze nuove da approvare (oltre allo stack): **nessuna obbligatoria**. Opzionali consigliate: `@radix-ui/react-switch`, `@radix-ui/react-checkbox`,
`@radix-ui/react-toast` (se si vuole evitare un Toast custom), `clsx`/`tailwind-merge`/`class-variance-authority` per le varianti.

### 4.1 Button
Scopo: azione. Un solo elemento `<button>`; `asChild` (Radix Slot) per renderizzare un `<a>`/`<Link>` con lo stesso stile (es. "Candidati").
```ts
interface ButtonProps extends React.ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: 'primary' | 'secondary' | 'ghost' | 'subtle' | 'danger'; // default 'secondary'
  size?: 'sm' | 'md' | 'lg';          // 32 / 36 / 44px; default 'md'
  loading?: boolean;                   // spinner al posto dell'icona sx, larghezza invariata
  leadingIcon?: LucideIcon;
  trailingIcon?: LucideIcon;
  fullWidth?: boolean;
  asChild?: boolean;
}
```
| Variante | Aspetto | Uso |
|---|---|---|
| primary | bg `accent`, testo `accent-ink`, hover `accent-hover` | UNA per vista: "Candidati", "Salva", "Nuova trattativa" |
| secondary | bg `surface`, bordo `line-strong`, testo `ink` (mockup `.ghost`) | azioni comuni, "Reimposta filtri", "Scrape P1" |
| ghost | trasparente, testo `ink`, hover `hover` | azioni terziarie in toolbar |
| subtle | bg `accent-soft`, testo `accent-text` | azione secondaria enfatizzata |
| danger | bg `danger`, testo `danger-ink` | elimina (sempre dietro ConfirmDialog) |

Stati: default · hover · pressed (`accent-hover`, nessuna scala) · focus-visible (ring) · disabled (`opacity-50`, `cursor-not-allowed`,
`disabled`) · loading (`aria-busy="true"` + `aria-disabled="true"`, NON `disabled` così il focus non si perde; click ignorato; spinner `Loader2`;
etichetta invariata o "Salvataggio…" tramite prop del chiamante) · successo transitorio gestito dal chiamante con Toast (non cambiare etichetta in "✓ Salvato").
A11y: nome accessibile = testo; con solo icona usare `IconButton`. Non usare `title` come unico nome.

### 4.2 IconButton
```ts
interface IconButtonProps extends Omit<React.ButtonHTMLAttributes<HTMLButtonElement>, 'aria-label'> {
  label: string;                         // OBBLIGATORIO: aria-label + contenuto Tooltip
  icon: LucideIcon;
  variant?: 'ghost' | 'secondary' | 'primary' | 'danger'; // default 'ghost'
  size?: 'sm' | 'md' | 'lg';             // 32 / 36 / 40
  pressed?: boolean;                     // toggle => aria-pressed (es. Preferiti)
  loading?: boolean;
  tooltipSide?: 'top' | 'right' | 'bottom' | 'left';
}
```
Stati come Button; `pressed`: icona riempita (`fill-current`) + testo/icona `accent-text` o `gold-text` per la stella. Tooltip Radix su hover e focus (ritardo 400ms),
non ripetere `title`. Icona `size-4` (`sm`) / `size-5`. Il Tooltip non è l'unica informazione di stato: lo stato è in `aria-pressed`.

### 4.3 Badge e Tag
**Badge** = etichetta statica (stato, priorità, fonte). **Tag** = chip interattivo (filtro attivo rimovibile, o toggle filtro).
```ts
type Tone = 'neutral' | 'accent' | 'gold' | 'ok' | 'warn' | 'danger' | 'info';
interface BadgeProps {
  tone?: Tone;                  // default 'neutral'
  variant?: 'soft' | 'outline'; // default 'soft'
  size?: 'sm' | 'md';           // text-caption; padding 2/8px (sm) 4/10px (md)
  icon?: LucideIcon;            // sempre accompagna i toni di stato (ok/warn/danger)
  children: ReactNode;
}
interface TagProps {
  children: ReactNode;
  tone?: Tone;
  selected?: boolean;           // toggle: aria-pressed
  onToggle?: () => void;
  onRemove?: () => void;        // mostra X con aria-label "Rimuovi filtro {children}"
  disabled?: boolean;
}
```
Colori (soft): fondo `<tone>-soft`, testo `<tone>-text` (neutral: fondo `sunken`, testo `ink-muted-strong`). `outline`: bordo `line-strong`, fondo trasparente.
Forma pillola `rounded-full`. I toni di stato includono icona (check/alert/x) per non dipendere dal colore.
Stati Tag: default, hover, focus-visible, selected (fondo `accent-soft`, testo `accent-text`, icona check), disabled.

Mappature del codice esistente:
- `SourceBadge` (regione): Italy -> neutral + icona `MapPin`; Europe -> info + `Globe`; International -> gold + `Globe2`. Props invariate (`name`, `region`).
- Casting `type` (Film/TV/…): neutral. `isPaid`: ok + `Banknote` "Pagato". `isApplied`: ok + `Check` "Candidata".
- Bando `status`: 'Scaduto' -> danger + `CircleX`; 'Da rivedere' -> warn + `TriangleAlert`; altro -> ok + `CircleCheck`.
- Bando `discipline`: info. `issuerType`, pubblico/privato, `role`: neutral. Confidenza: neutral outline "Conf. 0,87".
- `userStatus`: Considerato -> ok + `Check`; Escluso -> danger + `X`; null -> neutral "Non valutato".

### 4.4 Card
```ts
interface CardProps extends React.HTMLAttributes<HTMLElement> {
  as?: 'div' | 'article' | 'section' | 'li';
  padding?: 'none' | 'sm' | 'md' | 'lg';   // 0 / 3 / 4 / 5 (unità Tailwind)
  tone?: 'default' | 'sunken' | 'dashed';  // dashed = placeholder/empty
  interactive?: boolean;                   // hover bordo `line-strong` + shadow; focus ring sul figlio-link
  selected?: boolean;                      // bordo `accent`, fondo `accent-soft` 40%
}
// parti: CardHeader, CardTitle (h3 font-display), CardContent, CardFooter (bordo superiore `line`)
```
Base: `bg-surface border border-line rounded-lg shadow-card`. Stati: default, hover (solo se `interactive`), focus-within, selected, disabled-like
("escluso": fondo `sunken`, titolo `ink-muted-strong`, NESSUNA opacity), loading (CardSkeleton), vuoto (`dashed`).
Card cliccabile: pattern "stretched link" — il titolo è `<button>`/`<Link>` con `::after` a copertura totale; link/azioni secondarie
hanno `relative z-10`. Mai `div role="button"` che contiene altri link/bottoni.

### 4.5 KpiCard
Scopo: numero chiave con etichetta (mockup `.kpi`).
```ts
interface KpiCardProps {
  label: string;
  value: string | number;
  helper?: string;                          // es. "+4 questo mese"
  tone?: 'neutral' | 'ok' | 'warn' | 'danger' | 'accent'; // colora helper e icona, NON il valore
  icon?: LucideIcon;
  loading?: boolean;                        // skeleton di label + valore
  href?: string;                            // rende la card un link (es. filtra Archivio)
}
```
Layout: Card `rounded-xl p-4`; label `text-caption text-ink-muted` (su `surface`), valore `text-kpi font-display` `tabular-nums` colore `ink`,
helper `text-caption` colore `<tone>-text`/`ok`. DOM: label, valore, helper (ordine di lettura "Archivio, 124"). Raggruppamento in
`<ul>` / `role="group"`. Griglia KPI: `grid-cols-2 md:grid-cols-4` (o `auto-fit minmax(8rem,1fr)` come mockup).
Stati: default, loading, con link (hover bordo + focus), valore assente "—" con `aria-label="non disponibile"`.

### 4.6 Input, Select, SearchField (+ Field, Checkbox, Switch)
**Field** (wrapper obbligatorio per ogni controllo di form) associa etichetta, hint ed errore:
```ts
interface FieldProps {
  label: string;                // sempre visibile (niente solo placeholder)
  htmlFor?: string;             // se omesso: id generato e iniettato nel figlio
  hint?: string;                // aria-describedby
  error?: string;               // aria-describedby + aria-invalid sul controllo, icona `CircleAlert` + testo `danger`
  required?: boolean;           // asterisco + `required`
  hideLabel?: boolean;          // etichetta sr-only (es. barre filtro compatte)
  children: ReactNode;
}
```
```ts
interface InputProps extends React.InputHTMLAttributes<HTMLInputElement> {
  invalid?: boolean;
  leadingIcon?: LucideIcon;
  trailing?: ReactNode;         // es. IconButton cancella
  inputSize?: 'sm' | 'md';      // 32 / 36px
}
interface SelectProps extends React.SelectHTMLAttributes<HTMLSelectElement> {
  invalid?: boolean;
  inputSize?: 'sm' | 'md';
  options?: { value: string; label: string; disabled?: boolean }[]; // alternativa ai children
}
interface SearchFieldProps {
  value: string;
  onChange: (v: string) => void;
  label?: string;               // default "Cerca"; usato come aria-label
  placeholder?: string;
  debounceMs?: number;          // default 0 (come oggi: filtra a ogni digitazione)
  onSubmit?: () => void;
  autoFocus?: boolean;
}
```
Input/Select: `bg-surface`, bordo `line-strong` (3:1), `rounded-md`, `text-body`, placeholder `ink-muted`. Hover: bordo `ink-muted`.
Focus: bordo `accent` + ring 2px `focus`. Invalid: bordo `danger` + icona + messaggio sotto. Disabled: `opacity-50`, fondo `sunken`.
Loading (es. salvataggio): `aria-busy`, spinner in `trailing`. `Select` = `<select>` nativo stilizzato (chevron `ChevronDown` decorativo): tastiera e
mobile nativi, nessuna libreria. SearchField = `<search>`/`role="search"` + `<input type="search">`, icona `Search`, pulsante cancella
`IconButton` "Cancella ricerca" visibile solo se `value !== ''` (il focus torna all'input). Enter -> `onSubmit`.
**Checkbox** (`checked`, `onCheckedChange`, `label`, `description?`) e **Switch** (`checked`, `onCheckedChange`, `label`, `loading?`, `disabled?`):
Switch = `<button role="switch" aria-checked>` con etichetta visibile o `aria-label` ("Sito {nome} attivo"); track off `line-strong`, on `accent`,
thumb `surface`; transizione thumb `--duration-fast` (assente con reduced-motion). Sostituisce i `Toggle` ad-hoc di Settings e Bandi.

### 4.7 Tabs
Due varianti, stesse props di stile.
```ts
interface TabsProps {                         // pannelli nella stessa pagina (Radix Tabs)
  value: string;
  onValueChange: (v: string) => void;
  items: { value: string; label: string; icon?: LucideIcon; count?: number; disabled?: boolean }[];
  variant?: 'underline' | 'segmented';        // default 'underline'
  size?: 'sm' | 'md';
  'aria-label': string;
  children: ReactNode;                        // <TabsContent value=…>
}
interface TabNavProps {                       // sotto-pagine con URL (NavLink) — es. Bandi
  items: { to: string; label: string; icon?: LucideIcon; end?: boolean }[];
  'aria-label': string;                       // "Sezioni Bandi"
  variant?: 'underline' | 'segmented';
}
```
`underline`: testo `ink-muted-strong`, attivo `ink` + barra 2px `accent` (non solo colore: anche peso 600). `segmented` (mockup `.seg`): contenitore `sunken rounded-md p-0.5`,
attivo `surface shadow-card` testo `ink` 600, inattivo `ink-muted-strong`.
`Tabs` = Radix: `role=tablist/tab/tabpanel`, frecce sx/dx, Home/End, `aria-selected`, pannelli con `tabIndex=0`; attivazione automatica.
`TabNav` NON usa ruoli tab (sono link di navigazione): `<nav aria-label>` + `<ul>` + `NavLink` con `aria-current="page"`.
Overflow orizzontale < sm: scroll con maschera di dissolvenza; la tab attiva viene portata in vista.

### 4.8 Dialog (e ConfirmDialog)
```ts
interface DialogProps {
  open: boolean;
  onOpenChange: (o: boolean) => void;
  title: string;                         // sempre presente (sr-only se si vuole nascosto)
  description?: string;
  size?: 'sm' | 'md' | 'lg';             // 24rem / 32rem / 48rem
  children: ReactNode;
  footer?: ReactNode;
  dismissible?: boolean;                 // default true (Esc + click scrim); false durante salvataggio
}
interface ConfirmDialogProps {
  open: boolean; onOpenChange: (o: boolean) => void;
  title: string; description: string;
  confirmLabel: string;                  // es. "Elimina fonte" (verbo + oggetto, non "OK")
  cancelLabel?: string;                  // default "Annulla"
  tone?: 'danger' | 'default';
  loading?: boolean;
  onConfirm: () => void | Promise<void>;
}
```
Radix Dialog (`ConfirmDialog` -> `AlertDialog` semantica: `role="alertdialog"`, focus iniziale sul pulsante Annulla). Struttura: titolo `text-h3 font-display`,
descrizione `text-body ink-muted`, footer con bottoni allineati a destra (< sm: pila, primario sopra). Stati: aperto, loading (conferma in `loading`,
chiusura inibita), errore (Alert inline nel body). Overlay `scrim`; contenuto `surface rounded-lg shadow-overlay` max-h 85dvh con scroll interno.
Focus trap, Esc, ritorno focus al trigger, scroll del body bloccato. Animazione fade + lieve slide-up (solo fade con reduced-motion).
Sostituisce: `confirm()` in Settings (elimina sito) e Bandi Impostazioni (elimina fonte).

### 4.9 Alert (inline) — supporto
```ts
interface AlertProps {
  tone: 'info' | 'warn' | 'danger' | 'ok';
  title?: string;
  children: ReactNode;
  action?: { label: string; onClick: () => void };   // "Riprova"
  onDismiss?: () => void;
}
```
Fondo `<tone>-soft`, bordo `<tone>` 1px (UI), icona lucide + testo `ink` (corpo) / titolo `<tone>-text`. `role="alert"` per danger/warn che compaiono dopo azione,
`role="status"` per info/ok. Sostituisce i box errore/avviso ad-hoc di Dashboard e BandiPhase3 (`warnings[]` = un Alert warn con `<ul>`).

### 4.10 Drawer (pannello laterale dettaglio)
Scopo: dettaglio di un elemento senza lasciare la lista (dettaglio bando) e pannelli filtri.
```ts
interface DrawerProps {
  open: boolean;
  onOpenChange: (o: boolean) => void;
  title: string;                         // h2 del drawer
  description?: string;                  // sottotitolo (es. ente)
  side?: 'right' | 'left' | 'bottom';    // default 'right'
  size?: 'sm' | 'md' | 'lg';             // 24 / 30 / 40 rem; < sm sempre a schermo intero (100dvw x 100dvh)
  headerExtra?: ReactNode;               // badge/azioni sotto il titolo
  children: ReactNode;                   // corpo scrollabile
  footer?: ReactNode;                    // sticky in basso (azioni principali)
  loading?: boolean;                     // barra di progresso sottile in cima + aria-busy (contenuto già mostrato)
  dismissible?: boolean;                 // default true
}
```
Radix Dialog con `modal`: `role="dialog" aria-modal="true"`, `aria-labelledby` titolo, `aria-describedby` descrizione, focus trap, Esc, click scrim,
ritorno focus all'elemento che l'ha aperto (la riga della lista), scroll body bloccato. Header sticky: titolo `text-h3` + `IconButton` "Chiudi" (X) sempre
raggiungibile; corpo `overflow-y-auto`; footer sticky `border-t line`. Animazione: `slide-in-right` `--duration-slow` (reduced-motion: fade).
Stati: aperto, loading (se l'elemento è già noto: contenuto mostrato + indicatore "Aggiornamento…" `role="status"`; se ignoto: Skeleton nel corpo),
errore (Alert nel corpo con "Riprova"), vuoto non applicabile. Desktop: il drawer copre la destra, la lista dietro resta visibile ma inerte.
Mobile < sm: header con freccia indietro `ArrowLeft` "Chiudi dettaglio" a sinistra.

### 4.11 Table
```ts
interface Column<T> {
  id: string;
  header: string;
  cell: (row: T) => ReactNode;
  sortable?: boolean;
  align?: 'start' | 'end' | 'center';
  width?: string;                         // es. "12rem"
  hideBelow?: 'sm' | 'md' | 'lg';         // nasconde la colonna sotto il breakpoint
  isRowHeader?: boolean;                  // prima colonna = <th scope="row">
}
type SortState = { columnId: string; direction: 'asc' | 'desc' } | null;
interface TableProps<T> {
  caption: string;                        // sr-only: descrive la tabella
  columns: Column<T>[];
  rows: T[];
  rowKey: (row: T) => string;
  sort?: SortState;
  onSortChange?: (s: SortState) => void;  // ordinamento controllato dal chiamante
  onRowActivate?: (row: T) => void;       // apre Drawer: la 1a cella contiene un <button> reale
  loading?: boolean;                      // 5 righe skeleton
  error?: { message: string; onRetry?: () => void };
  empty?: ReactNode;                      // tipicamente <EmptyState variant="inline">
  density?: 'comfortable' | 'compact';    // 48 / 40px righe
  stickyHeader?: boolean;
  mobile?: 'scroll' | 'cards';            // < md: scroll orizzontale | righe a card (dl)
}
```
Markup: `<table>` semantica con `<caption class="sr-only">`, `<th scope="col">`; colonna ordinabile = `<th aria-sort="ascending|descending|none">` che contiene un
`<button>` (icona `ArrowUp`/`ArrowDown`/`ChevronsUpDown` + testo); clic = ciclo none -> asc -> desc -> none; stato ordinamento annunciato da `aria-sort` e da una live region
"Ordinato per {colonna}, crescente". Righe: bordo inferiore `line`, hover `hover`; riga con `onRowActivate` ha il primo contenuto come `<button>` (NON `role="button"` su `tr`).
Intestazioni: `text-overline ink-muted` su `surface` (5.28/6.89). Contenitore con scroll: `role="region" aria-label="{caption}" tabIndex={0}`.
Stati: loading (righe skeleton, `aria-busy`), vuoto (`empty` dentro la tabella, `colSpan` totale), errore server (Alert in cima con Riprova), righe selezionate (non previste).

### 4.12 EmptyState
```ts
interface EmptyStateProps {
  icon: LucideIcon;                                 // 40px in cerchio `sunken`, aria-hidden
  title: string;
  description?: string;
  primaryAction?: { label: string; onClick?: () => void; to?: string };
  secondaryAction?: { label: string; onClick?: () => void; to?: string };
  variant?: 'page' | 'inline' | 'compact';          // page: py-24, h2; inline: dentro card/tabella; compact: liste piccole
  tone?: 'neutral' | 'error' | 'soon';               // soon: badge "In arrivo" sopra il titolo
  headingLevel?: 2 | 3;                              // default 2 (page) / 3
  children?: ReactNode;                              // es. elenco "cosa potrai fare"
}
```
Stile: titolo `font-display text-h3`/`text-h2`, descrizione `ink-muted` max 40ch centrata, bordo `dashed line-strong` solo se `inline` dentro pagina; sfondo `surface`.
`role="status"` solo quando compare dopo un'azione (filtri senza risultati), altrimenti statico. Testi per ogni contesto: sezione 5 e 7.

### 4.13 Skeleton (+ Spinner)
```ts
interface SkeletonProps {
  shape?: 'text' | 'rect' | 'circle';
  lines?: number;               // shape text
  width?: string; height?: string;
  className?: string;
}
// preset: CastingCardSkeleton, BandoListItemSkeleton, KpiSkeleton, TableRowSkeleton, DetailSkeleton
interface SpinnerProps { size?: 'sm' | 'md' | 'lg'; label?: string } // label sr-only, default "Caricamento"
```
Fondo `sunken`, shimmer `--duration-slow*4` lineare (reduced-motion: statico). Skeleton `aria-hidden="true"`; il contenitore della regione ha `aria-busy="true"`
e UN solo `<span class="sr-only" role="status">Caricamento…</span>`. Preset con le stesse dimensioni del contenuto reale (no layout shift). Spinner = `Loader2` che ruota
(reduced-motion: statico + testo).

### 4.14 Toast
Provider unico nello shell (viewport `aria-label="Notifiche"`, scorciatoia F8 per portarci il focus).
```ts
interface ToastOptions {
  tone?: 'info' | 'ok' | 'warn' | 'danger';   // default 'info'
  title: string;
  description?: string;
  action?: { label: string; onClick: () => void };   // es. "Annulla"
  durationMs?: number;                         // default 5000; danger: persistente (0) fino a chiusura
}
// API: const { toast, dismiss } = useToast();
```
Aspetto: `surface rounded-lg shadow-pop`, bordo sinistro 4px `<tone>`, icona lucide + testo `ink` (titolo 600), `IconButton` "Chiudi notifica". Posizione: >= md in basso a destra,
< md in basso a tutta larghezza sopra l'area di sistema (`env(safe-area-inset-bottom)`). Max 3 visibili (le altre in coda). Pausa del timer su hover e su focus-within.
A11y: `ok/info` -> `role="status"` `aria-live="polite"`; `warn/danger` -> `role="alert"` `aria-live="assertive"`. Il toast non contiene l'unica via per completare un compito. Animazione: slide + fade (reduced-motion: solo fade).
Usi: "Salvato", "Link copiato" (sostituisce il ✓ temporaneo sul bottone), errori ex `alert()`, "Fonte eliminata" con azione "Annulla" se il backend lo supporta (altrimenti solo conferma).

### 4.15 CommandPalette
Scopo: navigare e lanciare azioni da tastiera. `cmdk` dentro Radix Dialog.
```ts
interface CommandItemDef {
  id: string;
  label: string;
  keywords?: string[];
  icon?: LucideIcon;
  group: 'Navigazione' | 'Azioni' | 'Progetto' | 'Tema';
  shortcut?: string;                  // solo visuale, es. "G C"
  perform: () => void;
  disabled?: boolean;
}
interface CommandPaletteProps {
  open: boolean;
  onOpenChange: (o: boolean) => void;
  items: CommandItemDef[];
  placeholder?: string;               // default "Cerca pagine e azioni…"
}
```
Apertura: `Ctrl+K` / `⌘K` globale (anche con focus in un input; `preventDefault`), clic su SearchTrigger. Esc chiude, focus torna al trigger.
Fase 1 (nessuna nuova API): gruppo **Navigazione** (le 9 pagine + sotto-sezioni Bandi), **Azioni** ("Aggiorna fonti ora" = `triggerNow`), **Progetto** (Le mani / Penelope / Tutti),
**Tema** (Chiaro / Scuro / Sistema). Fase 2 (futuro): risultati da dati (bandi, contatti, organizzazioni) e placeholder "Cerca teatri, bandi, contatti" come nel mockup:
oggi i dati Bandi vivono solo in `BandiLayout`, non sono globali, quindi NON promettere ricerca dati in fase 1.
Layout: Dialog centrato in alto (`top-[12vh]`), larghezza `max-w-xl`, input in cima con `Search`, lista gruppi scrollabile max 60dvh, footer con suggerimenti tasti (↑↓ naviga, ↵ apri, Esc chiudi).
Stati: vuoto query = tutto raggruppato; nessun risultato = "Nessun risultato per “{q}”" (live region); elemento disabilitato `aria-disabled`.
A11y: `cmdk` fornisce `role="combobox"` + `listbox` + `option`, `aria-activedescendant`; Dialog titolo `sr-only` "Palette comandi"; la voce evidenziata ha fondo `accent-soft` + testo `accent-text` + icona `CornerDownLeft`.

### 4.16 ThemeToggle
```ts
type ThemePreference = 'light' | 'dark' | 'system';
interface ThemeToggleProps { value: ThemePreference; onChange: (v: ThemePreference) => void }
```
`IconButton` (icona `Sun` se risolto chiaro, `Moon` se scuro) che apre un DropdownMenu Radix con tre `RadioItem`: Chiaro (`Sun`), Scuro (`Moon`), Sistema (`Monitor`), la selezione con `Check`.
`aria-label` "Tema: {Chiaro|Scuro|Sistema}" (nome aggiornato), menu con `aria-label` "Scegli tema". Scelta immediata (nessun salvataggio esplicito), persistita in `cr.theme`.
Tre stati invece del toggle a due: `Sistema` è il default e rispetta l'OS. Tastiera: Enter/Space apre, frecce, Esc. Transizione colore del tema: nessuna (evita flash misto); reduced-motion irrilevante.

### 4.17 ProjectSwitcher
Scopo: filtra le pagine Distribuzione per progetto teatrale (valori: "Le mani", "Penelope", "Tutti"). NON naviga: filtra il contesto.
```ts
interface Project { id: string; name: string }  // id: 'le-mani' | 'penelope' | 'tutti'
interface ProjectSwitcherProps {
  projects: Project[];
  value: string;
  onChange: (id: string) => void;
  variant?: 'segmented' | 'menu';   // auto: segmented >= md con <= 4 progetti, altrimenti menu
}
```
Segmented (mockup `.seg`): `role="radiogroup" aria-label="Progetto"`, ogni opzione `role="radio" aria-checked`, roving tabindex, frecce sx/dx (e su/giù) cambiano e selezionano,
Home/End. Selezionato: `surface shadow-card ink 600`; non selezionato: `ink-muted-strong` su `sunken` (5.62). Variante `menu`: bottone con nome progetto + `ChevronDown`, DropdownMenu con RadioItem.
Persistenza: `localStorage` `cr.project` (+ opzionale `?progetto=` per link condivisibili). Visibile solo nelle route Distribuzione; nelle altre assente (non disabilitato).
Il valore corrente è anche riportato nel titolo pagina ("Pipeline · Le mani", come mockup). Cambio progetto -> annuncio `role="status"` "Progetto: Penelope".

### 4.18 DeadlineBadge (condiviso Casting e Bandi)
Scopo: mostrare una scadenza con urgenza, senza affidarsi al solo colore. Sostituisce `getDeadlineTone` (Bandi) e il blocco scadenza di `CastingCard`.
```ts
type DeadlineUrgency = 'none' | 'expired' | 'soon' | 'ok';
interface DeadlineBadgeProps {
  deadline: string | null;          // ISO; null o data non valida => 'none'
  size?: 'md' | 'lg';               // md: card/lista; lg: dettaglio drawer
  showLabel?: boolean;              // mostra l'overline "Scadenza"/"Scaduto" (default true)
  soonThresholdDays?: number;       // default 10 (soglia attuale di BandiPhase3)
}
```
Regole (logica pura in `lib/bandi-format.ts`, riuso anche per Casting): `deadline` assente/non valida -> `none`; data < oggi (a mezzanotte) -> `expired`; entro 10 giorni -> `soon`; oltre -> `ok`.
| Urgenza | Fondo / bordo / testo | Icona | Testo |
|---|---|---|---|
| none | `sunken` / `line` / `ink-muted-strong` | `CalendarOff` | "Non indicata" |
| expired | `danger-soft` / `danger` / `danger` | `CalendarX` | overline "Scaduto" + data |
| soon | `warn-soft` / `warn` / `warn-text` | `Clock` | overline "In scadenza" + data |
| ok | `gold-soft` / `gold` / `gold-text` | `CalendarClock` | overline "Scadenza" + data |
Data formattata `it-IT` (`toLocaleDateString`); testo alternativo sr: "Scadenza 12 gennaio 2027, tra 5 giorni" / "Scaduto il …". Casting usa data estesa (giorno mese anno), Bandi `dd/mm/yyyy` come oggi.

---

## 5. Mappatura pagine esistenti (senza cambiare le funzioni)

### 5.1 App.tsx
- Stato `tab` + `TABS` -> router (sezione 2). I 4 `<button>` di navigazione -> `Sidebar`. Header (logo emoji, `TimerButton`) -> sidebar (marchio) + topbar.
- Restano in `AppShell`: `useCastingCalls()` (conteggi), `handleRefresh`, `useAutoRefresh`. `newCount`/`favoriteCount` -> `counts` della Sidebar. `badges.bandi` = 0 -> nessun badge.
- `h-screen overflow-hidden` -> layout `100dvh` con `<main>` scrollabile; niente colori esadecimali.

### 5.2 Dashboard.tsx -> `/casting`
| Oggi | Nuovo |
|---|---|
| `aside` filtri 208px a sinistra | `FilterPanel` in **barra filtri** sopra la griglia (>= md) o dentro **Drawer** "Filtri" (< md, bottone "Filtri (n)") |
| Barra contatore + select "Ordina:" | `PageHeader` (h1 "Casting", `meta`: contatore "24 casting"/"3 nascosti") + `Select` etichettato "Ordina per" (label `hideLabel` solo < sm) |
| Griglia `grid-cols-1 sm:2 lg:3 xl:4` | `repeat(auto-fill, minmax(17rem, 1fr))` (con sidebar espansa le colonne si adattano), gap 3/4 |
| 8 div `animate-pulse` | `CastingCardSkeleton` x 8, contenitore `aria-busy` + `sr-only` "Caricamento casting…" |
| Errore: box rosso | `Alert tone="danger"` con titolo "Non riesco a caricare i casting" + testo `error` + azione "Riprova" (se `refetch` disponibile da `useCastingCalls`) |
| Vuoto: 🎭 + testo | `EmptyState` (icona `Clapperboard` o `SearchX`); copy sotto |
| `calls.filter(c => !c.isFavorite)` | invariato (i preferiti stanno solo in `/casting/preferiti`) |
| `sortCalls` + opzioni `SORT_OPTIONS` | invariati, `Select` con le stesse 4 opzioni |

Barra filtri desktop (>= md):
```
Casting                                                     [Ordina per: Più recenti ▾]
24 casting · aggiornati 2 min fa
┌───────────────────────────────────────────────────────────────────────────────────┐
│ [🔍 Parole chiave…        ] [Tipo ▾ 2] [Zona ▾] [◻ Nascosti]  [Reimposta filtri] │
│ Filtri attivi: (Film ✕) (Teatro ✕) (Italia ✕)                                     │
└───────────────────────────────────────────────────────────────────────────────────┘
```
`FilterPanel`: **props invariate** (`keywords`, `selectedTypes`, `selectedRegions`, `showHidden`, `on…`, `onReset`). Aggiungere prop opzionale
`layout?: 'bar' | 'stack'` (`bar` >= md, `stack` dentro il Drawer < md). Controlli: `SearchField` (parole chiave), "Tipo" e "Zona" come popover multiselezione
(Radix Popover + Checkbox: 7 tipi, 3 regioni) con conteggio nel trigger ("Tipo · 2"), "Nascosti" = `Tag` toggle (`aria-pressed`, icona `EyeOff`, etichetta "Nascosti" / "Mostra nascosti" come oggi),
"Reimposta filtri" = `Button ghost` visibile solo se c'è un filtro attivo (come oggi). I filtri attivi compaiono come `Tag` rimovibili (`onRemove` -> `onToggleType`/`onToggleRegion`).
Region label: "Italia / Europa / Internazionale" senza emoji bandiera (icona `MapPin`/`Globe` nei Tag).

Mobile (< md):
```
Casting                      [≡ Ordina]
24 casting
[🔍 Parole chiave…        ] [Filtri (2)]
(Film ✕) (Teatro ✕)
┌ card ──────────────────────┐
```
"Filtri (n)" apre `Drawer side="bottom"` (altezza 85dvh) con `FilterPanel layout="stack"`, footer "Mostra N risultati" (chiude) + "Reimposta".

Copy stati vuoti: 
- Nessun casting: titolo "Nessun casting trovato", testo "Aggiorna le fonti o cambia i filtri.", azioni "Aggiorna ora" (`triggerNow`) e, se ci sono filtri, "Reimposta filtri".
- Nascosti vuoto: titolo "Nessun casting nascosto", testo "I casting che scarti compaiono qui."

### 5.3 CastingCard.tsx (props INVARIATE)
Card `as="article"`, `p-4`, `gap-3`. Struttura:
```
┌──────────────────────────────────────────┐
│ Titolo del casting (h3, font-display)   (☆)(⊘) │  <- IconButton Preferiti (pressed) + Scarta
│ [Fonte] [Tipo] [€ Pagato] [✓ Candidata]        │  <- Badge
│ ┌ Scadenza ─────────────┐                      │  <- DeadlineBadge (icona + testo)
│ │ 14 gennaio 2027       │                      │
│ └───────────────────────┘                      │
│ ⌖ Roma                                         │  <- MapPin
│ descrizione 2 righe (line-clamp-2)             │
│ ───────────────────────────────────────────── │
│ [Candidati →............] (🔗) (✓ / ✕)         │  <- Button primary asChild <a>, IconButton copia, IconButton candidatura
└──────────────────────────────────────────┘
```
- `title` = `h3` `text-body` 600 (o `text-h3` ridotto) `ink`; i controlli azione hanno `IconButton` con `label`: "Aggiungi ai preferiti"/"Rimuovi dai preferiti" (`pressed={isFavorite}`, icona `Star` riempita, colore `gold-text` quando attiva), "Scarta casting" (`EyeOff`), "Copia link" (`Link2`->`Check`, Toast "Link copiato"), "Conferma candidatura" (`Check`) / "Annulla candidatura" (`X`). Rimuovere hack `text-[0px]` + carattere "★".
- Link "Candidati" = `Button variant="primary" asChild` su `<a target="_blank" rel="noopener noreferrer">`; aggiungere sr-only " (si apre in una nuova scheda)" e icona `ExternalLink`.
- Bordo card: default `line`; candidata: bordo `ok` (con badge "Candidata": non solo colore); hover `line-strong`.
- Scadenza: `DeadlineBadge` (4.18). Data `toLocaleDateString('it-IT', …)` come oggi. "Non indicata" in `ink-muted-strong`.
- Emoji 💰📍⏰🔗 -> `Banknote`, `MapPin`, `Link2`; blocco morto `{false && …}` va rimosso.
- Stati: default, hover, focus-within, applicata, scaduta (testo "Scaduto" + icona `CalendarX`), copiato (Toast), skeleton (`CastingCardSkeleton`: stesse dimensioni).

### 5.4 Favorites.tsx -> `/casting/preferiti`
`PageHeader` h1 "Preferiti", `meta` "{n} casting nei preferiti" (come oggi). Stessa griglia e stesse props `CastingCard`.
Loading: griglia di `CastingCardSkeleton` (oggi solo testo "Caricamento..."). Vuoto: `EmptyState` icona `Star`, titolo "Nessun preferito ancora",
testo "Tocca la stella su un casting per salvarlo qui.", azione "Vai ai casting" (`/casting`).

### 5.5 Settings.tsx -> `/impostazioni`
Funzioni invariate. Cambiamenti:
- Layout: `grid-cols-2` inline-style -> `grid-cols-1 lg:grid-cols-2 gap-5`, ogni blocco = `Card` con `CardTitle` (h2 `text-h3`, NON più `h3 uppercase 12px`), `PageContainer` `max-w-content`.
- Sezioni: "Il tuo profilo", "Aggiornamento automatico", "Siti integrati", "Siti personalizzati" (+ "Aggiungi un sito"). Ogni `section` con `aria-labelledby`.
- Campi: `Field` + `Select`/`Input` con etichetta associata (`htmlFor`) — oggi `label` non è collegata. Hint Telegram in `hint`. Intervallo: `Input type="number" min=10 max=3600` + suffisso "secondi (min 10)".
- Feedback salvataggio: bottone resta "Salva"; durante `saving` -> `loading`; a fine -> `toast({tone:'ok', title:'Profilo salvato'})` (rimuove `saved` + `setTimeout` testuale "✓ Salvato"; la funzione resta). Idem "Applica" intervallo ("Intervallo aggiornato").
- `Toggle` interno -> `Switch` con `aria-label` "Sito {name} attivo", `loading` = `togglingSource === name`.
- Pulsanti modifica/elimina `✎`/`🗑` -> `IconButton` ("Modifica {name}", "Elimina {name}") con icone `Pencil`/`Trash2`; elimina apre `ConfirmDialog` (titolo "Eliminare il sito “{name}”?", conferma "Elimina sito", tono danger) al posto di `confirm()`.
- `alert(e.message)` -> `toast({tone:'danger', title:'Operazione non riuscita', description: message})`; `addError` -> `Field error` sotto il form.
- Badge "✓ Integrato" -> `Badge tone="ok" icon={Check}`; "⚠ Generico" -> `Badge tone="warn" icon={TriangleAlert}`. Zona: opzioni "Italia / Europa / Internazionale" (senza emoji).
- Pannello modifica inline (espansione sotto la riga): resta inline, `IconButton` ha `aria-expanded`/`aria-controls`.
- Caricamento (`!profile`): skeleton delle due colonne. **Errore mancante oggi**: se `getProfile()` fallisce resta "Caricamento..." per sempre -> aggiungere `Alert danger` "Non riesco a caricare il profilo" con "Riprova".
- Vuoti: "Nessun sito integrato trovato. Aggiorna per la prima volta per popolare la lista." -> `EmptyState compact`; "Nessun sito personalizzato aggiunto." -> `EmptyState compact` con hint al form sotto.
- Testo "Il timer è visibile in alto a destra…" resta, aggiornato: "Il timer è nella barra in alto: clicca l'icona per aggiornare subito."

```
Impostazioni
┌ Il tuo profilo ───────────┐ ┌ Siti integrati ───────────────────────┐
│ Genere  [Donna        ▾]  │ │ Hanno uno scraper dedicato…          │
│ Età scenica [30]          │ │ ▸ Casting Italia  (✓ Integrato) (✎) (●━) │
│ Telegram Chat ID [      ] │ │ ▸ …                                  │
│ [Salva]                   │ └───────────────────────────────────────┘
└───────────────────────────┘ ┌ Siti personalizzati ──────────────────┐
┌ Aggiornamento automatico ─┐ │ …  + Aggiungi un sito  [Nome][URL][Zona] [Aggiungi sito] │
│ [ 60 ] secondi (min 10)   │ └───────────────────────────────────────┘
│ [Applica]                 │
└───────────────────────────┘                                   (1 colonna < lg)
```

### 5.6 Componenti condivisi
- `SourceBadge`: vedi 4.3 (stesse props, nuova resa).
- `NotificationBadge`, `TimerButton`: vedi 3.6 (`TimerButton` -> `RefreshTimer`, props invariate).
- `FilterPanel`: vedi 5.2. `CastingCard`: vedi 5.3.

### 5.7 Codice morto
`pages/Bandi.tsx` non è importato da nessuna route: **non migrare**. Rimuoverlo dopo conferma di frontend-dev (nessuna specifica UX).

---

## 6. BandiPhase3 -> `/bandi/*` (1079 righe: scomposizione)

### 6.1 Scomposizione proposta (nessuna funzione cambia: stessi handler e API `castingApi`)

```
pages/bandi/
  BandiLayout.tsx            carica i dati (load), warnings, TabNav, <Outlet context>, Drawer dettaglio
  BandiArchivePage.tsx       /bandi             (ex tab 'dashboard')
  BandiInternationalPage.tsx /bandi/internazionali
  BandiContactsPage.tsx      /bandi/contatti
  BandiSettingsPage.tsx      /bandi/impostazioni
hooks/
  useBandiData.ts            bandi, sources, exclusions, contacts, regioni, loading, warnings, load()  (righe 56-136)
  useBandiFilters.ts         stato filtri, reset, opzioni derivate, filteredBandi (righe 72-82, 139-177)
  useBandoDetail.ts          selectedBandoId <-> ?bando=, fetch dettaglio con fallback, handleSetUserStatus (62-65, 191-209, 228-242)
  useBandiScrape.ts          handleScrape, scrapeResult, scrapeScope (67-69, 211-226)
  useBandoSources.ts         edit/save/delete/toggle/create curata (84-93, 244-278)
  useTeatroContacts.ts       contatti, scrape, edit (95-103, 280-307)
  useKeywordExclusions.ts    (105-108, 309-328)
lib/bandi-format.ts          formatDate, getPreview, getDeadlineUrgency, statusTone (righe 10-51: logica pura, testabile)
components/bandi/
  BandiKpis.tsx              4 KpiCard (Archivio, Visibili, Considerati, Esclusi)
  ScrapeResultSummary.tsx    riepilogo scrape (Ambito, Trovati, Artistici, Nuovi) — oggi duplicato in due tab
  BandiFilterBar.tsx         ricerca + chip rapidi + sort + bottone "Filtri (n)" + Tag attivi
  BandiFilterDrawer.tsx      select Fonte/Tipo ente/Disciplina/Stato/Considerazione (+ Confidenza opzionale)
  BandiList.tsx              lista + stato vuoto/caricamento/errore
  BandoListItem.tsx          riga bando (usata in Archivio E Internazionali: oggi codice duplicato)
  BandoDetailDrawer.tsx      dettaglio in Drawer
  BandoStatusActions.tsx     bottoni Considera / Escludi (toggle)
  DeadlineBadge.tsx          scadenza con urgenza (icona + testo + tono)
  ContactCard.tsx, ContactEditForm.tsx
  ScrapeControls.tsx         3 bottoni P1/P2/P3
  CuratedSourceForm.tsx      aggiungi fonte curata
  SourceRegistryList.tsx, SourceRow.tsx, SourceEditForm.tsx
  KeywordExclusions.tsx      input + lista chip rimovibili
```
Stato condiviso tra sotto-route: `BandiLayout` espone `useBandiData()` e `useBandoDetail()` via Outlet context o provider (`BandiDataContext`), così
il cambio di sotto-sezione NON ricarica (oggi i 5 fetch partono una sola volta al mount: comportamento da preservare). `load()` richiamato dopo scrape/azioni come oggi.
Stato filtri di Archivio: nell'URL (`?q=…&fonte=…&stato=…`) è opzionale; minimo obbligatorio: il filtro sopravvive al cambio sotto-sezione (resta nel layout/hook).
Ogni componente fa una cosa sola e riceve dati/handler via props.

### 6.2 Layout e navigazione

```
Bandi                                                         [Scrape…]?  (no: scrape resta in /bandi/impostazioni)
Archivio · Internazionali · Contatti · Impostazioni            <- TabNav (underline), aria-label "Sezioni Bandi"
────────────────────────────────────────────────────────────
[Alert warn: warnings[] elenco]  (se presenti)
```
Loading iniziale: oggi `if (loading) return "Caricamento bandi..."` che nasconde anche i tab. Nuovo: TabNav sempre visibile + Skeleton nella sezione (KpiSkeleton x4 + 5 `BandoListItemSkeleton`).
Titoli di sezione: "Archivio" `/bandi` (h1 "Bandi", h2 "Archivio bandi"), "Internazionali" (emoji 🌍 -> icona `Globe` nel tab).

### 6.3 Archivio (`/bandi`)

```
KPI:  [Archivio 124] [Visibili 38] [Considerati 6] [Esclusi 11]
(ScrapeResultSummary se esiste scrapeResult: Ambito P1 · Trovati 40 · Artistici 18 · Nuovi 5)

┌ Barra filtri ──────────────────────────────────────────────────────────────┐
│ [🔍 Titolo, ente, ruolo…      ] (☑ Solo attoriali) (☐ Solo pubblici)        │
│ [Ordina: Più recenti ▾]  [⚙ Filtri (2)]  [Reimposta filtri]                │
│ Attivi: (Fonte: Siae ✕) (Stato: Da rivedere ✕)                              │
└────────────────────────────────────────────────────────────────────────────┘
38 risultati
┌ BandoListItem ─────────────────────────────────────────────────────────────┐
│ Titolo del bando (button, h3)  [↗ Pagina] [↓ PDF]            ┌ Scadenza ──┐ │
│ Ente — Fonte                                                  │ ⏱ 12/01/27 │ │
│ anteprima 170 caratteri…                                      └────────────┘ │
│ (✓ Aperto) (Teatro) (Conf. 0,87) (✓ Considerato)                            │
└────────────────────────────────────────────────────────────────────────────┘
```
Mobile: barra filtri = ricerca + "Filtri (n)"; chip "Solo attoriali/pubblici" dentro il Drawer; ordina nel Drawer; lista a una colonna; scadenza sotto il titolo (non a destra).

**Filtri -> barra + Drawer.** In barra (alta frequenza): ricerca (`search`), "Solo attoriali" (default ON, come oggi), "Solo pubblici", Ordina, "Reimposta filtri".
Nel `BandiFilterDrawer` (side `right`, size `sm`; < sm bottom sheet): Fonte, Tipo ente, Disciplina, Stato, Considerazione (tutti `Select` con "Tutte/Tutti" come primo valore, opzioni derivate come oggi),
footer: "Applica" non serve (filtri live), quindi footer = "Reimposta" + "Mostra {n} risultati" (chiude). Badge "Filtri (n)" conta i filtri diversi dal default
(`onlyActorial=true` è il default => non conta). La funzione `confidenceFilter` oggi non ha UI: è opzionale mostrarla come `Select` "Confidenza (Alta ≥0,85 / Media / Bassa)" nel Drawer.
Tag rimovibili sotto la barra per ogni filtro attivo (rimozione = ritorno al valore "tutti").
"Reimposta filtri" = stessa logica di oggi (riga 467: ricerca, fonte, tipo, disciplina, stato, sort 'recent', confidenza, pubblici, considerazione 'all', attoriali true).

**BandoListItem** (usato anche in Internazionali, con prop `showInternationalBadge`):
```ts
interface BandoListItemProps {
  bando: Bando;
  selected: boolean;
  onOpen: (id: string) => void;
  showInternationalBadge?: boolean;   // icona Globe + "Int'l" accanto al titolo (tab Internazionali)
  showConfidence?: boolean;           // true in Archivio, false in Internazionali (come oggi)
}
```
Markup: `<li><article>`; titolo = `<button>` (stretched link) -> `onOpen(id)`, `aria-haspopup="dialog"`; `[↗ Pagina]` e `[↓ PDF]` = link reali (`relative z-10`, `target=_blank`, nome accessibile
"Apri pagina web del bando {titolo} (nuova scheda)" / "Scarica PDF o candidatura {titolo}"). Elimina il `div role="button"` con link annidati e il `onKeyDown` Space senza `preventDefault`.
Stati: default, hover (bordo `line-strong`), focus-visible, selected (bordo `accent`, fondo `accent-soft` 40%), Considerato (bordo `ok`, badge "Considerato"), **Escluso** (fondo `sunken`, titolo `ink-muted-strong`, badge "Escluso"; NIENTE `opacity-50` come oggi), loading (`BandoListItemSkeleton`).
Regola esistente da mantenere: con "selezionato fuori dai filtri" la selezione si azzera (righe 179-189): con il Drawer significa chiudere il drawer; **vedi decisione aperta 10.4**.

### 6.4 Dettaglio bando: Drawer al posto del popup

Oggi: `div fixed inset-0 z-50` con `role="dialog"` senza focus trap, Esc, `aria-labelledby`; apre cliccando una riga (`selectedBandoId`).
Nuovo: `BandoDetailDrawer` (Drawer `side="right"` `size="lg"` (40rem), < sm schermo intero). Stato apertura = `?bando=<id>` nell'URL (indietro del browser chiude il drawer; link condivisibile).
```ts
interface BandoDetailDrawerProps {
  bando: Bando | null;           // selectedBando (fallback dalla lista, poi dettaglio completo)
  loading: boolean;              // detailLoading
  open: boolean;
  onClose: () => void;           // closeDetail
  onSetUserStatus: (id: string, status: 'Considerato' | 'Escluso' | null) => void;
}
```
```
┌ Dettaglio bando ───────────────────────── [✕] ┐   (header sticky)
│ Titolo del bando (h2 font-display)             │
│ Ente emittente                                 │
│ (✓ Aperto) (Non valutato) (Teatro) (Pubblico)  │
│ ━━━━ barra sottile "Aggiornamento…" se loading │
├────────────────────────────────────────────────┤
│ [ Considera ✓ ]  [ Escludi ✕ ]   (toggle, 2 colonne)  │
│ ┌ Scadenza ──────────────────────────────┐     │
│ │ ⏱ 12 gennaio 2027   (In scadenza)      │     │
│ │ Pubblicato il 03/12/2026               │     │
│ └────────────────────────────────────────┘     │
│ Fonte        Siae          Luogo   Non indicato│  (dl, 2 colonne >= md)
│ Tipo ente    Fondazione    Confidenza 0,87     │
│ Ruolo        …                                  │
│ Descrizione                                     │
│ testo completo (whitespace-pre-wrap, text-body-lg)│
├────────────────────────────────────────────────┤
│ [↗ Pagina web]  [↓ PDF / Candidatura]          │  (footer sticky, primary = Pagina web)
└────────────────────────────────────────────────┘
```
- `BandoStatusActions`: due `Button variant="secondary"` con `aria-pressed` (stato attivo: Considera -> fondo `ok-soft` + bordo `ok` + testo `ok` + icona `Check`; Escludi -> fondo `danger-soft` + bordo `danger` + testo `danger` + icona `X`). Etichette invariate "Considera"/"Escludi". Clic su attivo = rimuove (`null`) come oggi.
- Scadenza: `DeadlineBadge` esteso (`size="lg"`) con tono dall'urgenza.
- Stato `userStatus` mostrato anche come Badge accanto ai tag (come oggi, incluso "Non valutato").
- "Pagina web" (`sourceUrl`) e "PDF / Candidatura" (`applicationUrl`, solo se presente): `Button asChild` su `<a target=_blank rel=noreferrer>` con `ExternalLink`/`Download`.
- Errore di `setBandoUserStatus`: Toast danger (oggi finiva in `warnings`; resta anche nel banner warn).
- Focus: all'apertura sul titolo/header del drawer; alla chiusura torna sulla riga (`BandoListItem` titolo-button) che l'ha aperto.

### 6.5 Internazionali (`/bandi/internazionali`)
KPI: Bandi internazionali, Considerati, Fonti attive (3 `KpiCard`). Nota lingua: `Alert tone="info"` "I bandi internazionali sono pubblicati in lingua originale (inglese, francese, ecc.)." (senza emoji 🌍).
Lista = `BandoListItem` con `showInternationalBadge` (ordinamento per `publishedAt ?? createdAt` come oggi). Vuoto: `EmptyState` icona `Globe`, "Nessun bando internazionale",
testo "Aggiungi una fonte internazionale in Bandi > Impostazioni (spunta “Fonte internazionale”), poi esegui lo scrape.", azione "Vai alle impostazioni bandi" (`/bandi/impostazioni`).
Testo originale "Impostazioni → P3 (checkbox Internazionale)" aggiornato alla nuova denominazione.

### 6.6 Contatti (`/bandi/contatti`)
Toolbar (Card): titolo "Contatti teatri" (h2) + descrizione, `Select` Regione ("Tutte le regioni"), `Button secondary` "Scrape contatti" (`loading` + `scrapingContacts`). Esito scrape: riga di 3 numeri come `KpiCard` compatti o `dl` (Teatri scrape, Con email `ok`, Con errori `danger`).
KPI: Totale, Con email, Con telefono, Con indirizzo (4 `KpiCard`, tono neutral; non si colorano i valori).
Griglia `ContactCard`: `grid-cols-1 md:grid-cols-2 xl:grid-cols-3`. `ContactCard`: nome (h3), regione (`Badge neutral`), link sito (`IconButton`/link "Apri sito di {nome}"), `IconButton` "Modifica {nome}" (`Pencil`); righe `Mail`/`Phone`/`MapPin` con link `mailto:`/`tel:` (testo `info`/`ok` -> usare `accent-text` per link con sottolineatura), "Email non trovata"/"Telefono non trovato" in `ink-muted-strong`, data ultimo aggiornamento `text-caption`.
`ContactEditForm` inline: 5 `Field` etichettati (Sito web, Email, Telefono, Indirizzo, Note — oggi solo placeholder), bottoni "Salva" (primary sm, `loading`) e "Annulla" (ghost). Il filtro regione si applica come oggi (`c.regione === contattiRegione`).
Vuoto: "Nessun contatto disponibile" + "Usa “Scrape contatti” per estrarre i dati dai siti dei teatri." con azione "Scrape contatti". Nota: con filtro regione senza risultati, testo "Nessun contatto per questa regione" (oggi la griglia resta vuota senza messaggio).

### 6.7 Impostazioni bandi (`/bandi/impostazioni`)
Sezioni (Card): **Esegui scrape** (`ScrapeControls`: 3 `Button secondary`: "Scrape P1 · Fonti nazionali", "P2 · Teatri e fondazioni", "P3 · Curate (n)" — P3 disabilitato se `curatedSources.length === 0`, con testo `aria-describedby` "Nessuna fonte curata"; tutti i bottoni `loading` solo quello in corso; durante lo scrape gli altri `disabled`) + `ScrapeResultSummary`;
**Registry fonti** (`CuratedSourceForm`: Nome ente, URL, checkbox "Fonte internazionale", Button "Registra"; `SourceRegistryList` con `Select` regione e righe `SourceRow`);
**Parole chiave escluse** (`KeywordExclusions`).
`SourceRow`: nome, categoria, `Badge` regione, `Switch` attivo (aria-label "Fonte {nome} attiva"), `IconButton` Modifica/Elimina (Elimina -> `ConfirmDialog`), blocco ultimo run (dl: Run, Trovati, Artistici, Nuovi, errore con `Alert`-line `danger` + icona), URL base `break-all`. Bordo riga: errore -> `danger`, run riuscito -> `ok` (accompagnato da icona/testo "Ultimo run ok"). `SourceEditForm`: `Field` "URL base", "Regione".
Parole escluse: `Input` con label visibile "Nuova parola da escludere" + Enter per aggiungere (come oggi) + Button "Aggiungi"; elenco = `Tag tone="danger"` con `onRemove` ("Rimuovi “{parola}”"). Vuoto: "Nessuna parola esclusa."
Tutti gli `alert`/`confirm` -> Toast/ConfirmDialog. Il banner `warnings` resta come `Alert warn` in cima a `BandiLayout`.

---

## 7. Pagine placeholder (stati vuoti curati)

Struttura comune (`PlaceholderPage`): `PageHeader` (h1 + `meta` `Badge tone="gold" icon={Hourglass}` "In arrivo") + `Card tone="dashed"` centrale con `EmptyState variant="page" tone="soon"`:
icona lucide 40px, titolo, descrizione (max 2 frasi), lista "Cosa potrai fare" (3 punti con icona `Check`), azione primaria (verso una pagina esistente) e secondaria.
Le pagine Distribuzione mostrano il `ProjectSwitcher` in topbar e il progetto nel titolo ("Pipeline · Le mani"); descrizione cita il progetto selezionato. Nessun dato finto, nessun bottone non funzionante.

```
Pipeline · Le mani                                  [In arrivo]
┌ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ┐
│                    (▥)                                      │
│              La pipeline sta per arrivare                   │
│   Qui seguirai ogni trattativa di “Le mani”, dal primo       │
│   contatto alla data confermata.                            │
│   ✓ Colonne per fase: da qualificare, contatto, trattativa… │
│   ✓ Promemoria di follow-up sulle trattative ferme           │
│   ✓ Valore previsto e date confermate in un colpo d'occhio   │
│   [Esplora i bandi]   [Vai ai casting]                      │
└ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ ┘
```

| Route | Icona | Titolo vuoto | Descrizione | Azioni |
|---|---|---|---|---|
| 7.1 `/distribuzione/pipeline` | `Columns3` | La pipeline sta per arrivare | Qui seguirai ogni trattativa di “{progetto}”, dal primo contatto alla data confermata. | Esplora i bandi (`/bandi`) · Vai ai casting (`/casting`) |
| 7.2 `/distribuzione/organizzazioni` | `Landmark` | L'anagrafica organizzazioni sta per arrivare | Teatri, festival e circuiti con contatti e storico in un unico posto, pronti per “{progetto}”. | Vedi contatti teatri (`/bandi/contatti`) · Vai alla pipeline |
| 7.3 `/distribuzione/attivita` | `ListChecks` | Le attività stanno per arrivare | Promemoria, follow-up e scadenze di “{progetto}” in una lista unica, senza dimenticare nessuno. | Vai alla pipeline |
| 7.4 `/distribuzione/calendario` | `CalendarDays` | Il calendario sta per arrivare | Date, repliche e scadenze di “{progetto}” in una vista mensile. | Vai alla pipeline |
| 7.5 `/fonti` | `Database` | La gestione centralizzata delle fonti sta per arrivare | Per ora le fonti si gestiscono in due punti. Presto le troverai tutte qui. | Fonti casting (`/impostazioni`) · Fonti bandi (`/bandi/impostazioni`) |

`/fonti`: oltre all'EmptyState mostra due `Card interactive` (link) "Fonti dei casting" e "Fonti dei bandi" con breve descrizione e conteggi se già disponibili nei dati caricati; evita il vicolo cieco e mantiene la funzione.
Quando "Tutti" è selezionato nel ProjectSwitcher la descrizione usa "tutti i progetti".
`NotFoundPage`: icona `SearchX`, "Pagina non trovata", "Controlla l'indirizzo o torna ai casting.", azione "Vai ai casting".

Errore server: se in futuro una pagina Distribuzione carica dati e fallisce -> `EmptyState tone="error"` (icona `CloudOff`), titolo "Non riesco a caricare i dati", azione "Riprova".

---

## 8. User flow

**Flusso A — Primo accesso e navigazione**
1. Dopo `initAuth` -> `/` -> redirect `/casting`. Focus sul `main`, titolo annunciato "Casting".
2. Utente vede KPI/lista casting (o skeleton). Badge "12" su Casting = nuovi nelle ultime 24 h.
3. Sidebar -> "Bandi" -> `/bandi`; TabNav -> "Internazionali" -> `/bandi/internazionali`; il browser "Indietro" ripercorre l'URL.

**Flusso B — Filtrare e candidarsi (Casting)**
1. Digita parole chiave -> la lista si filtra live (come oggi) -> contatore aggiornato in `role="status"`.
2. "Tipo" -> seleziona Teatro e Film -> Tag rimovibili sotto la barra.
3. Clic "Candidati →" (nuova scheda) -> torna -> "Conferma candidatura" ✓ -> card passa a "Candidata" (bordo `ok`, badge).
4. Stella -> Preferiti; la card sparisce da `/casting` e compare in `/casting/preferiti` (comportamento attuale).

**Flusso C — Valutare un bando (Drawer)**
1. `/bandi` -> filtri (barra + "Filtri (n)") -> lista.
2. Clic sul titolo di un bando -> URL `?bando=<id>` -> Drawer destro; focus nel drawer; scroll bloccato dietro.
3. Contenuto subito dal fallback, poi indicatore "Aggiornamento…" mentre arriva il dettaglio completo.
4. "Considera" -> `setBandoUserStatus` -> badge aggiornato nel drawer e nella lista; errore -> Toast.
5. Esc o ✕ -> drawer chiuso -> focus tornato alla riga -> URL senza `bando`.

**Flusso D — Palette comandi**
1. `Ctrl+K` ovunque -> palette; digita "impo" -> "Impostazioni", "Impostazioni bandi".
2. Invio -> naviga, la palette si chiude, il focus va su `main`. "Cambia tema -> Scuro" applica il tema senza chiudere la sessione.

**Flusso E — Distribuzione (placeholder)**
1. Sidebar -> "Pipeline" -> topbar mostra ProjectSwitcher (default "Tutti" o ultimo usato).
2. Cambia in "Le mani" -> titolo "Pipeline · Le mani", annuncio "Progetto: Le mani".
3. Azione "Esplora i bandi" porta a una pagina esistente (nessun vicolo cieco).

**Flusso F — Mobile**
1. Hamburger -> drawer navigazione -> "Preferiti" -> drawer si chiude, focus sul main.
2. "Filtri (n)" -> bottom sheet -> modifica -> "Mostra 18 risultati" -> chiude, lista aggiornata.
3. Apri un bando -> drawer a schermo intero con freccia indietro.

**Flusso G — Eliminare una fonte (ex `confirm()`)**
`IconButton` "Elimina {nome}" -> ConfirmDialog (focus su "Annulla") -> "Elimina fonte" (`loading`) -> successo: Toast "Fonte eliminata", riga rimossa, focus sul titolo della sezione; errore: Alert nel dialog, dialog resta aperto.

---

## 9. Audit accessibilità (WCAG 2.1 AA)

Contrasti: vedi `docs/ux/tokens.md` sezione 10 (palette grezza con 7 gruppi di coppie sotto soglia; **PASSA con i token derivati**).

### 9.1 Checklist del nuovo shell e dei componenti

| Criterio | Come è soddisfatto |
|---|---|
| 1.1.1 Contenuti non testuali | Icone lucide `aria-hidden`; icone-significato (stato) sempre accompagnate da testo; nessuna emoji |
| 1.3.1 Info e relazioni | Landmark `banner`/`navigation`/`main`; un solo `h1`; gerarchia h1>h2>h3; `Field` associa label/hint/errore; `th scope`, `caption`, `aria-sort`; `dl` per coppie etichetta-valore |
| 1.3.2 Sequenza significativa | Ordine DOM = ordine visivo (topbar, filtri, lista); Drawer dettaglio dopo trigger in portal ma focus gestito |
| 1.3.4 / 1.3.5 | `autocomplete` dove pertinente (nessun dato personale nei form attuali tranne profilo: `autocomplete="off"` su Chat ID) |
| 1.4.1 Uso del colore | Stato mai solo colore: scaduto/escluso/errore hanno icona+testo; voce nav attiva ha barra+peso; tab attiva sottolineata |
| 1.4.3 Contrasto testo | Token `*-text` e `ink-muted-strong` (tokens.md 10); niente `opacity` su testo |
| 1.4.4 / 1.4.10 Ridimensiona / Reflow | Unità `rem`, layout fluido fino a 320px senza scroll orizzontale (tabelle: scroll in contenitore con region) |
| 1.4.11 Contrasto non testuale | `line-strong` >= 3:1 per bordi di input/switch/checkbox; focus ring >= 3:1 |
| 1.4.12 Spaziatura testo | Nessuna altezza fissa su contenitori di testo; `line-clamp` solo su anteprime con testo completo nel dettaglio |
| 1.4.13 Contenuto su hover/focus | Tooltip: persistente al passaggio sul tooltip, chiudibile con Esc, compare anche al focus |
| 2.1.1 / 2.1.2 Tastiera | Tutto operabile da tastiera; nessuna trappola tranne dialog/drawer (con Esc); nessun `div role=button` |
| 2.4.1 Salta blocchi | `SkipLink` |
| 2.4.2 / 2.4.3 / 2.4.6 / 2.4.7 | `document.title` per pagina; focus a `main` dopo la navigazione; ritorno focus al trigger dopo dialog/drawer; focus visibile 2px `focus` |
| 2.4.4 Scopo dei link | Link "Pagina"/"PDF" con nome completo (`aria-label` con titolo); link esterni "(nuova scheda)" |
| 2.5.3 Etichetta nel nome | Nome accessibile contiene il testo visibile (es. "Filtri (2)" -> "Filtri, 2 attivi") |
| 2.5.5 (best practice) | Target >= 36px, 40px su `pointer: coarse` |
| 3.2.x Prevedibilità | Cambio progetto/tema non naviga; filtri live come oggi, con annuncio dei risultati |
| 3.3.1 / 3.3.2 / 3.3.3 | Errori testuali associati a campo con `aria-describedby`, suggerimento di correzione ("Inserisci un URL che inizi con https://"); etichette sempre visibili |
| 4.1.2 Nome, ruolo, valore | `aria-pressed` (preferiti, Considera/Escludi, tag), `aria-checked` (switch, radio), `aria-expanded` (hamburger, comprimi, edit inline), `aria-current` (nav), `aria-busy` (loading) |
| 4.1.3 Messaggi di stato | Live region per: titolo pagina, conteggio risultati, refresh, cambio progetto, ordinamento; Toast `status`/`alert` |
| Reduced motion | Tutte le animazioni degradano a fade/statico (tokens.md 8) |

Tastiera (mappa): **ordine di Tab = ordine DOM: skip link -> sidebar (nav) -> topbar -> main**. La sidebar precede la topbar nel DOM perché sta a sinistra
(lettura da sinistra a destra); su mobile l'hamburger è il primo controllo e il drawer si apre sopra. (Quando il drawer è chiuso la sidebar mobile non è nel DOM focusabile.) Frecce: Tabs, radiogroup, menu, cmdk. `Esc`: chiude dialog/drawer/popover/palette/menu. `Ctrl/⌘+K`: palette. `F8`: toast. Nessun altro shortcut globale a lettera singola (evita conflitti 2.1.4).

### 9.2 Problemi rilevati nelle pagine attuali (da correggere con la migrazione)

| # | Dove | Problema | WCAG | Correzione |
|---|---|---|---|---|
| 1 | `App.tsx` | Navigazione con `<button>` senza `aria-current`; non è `<nav>` di link; nessun URL | 4.1.2, 2.4.x | Sidebar con `NavLink` |
| 2 | Ovunque | Emoji come icone (🎬⭐⚙️💰📍🔗🌍🇮🇹🗑✎👁🚫) | 1.1.1 | lucide + etichette |
| 3 | `CastingCard`, `Settings` | Pulsanti icona con solo `title` (senza `aria-label`) e `text-[0px]` + "★" nascosto | 4.1.2, 2.5.3 | `IconButton label` + Tooltip |
| 4 | `Settings` | `Toggle` senza ruolo `switch`, senza nome, solo `title` | 4.1.2 | `Switch` |
| 5 | `Settings`, `BandiPhase3` | `confirm()`/`alert()` | 3.3.4 / usabilità | ConfirmDialog / Toast |
| 6 | `BandiPhase3` righe 491-498 | `div role="button"` con link annidati (nested-interactive), Space senza `preventDefault` | 4.1.2, 2.1.1 | `BandoListItem` con stretched link |
| 7 | `BandiPhase3` popup (559) | Dialog senza focus trap, Esc, `aria-labelledby`, ritorno focus | 2.1.2, 2.4.3 | `BandoDetailDrawer` |
| 8 | `BandiPhase3`, `CastingCard` | Scadenza/stato resi col solo colore (tono bordo/fondo) | 1.4.1 | `DeadlineBadge` icona + testo |
| 9 | Ovunque | Testo 9-11px (`text-[10px]`, `text-[9px]`) e grigi `#444/#555/#666` su `#0f0f0f` (spesso < 4.5:1) | 1.4.3, 1.4.4 | `text-caption` 12px + token |
| 10 | `BandiPhase3` righe 499-505 | Bandi "Escluso" con `opacity-50` | 1.4.3 | Fondo `sunken` + `ink-muted-strong` + badge |
| 11 | `Dashboard`, `BandiPhase3` | `label`/"Ordina:" non associati ai `select` (Dashboard) e contatti/exclusion input solo placeholder | 1.3.1, 3.3.2 | `Field` |
| 12 | `Settings`, `BandiPhase3` | Etichette `label` senza `htmlFor` | 1.3.1 | `Field` |
| 13 | `TimerButton` | `title` che cambia ogni secondo; nessun nome statico; anello animato anche con reduced-motion | 4.1.2, 2.3.3 | `RefreshTimer` |
| 14 | `Dashboard` skeleton | `animate-pulse` senza annuncio e senza reduced-motion | 4.1.3 | `Skeleton` + `role=status` |
| 15 | `BandiPhase3` | Il caricamento sostituisce l'intera pagina ("Caricamento bandi…") | usabilità | skeleton per sezione |
| 16 | `Settings` | Caricamento infinito se `getProfile()` fallisce (nessun catch) | 3.3.1 | Alert con "Riprova" |
| 17 | `FilterPanel` | Bottoni toggle senza `aria-pressed` (stato solo colore/bordo) | 4.1.2 | `Tag` toggle / Checkbox |
| 18 | Link esterni | Aprono nuova scheda senza avviso | 3.2.5 (AAA) / best practice | sr-only "(nuova scheda)" |

### 9.3 Esito
**A11Y: ATTENZIONE** — La specifica soddisfa i criteri AA, ma: (a) la palette approvata ha coppie sotto 4.5:1 nel tema chiaro (tokens.md 10.1), risolte solo se il PO accetta i token derivati;
(b) i contrasti sono calcolati a mano e vanno riverificati a build (axe/Lighthouse); (c) le 18 non conformità del codice attuale sono risolte dalla migrazione ma richiedono test con lettore di schermo (NVDA/VoiceOver) e tastiera.

---

## 10. Decisioni aperte e dipendenze

1. **PO**: approvare i token derivati (tokens.md 2 e 10.2) e l'aggiunta di "Preferiti" nel gruppo Radar.
2. **Routing**: i path annidati `/bandi/*` e il parametro `?bando=` sono proposte UX; confermare con frontend-dev/architect. Verificare fallback SPA in produzione.
3. **Librerie**: nessuna obbligatoria oltre allo stack approvato. Opzionali: `@radix-ui/react-switch`, `react-checkbox`, `react-toast`, `clsx`+`tailwind-merge`+`cva`. Nomi pacchetti `@fontsource-variable/*` e icone lucide (`Columns3`, `ListChecks`, ecc.) da verificare alla installazione.
4. **Drawer e selezione fuori filtro**: oggi, se il bando selezionato non rientra più nei filtri (es. filtro "Considerato" e l'utente lo esclude), il dettaglio si chiude. Specifica: mantenere il comportamento (nessun cambio funzionale). Alternativa UX migliore (da approvare): tenere il drawer aperto finché l'utente non lo chiude.
5. **`confidenceFilter`**: esiste nella logica ma senza UI; incluso come opzione nel Filtri Drawer solo se il PO la vuole (sarebbe funzione nuova).
6. **ProjectSwitcher**: la fonte dati dei progetti (Le mani, Penelope) è non ancora definita; fino ad allora lista statica con 3 valori. Persistenza `localStorage`/`?progetto=` da decidere.
7. **UserMenu/logout (Keycloak)**: non presente oggi; nessuno slot nella topbar in questa fase. Da definire se serve (footer della sidebar).
8. **Ricerca globale nella palette** (bandi, contatti, casting): rinviata a fase 2 (richiede stato globale o API di ricerca).
9. **Fonti centralizzate** (`/fonti` reale): richiede decisione su unificare i due registry (casting `SourceStatus`, bandi `BandoSource`): scelta di prodotto/architettura.
10. **Test visivi**: verificare con screenshot chiaro/scuro a 320, 768, 1024, 1440 px dopo l'implementazione.
