# Design token — CastingRadar (stile teatrale caldo)

Fonte vincolante: `docs/ux/design-direction.md` e `docs/ux/mockup-teatrale.html`.
Gli esadecimali approvati sono invariati. Ho aggiunto solo token **derivati** (varianti per testo, bordi
dei controlli, danger/info) richiesti dall'audit di contrasto (sezione 9). Il codice usa SOLO token:
vietati `#hex`, `bg-[#...]`, `text-[#...]` nei componenti.

Convenzione d'uso (regola base): **testo -> token `*-text` o `ink*`; riempimenti, icone, bordi -> token base**.

---

## 1. Tema: meccanismo

- Attributo sull'elemento `<html>`: `data-theme="light" | "dark"` (sempre risolto, mai "system").
- Preferenza utente salvata in `localStorage` chiave `cr.theme` = `light | dark | system` (default `system`).
- `system` => risolve con `matchMedia('(prefers-color-scheme: dark)')` e ascolta il `change`.
- Script inline minimo in `index.html` PRIMA del bundle che imposta `data-theme` (evita il flash chiaro->scuro).
- `color-scheme: light` / `dark` impostato per tema (scrollbar e controlli nativi coerenti).
- Tailwind 4: `@custom-variant dark (&:where([data-theme="dark"], [data-theme="dark"] *));`
  I componenti NON devono usare `dark:` per i colori: i token cambiano valore da soli. `dark:` solo per eccezioni.

## 2. Colori semantici (nome token -> chiaro / scuro)

Le custom property "grezze" (`--canvas`...) cambiano col tema; `@theme inline` le espone a Tailwind
come utility (`bg-canvas`, `text-ink`, `border-line`...).

| Utility Tailwind (suffisso) | Custom property | Chiaro | Scuro | Uso |
|---|---|---|---|---|
| `canvas` | `--canvas` | `#f7f1e8` | `#160f10` | Sfondo pagina |
| `surface` | `--surface` | `#fffaf3` | `#1f1517` | Card, sidebar, input, popover |
| `sunken` | `--sunken` | `#f1e7d8` | `#2a1d20` | Colonne, segmented, hover righe, skeleton |
| `line` | `--line` | `#e3d5c1` | `#3a2a2d` | Bordi DECORATIVI (card, divisori). Non per confini di controlli |
| `line-strong` | `--line-strong` | `#8c7a6b` (nuovo) | `#85726e` (nuovo) | Bordo di input, select, checkbox, switch off (>= 3:1) |
| `ink` | `--ink` | `#2b1d1a` | `#f3e9dc` | Testo primario |
| `ink-muted` | `--ink-muted` | `#7a6558` | `#b29d90` | Testo secondario SOLO su `canvas` e `surface` |
| `ink-muted-strong` | `--ink-muted-strong` | `#6b5649` (nuovo) | `#b29d90` | Testo secondario su `sunken` e su fondi `*-soft` |
| `accent` | `--accent` | `#8c1c2c` | `#d4566a` | Bordeaux: fill primario, focus ring, bordo selezione |
| `accent-hover` | `--accent-hover` | `#7a1625` (nuovo) | `#e06a7d` (nuovo) | Hover/pressed del fill primario |
| `accent-ink` | `--accent-ink` | `#fff7ee` | `#1a0f10` | Testo/icone SU `accent` |
| `accent-soft` | `--accent-soft` | `#f3dcdc` | `#3e1d24` | Voce nav attiva, badge accent |
| `accent-text` | `--accent-text` | `#8c1c2c` | `#e8788a` (nuovo) | Accento usato come TESTO/link/icona informativa |
| `gold` | `--gold` | `#b0813a` | `#d7a95b` | Solo decorativo/UI (anello timer, bordo): NON testo in chiaro |
| `gold-soft` | `--gold-soft` | `#f4e6cc` | `#3a2c18` | Fondo badge contatori, scadenza "ok" |
| `gold-text` | `--gold-text` | `#7a5518` (nuovo) | `#d7a95b` | Testo oro su `gold-soft`, `canvas`, `surface`, `sunken` |
| `ok` | `--ok` | `#3f6b46` | `#8cc095` | Successo (testo e icone passano ovunque) |
| `ok-soft` | `--ok-soft` | `#dfeadb` | `#1f3123` | Fondo badge successo |
| `warn` | `--warn` | `#a2611a` | `#e3a35a` | Avviso: icone, bordi, fill. Testo solo su `surface` |
| `warn-soft` | `--warn-soft` | `#f6e2c7` | `#3a2813` | Fondo badge avviso |
| `warn-text` | `--warn-text` | `#8a5214` (nuovo) | `#e3a35a` | Testo avviso su qualunque fondo |
| `danger` | `--danger` | `#b3261e` (nuovo) | `#f08a80` (nuovo) | Errore, elimina, scaduto (testo ed icone passano ovunque) |
| `danger-soft` | `--danger-soft` | `#fbe3df` (nuovo) | `#4a1e1c` (nuovo) | Fondo badge/alert errore |
| `danger-ink` | `--danger-ink` | `#fff7ee` | `#1a0f10` | Testo SU `danger` (bottone distruttivo) |
| `info` | `--info` | `#2e5f7a` (nuovo) | `#8fbfd8` (nuovo) | Informazione neutra, regione "Europa", discipline |
| `info-soft` | `--info-soft` | `#dde9f0` (nuovo) | `#1c2f3a` (nuovo) | Fondo badge info |
| `focus` | `--focus` | `#8c1c2c` | `#d4566a` | Focus ring (>= 3:1 su ogni fondo) |
| `scrim` | `--scrim` | `rgb(43 29 26 / .45)` | `rgb(0 0 0 / .6)` | Sfondo oscurato di Dialog/Drawer |
| `hover` | `--hover` | `color-mix(in srgb, var(--ink) 6%, transparent)` | idem | Hover generico su fondi trasparenti |
| `curtain-a` / `-b` | `--curtain-a/b` | `#8c1c2c` / `#6b1521` | `#d4566a` / `#a04153` | Striscia sipario (decorativa, `aria-hidden`) |

Scala semantica di intensità del testo: `ink` (titoli, dati) > `ink-muted` (descrizioni) > placeholder
(= `ink-muted`). Il disabilitato non ha token: `opacity-50` + `cursor-not-allowed` (esente da 1.4.3).

## 3. Tipografia

Font self-hosted con `@fontsource` (importati in `main.tsx`; niente Google Fonts, il mockup li usa solo per
anteprima): `@fontsource-variable/fraunces` (assi `wght`, `opsz`; usare 500-600) e `@fontsource-variable/inter`
(400/500/600). `font-display: swap`. Verificare i nomi pacchetto alla `npm install` (frontend-dev).

| Utility | Valore | Uso |
|---|---|---|
| `font-display` | `"Fraunces Variable", Georgia, "Times New Roman", serif` | h1, h2, h3, valori KPI, logo, importi |
| `font-sans` | `"Inter Variable", system-ui, -apple-system, "Segoe UI", sans-serif` | tutto il resto |
| `text-h1` | 1.75rem / 2.125rem, 600, tracking -0.01em, display | titolo pagina (>= sm) |
| `text-h1-compact` | 1.5rem / 1.875rem, 600, display | titolo pagina < sm |
| `text-h2` | 1.375rem / 1.75rem, 600, display | titolo sezione, EmptyState page |
| `text-h3` | 1.125rem / 1.5rem, 600, display | titolo card/drawer/dialog |
| `text-kpi` | 1.625rem / 2rem, 600, display | valore KpiCard |
| `text-body-lg` | 1rem / 1.5rem | testo lungo (descrizione bando) |
| `text-body` | 0.875rem / 1.25rem | TESTO BASE dell'app (14px come mockup) |
| `text-caption` | 0.75rem / 1rem | metadati, badge, kbd, hint |
| `text-overline` | 0.75rem / 1rem, 600, uppercase, tracking 0.08em | etichette gruppo, intestazioni KPI/Field |

Minimo assoluto 12px (il codice attuale usa 9-11px: da eliminare). Pesi: 400 testo, 500 etichette UI, 600 enfasi.
Numeri tabellari (`tabular-nums`) in tabelle, KPI, timer. Lingua `<html lang="it">`.

## 4. Spaziature e layout

Scala Tailwind standard (`--spacing: 0.25rem`). Valori ammessi nei componenti: 1, 1.5, 2, 3, 4, 5, 6, 8, 10, 12, 16.

| Token layout | Valore | Note |
|---|---|---|
| `--sidebar-w` | 14rem (224px) | sidebar espansa |
| `--sidebar-w-collapsed` | 4rem (64px) | rail icone |
| `--topbar-h` | 3.5rem (56px) | topbar |
| `--curtain-h` | 0.375rem (6px) | striscia sipario in cima, nel flusso (non fixed) |
| `--content-max` | 80rem (1280px) | `max-w-content`; pagine "wide" (Pipeline) senza limite |
| `--container-drawer-sm/md/lg` | 24rem / 30rem / 40rem | `max-w-drawer-*` |
| Gutter pagina | `px-4` (<md), `px-6` (md), `px-8` (xl) | |
| Gap sezioni | `gap-6`; gap griglia card `gap-3` (<lg) / `gap-4` (>=lg) | |
| Padding card | `p-4` (default), `p-5` (lg) | |

Breakpoint = quelli Tailwind: sm 640, md 768, lg 1024, xl 1280, 2xl 1536.
Altezza viewport: `100dvh` (non `100vh`: barra indirizzi mobile).

## 5. Raggi

| Utility | Valore | Uso |
|---|---|---|
| `rounded-sm` | 6px | kbd, tag piccoli |
| `rounded-md` | 8px | bottoni, input, voci nav, segmented interno |
| `rounded-lg` | 12px | card, popover, dialog, toast |
| `rounded-xl` | 14px | KpiCard, colonne board, drawer (angoli esposti) |
| `rounded-full` | 9999px | badge a pillola, switch, avatar |

## 6. Ombre (calde)

| Utility | Chiaro | Scuro | Uso |
|---|---|---|---|
| `shadow-card` | `0 1px 2px rgb(60 30 20/.06), 0 4px 14px rgb(60 30 20/.06)` | `0 1px 2px rgb(0 0 0/.4), 0 6px 18px rgb(0 0 0/.35)` | card, KPI, segmented attivo |
| `shadow-pop` | `0 2px 6px rgb(60 30 20/.08), 0 12px 28px rgb(60 30 20/.14)` | `0 2px 8px rgb(0 0 0/.5), 0 12px 28px rgb(0 0 0/.45)` | dropdown, popover, tooltip, toast |
| `shadow-overlay` | `0 8px 24px rgb(60 30 20/.18), 0 24px 64px rgb(60 30 20/.22)` | `0 24px 64px rgb(0 0 0/.6)` | dialog, drawer, command palette |

## 7. Z-index

Tailwind 4 non ha namespace per z-index: usare `z-(--z-nome)`.

| Token | Valore | Elemento |
|---|---|---|
| `--z-sticky` | 10 | topbar, header tabelle sticky |
| `--z-sidebar` | 20 | sidebar desktop |
| `--z-overlay` | 40 | scrim di dialog/drawer |
| `--z-modal` | 50 | contenuto Dialog, Drawer, CommandPalette, drawer navigazione mobile |
| `--z-popover` | 60 | Dropdown, Popover (anche dentro un Dialog) |
| `--z-tooltip` | 70 | Tooltip |
| `--z-toast` | 80 | Toast viewport |

## 8. Motion e `prefers-reduced-motion`

| Token | Valore |
|---|---|
| `--duration-fast` | 120ms (hover, focus, colore) |
| `--duration-base` | 200ms (tooltip, popover, accordion) |
| `--duration-slow` | 320ms (drawer, dialog) |
| `--ease-out-soft` (`ease-out-soft`) | `cubic-bezier(0.2, 0.7, 0.2, 1)` |
| `--ease-in-out-soft` | `cubic-bezier(0.4, 0, 0.2, 1)` |

Keyframe definiti in `@theme`: `fade-in`, `fade-out`, `slide-in-right`, `slide-in-left`, `slide-in-bottom`,
`slide-out-*`, `shimmer` (skeleton), `spin` (spinner). Animazioni Radix via attributo `data-[state=open]`/`closed`.

Regole con `@media (prefers-reduced-motion: reduce)`:
1. durata di `transition`/`animation` -> `0.01ms`, `animation-iteration-count: 1`, `scroll-behavior: auto`;
2. Drawer/Dialog/Toast/Popover: niente traslazioni né scale, solo `fade-in` istantaneo;
3. `shimmer` skeleton: spento, riempimento statico `sunken`;
4. Spinner: niente rotazione continua; sostituire con icona statica `Loader` + testo "Caricamento" visibile o `sr-only`;
5. Anello del timer (`RefreshTimer`): niente transizione sul `stroke-dashoffset` (aggiornamento a scatto).

## 9. Blocco CSS di riferimento (`frontend/src/index.css`)

Specifica per frontend-dev (struttura, non codice finale):

```css
@import "tailwindcss";
@custom-variant dark (&:where([data-theme="dark"], [data-theme="dark"] *));

:root, :root[data-theme="light"] {
  color-scheme: light;
  --canvas:#f7f1e8; --surface:#fffaf3; --sunken:#f1e7d8; --line:#e3d5c1; --line-strong:#8c7a6b;
  --ink:#2b1d1a; --ink-muted:#7a6558; --ink-muted-strong:#6b5649;
  --accent:#8c1c2c; --accent-hover:#7a1625; --accent-ink:#fff7ee; --accent-soft:#f3dcdc; --accent-text:#8c1c2c;
  --gold:#b0813a; --gold-soft:#f4e6cc; --gold-text:#7a5518;
  --ok:#3f6b46; --ok-soft:#dfeadb;
  --warn:#a2611a; --warn-soft:#f6e2c7; --warn-text:#8a5214;
  --danger:#b3261e; --danger-soft:#fbe3df; --danger-ink:#fff7ee;
  --info:#2e5f7a; --info-soft:#dde9f0;
  --focus:#8c1c2c; --scrim:rgb(43 29 26 / .45);
  --curtain-a:#8c1c2c; --curtain-b:#6b1521;
  --shadow-card:0 1px 2px rgb(60 30 20/.06),0 4px 14px rgb(60 30 20/.06);
  --shadow-pop:0 2px 6px rgb(60 30 20/.08),0 12px 28px rgb(60 30 20/.14);
  --shadow-overlay:0 8px 24px rgb(60 30 20/.18),0 24px 64px rgb(60 30 20/.22);
}
:root[data-theme="dark"] {
  color-scheme: dark;
  --canvas:#160f10; --surface:#1f1517; --sunken:#2a1d20; --line:#3a2a2d; --line-strong:#85726e;
  --ink:#f3e9dc; --ink-muted:#b29d90; --ink-muted-strong:#b29d90;
  --accent:#d4566a; --accent-hover:#e06a7d; --accent-ink:#1a0f10; --accent-soft:#3e1d24; --accent-text:#e8788a;
  --gold:#d7a95b; --gold-soft:#3a2c18; --gold-text:#d7a95b;
  --ok:#8cc095; --ok-soft:#1f3123;
  --warn:#e3a35a; --warn-soft:#3a2813; --warn-text:#e3a35a;
  --danger:#f08a80; --danger-soft:#4a1e1c; --danger-ink:#1a0f10;
  --info:#8fbfd8; --info-soft:#1c2f3a;
  --focus:#d4566a; --scrim:rgb(0 0 0 / .6);
  --curtain-a:#d4566a; --curtain-b:#a04153;
  --shadow-card:0 1px 2px rgb(0 0 0/.4),0 6px 18px rgb(0 0 0/.35);
  --shadow-pop:0 2px 8px rgb(0 0 0/.5),0 12px 28px rgb(0 0 0/.45);
  --shadow-overlay:0 24px 64px rgb(0 0 0/.6);
}

@theme inline {
  --color-canvas: var(--canvas);  --color-surface: var(--surface);  --color-sunken: var(--sunken);
  --color-line: var(--line);      --color-line-strong: var(--line-strong);
  --color-ink: var(--ink);        --color-ink-muted: var(--ink-muted); --color-ink-muted-strong: var(--ink-muted-strong);
  --color-accent: var(--accent);  --color-accent-hover: var(--accent-hover); --color-accent-ink: var(--accent-ink);
  --color-accent-soft: var(--accent-soft); --color-accent-text: var(--accent-text);
  --color-gold: var(--gold); --color-gold-soft: var(--gold-soft); --color-gold-text: var(--gold-text);
  --color-ok: var(--ok); --color-ok-soft: var(--ok-soft);
  --color-warn: var(--warn); --color-warn-soft: var(--warn-soft); --color-warn-text: var(--warn-text);
  --color-danger: var(--danger); --color-danger-soft: var(--danger-soft); --color-danger-ink: var(--danger-ink);
  --color-info: var(--info); --color-info-soft: var(--info-soft);
  --color-focus: var(--focus);
  --shadow-card: var(--shadow-card); --shadow-pop: var(--shadow-pop); --shadow-overlay: var(--shadow-overlay);
  /* font, text-*, radius-*, container-*, ease-*, animate-*, keyframes: vedi tabelle 3, 4, 5, 8 */
}
/* base: body { background: var(--canvas); color: var(--ink); font: text-body font-sans; }
   :focus-visible { outline: 2px solid var(--focus); outline-offset: 2px; }
   @media (prefers-reduced-motion: reduce) { vedi sezione 8 } */
```

I vecchi token (`--gold #d4af37`, `--bg-primary` ecc.) e tutti gli esadecimali nei componenti vengono rimossi.

---

## 10. Audit contrasto (WCAG 2.1 AA: 4.5:1 testo normale, 3:1 testo grande e componenti UI)

Metodo: rapporto `(L1+0.05)/(L2+0.05)` con luminanza relativa sRGB. Calcolo eseguito a mano (nessun
interprete disponibile in questa sessione), tolleranza stimata +/-0.03. **Da ricontrollare con script o
strumento automatico (axe/Lighthouse/Colour Contrast Analyser) al primo build**; i casi borderline sono marcati.

### 10.1 Palette approvata (esadecimali del mockup) — problemi trovati

| Coppia (testo su fondo) | Chiaro | Scuro | Esito |
|---|---|---|---|
| `ink` su canvas / surface / sunken | 14.5 / 15.6 / 13.3 | 15.8 / 14.9 / 13.5 | OK |
| `ink-muted` su canvas | 4.88 | 7.32 | OK |
| `ink-muted` su surface | 5.28 | 6.89 | OK |
| `ink-muted` su **sunken** | **4.48** | 6.27 | **FAIL chiaro (borderline)**: segmented non selezionato, tag neutro |
| `ink-muted` su **accent-soft** | **4.20** | 5.77 | **FAIL chiaro** |
| `ink-muted` su **gold-soft** / ok-soft / warn-soft | **4.45 / 4.42 / 4.34** | 5.2-6 | **FAIL chiaro** |
| `accent` su canvas / surface / sunken | 8.07 / 8.72 / 7.41 | 4.81 / 4.53 / **4.12** | OK chiaro; scuro FAIL su sunken |
| `accent` su **accent-soft** (voce nav attiva) | 6.94 | **3.80** | **FAIL scuro** |
| `accent-ink` su `accent` (bottone primario) | 8.54 | 4.77 | OK (scuro tirato) |
| `gold` su canvas / surface / sunken | **3.09 / 3.34 / 2.84** | 8.75 / 8.24 / 7.50 | **FAIL testo chiaro** (3:1 UI solo su surface/canvas) |
| `gold` su **gold-soft** (contatori nav) | **2.82** | 6.25 | **FAIL chiaro** |
| `ok` su canvas / surface / sunken / ok-soft | 5.49 / 5.94 / 5.04 / 4.97 | 9.10 / 8.57 / 7.80 / 6.64 | OK |
| `warn` su canvas | **4.39** | 8.70 | **FAIL chiaro** |
| `warn` su surface | 4.74 | 8.19 | OK |
| `warn` su **sunken** / **warn-soft** (tag "scaduto") | **4.03 / 3.90** | 7.45 / 6.47 | **FAIL chiaro** |
| `line` (bordo) su surface / canvas | 1.39 / 1.31 | 1.31 | Decorativo: ok. **NON usabile come bordo di input** (1.4.11 richiede 3:1) |

### 10.2 Correzioni introdotte (token derivati) — tutte PASSANO

| Token nuovo | Coppia | Chiaro | Scuro |
|---|---|---|---|
| `ink-muted-strong` | su sunken / accent-soft / gold-soft / ok-soft / warn-soft | 5.62 / 5.26 / 5.58 / 5.54 / 5.44 | (= ink-muted) 6.27 / 5.77 / 5.2+ |
| `accent-text` | su canvas / surface / sunken / accent-soft | 8.07 / 8.72 / 7.41 / 6.94 | 6.75 / 6.36 / 5.78 / 5.33 |
| `gold-text` | su canvas / surface / sunken / gold-soft | 5.96 / 6.44 / 5.47 / 5.43 | 8.75 / 8.24 / 7.50 / 6.25 |
| `warn-text` | su canvas / surface / sunken / warn-soft | 5.67 / 6.13 / 5.21 / 5.04 | 8.70 / 8.19 / 7.45 / 6.47 |
| `danger` (testo) | su canvas / surface / sunken / danger-soft | 5.82 / 6.30 / 5.34 / 5.34 | 7.8 / 7.34 / 6.7 / 5.79 |
| `danger-ink` su `danger` (bottone) | | 6.16 | 7.73 |
| `info` (testo) | su canvas / surface / sunken / info-soft | 6.16 / 6.66 / 5.66 / 5.60 | 9.6 / 9.0 / 8.2 / 7.0 |
| `line-strong` (bordo controlli, 3:1) | su surface / canvas / sunken | 3.96 / 3.66 / 3.36 | 3.93 / 4.17 / 3.57 |
| `focus` (ring, 3:1) | su canvas / surface / sunken / accent-soft | 8.07 / 8.72 / 7.41 / 6.94 | 4.81 / 4.53 / 4.12 / 3.80 |
| Switch: thumb `surface` su track `line-strong` | | 3.96 | 3.93 (thumb su track on-state accent: 8.7 / 4.5) |

### 10.3 Regole derivate (obbligatorie per i componenti)

1. Testo secondario su `sunken`, su fondi `*-soft` e dentro Badge/Tag/segmented -> `ink-muted-strong`, mai `ink-muted`.
2. Placeholder (= `ink-muted`) ammesso solo in input su `surface` (5.28 / 6.89); gli input non stanno mai su `sunken`.
3. L'oro non è mai testo: usare `gold-text`. `gold` solo per anello timer, bordi, decorazioni.
4. Le coppie "voce attiva" usano `accent-text` su `accent-soft`.
5. Mai `opacity-*` su testo per indicare "disattivato/escluso" (riduce il contrasto sotto soglia): usare `ink-muted-strong` + `sunken` + badge testuale.
6. Mai solo colore per veicolare stato: sempre icona + testo (scaduto, escluso, errore, successo).
7. Testo su immagini/gradienti: non previsto. Striscia sipario puramente decorativa.

### 10.4 Esito

**A11Y palette: ATTENZIONE sulla palette grezza** (7 gruppi di coppie sotto soglia, tutti nel tema chiaro tranne `accent` su sunken/accent-soft in scuro), **PASSA con i token derivati** della tabella 10.2. Nessun esadecimale approvato è stato modificato: i nuovi token vanno confermati dal PO (aggiunta, non sostituzione).
