# Spec: Tag di ricerca + "Mostra esclusi"

Segue `design-direction.md`. Solo token esistenti (bg-surface, bg-sunken, border-line, text-ink, text-ink-muted, accent, gold, danger); nessun token nuovo.

## 1. Navigazione
- Sidebar: gruppo **Radar**, dopo "Bandi": `{ to: '/tag', label: 'Tag di ricerca', icon: Tags, keywords: ['filtri','parole chiave','includi','escludi','obbligatori'] }` in `frontend/src/lib/nav.ts` (`Tags` di lucide-react; alternativa `Filter`). La palette Ctrl+K legge già `NAV_GROUPS`: nessun lavoro extra.
- Rotta `/tag`; scheda attiva in query string `?scheda=casting|bandi` (default casting), così i link dalle liste atterrano sulla scheda giusta.

## 2. Pagina `/tag`
```
Tag di ricerca                       (h1 Fraunces)
Decidono cosa mostrare in Casting e Bandi.
[ Casting (5) | Bandi (2) ]          (Tabs, variant underline)
┌ Da includere ──────────────────────┐
│ Basta uno di questi tag.           │
│ (attore x) (attri* x)              │
│ [ Aggiungi tag…          ][Aggiungi]│
│ <errore inline / hint>             │
└────────────────────────────────────┘
(analoghi: Obbligatori — "Devono esserci tutti." ;
 Da escludere — "Se compare anche solo uno, l'annuncio è nascosto.")
Suggerimento (Alert info): Maiuscole e accenti sono ignorati e la parola
va trovata intera: "attore" non trova "attorerie". Per un prefisso
aggiungi * alla fine: "attri*" trova attrice, attrici, attrito.
```
- Desktop (lg): tre gruppi in colonne 3x; md: impilati; mobile: impilati, input a tutta larghezza, pulsante "Aggiungi" sotto l'input.
- Ogni gruppo è `Card` con `h2` (font-display), regola in `<p>` text-ink-muted collegata all'input via `aria-describedby`. Icone di gruppo: Check (includi, tono ok), ListChecks (obbligatori, gold), Ban (escludi, danger) + sempre testo.
- Contatore nel tab (`count`) = totale tag della scheda.

## 3. Componenti
```ts
interface TagGroupEditorProps {
  kind: 'include' | 'require' | 'exclude';
  scope: 'casting' | 'bandi';
  tags: { id: string; value: string }[];
  isLoading: boolean;
  onAdd: (value: string) => Promise<void>;   // rigetta con {status, code}
  onRemove: (id: string) => Promise<void>;
}
```
- Chip: riusare `Tag` (`components/ui/Tag.tsx`) con `onRemove` e `removeLabel={`Rimuovi tag ${value} da ${gruppoLabel}`}`. Tono: include=ok, require=gold, exclude=danger (non solo colore: icona del gruppo nel titolo, testo del gruppo). Il prefisso `*` è mostrato nel chip tale e quale.
- Input: `Input` + `Button` (Invio invia). Label visibile o `aria-label="Nuovo tag in Da includere"`. Dopo successo: svuota, mantieni il focus nell'input.
- Validazione client (stessa lista dal server): 
  - vuoto/solo spazi: "Scrivi almeno una parola."
  - >60: "Massimo 60 caratteri." (mostra contatore da 50)
  - `*` non finale: "L'asterisco può stare solo alla fine, ad esempio attri*."
  - 409: "Questo tag è già presente in questo gruppo." (mantieni il testo, seleziona il chip esistente con highlight temporaneo)
  - Altro errore server: `Alert` danger "Impossibile salvare. Riprova." senza perdere il testo.
- Errore: `Input invalid`, messaggio in `<p id role="alert">` collegato con `aria-describedby`.
- Rimozione: **senza conferma, con undo** via `ToastProvider`: "Tag «x» rimosso · Annulla" (5 s; l'Annulla ricrea il tag). Decisione: azione a basso costo, evita dialog ripetuti.
- Stati: caricamento = 3 `Skeleton` chip per gruppo; durante add il pulsante è `loading`; rimozione ottimistica con rollback + toast d'errore.
- Stato vuoto del gruppo: testo "Nessun tag." (text-ink-muted). Se la scheda intera è vuota: `EmptyState variant="inline"` sopra i gruppi, icona Tags, titolo "Nessun filtro attivo", descrizione "Senza tag vedi tutti gli annunci. Aggiungi parole per restringere o escludere."
- Errore di caricamento: `EmptyState tone="error"` con azione "Riprova".

## 4. Liste Casting e Bandi
```ts
interface ExcludedToggleProps { checked: boolean; onCheckedChange(v:boolean):void; excludedCount: number; scope:'casting'|'bandi' }
```
- Barra filtri, a destra: `Switch` (label "Mostra esclusi") + testo "{N} esclusi dai tag" con link `<Link to="/tag?scheda=…">Gestisci tag</Link>`. Se N=0 il contatore resta ("0 esclusi dai tag") ma lo Switch è `disabled`. Mobile: la riga va a capo sotto i filtri. Stato dell'interruttore in query `?esclusi=1`; default spento.
- Contatore annunciato con `aria-live="polite"` (sr only se nascosto visivamente).
- Riga/card esclusa (solo con interruttore acceso): `opacity-60` sul contenuto, **non** sull'intera riga con i controlli; badge `Badge tone="danger" variant="outline" icon={EyeOff}` con `excludedReason` ("contiene: comparsa"). Il badge resta a piena opacità; la riga ha `aria-describedby` al badge. Il testo attenuato deve restare ≥4.5:1: usare `text-ink-muted-strong` al posto di opacity sul testo se il contrasto non basta.
- Riga inclusa: `matchedTags` come `Badge tone="gold" variant="soft"` (max 3, "+N" con `Tooltip`), icona Tag; prima del titolo non cambia nulla. Nessun matched = nessun badge.
- Skeleton/errore/vuoto della lista invariati; vuoto con esclusi nascosti: "Nessun annuncio. N sono nascosti dai tag" + azione "Mostra esclusi".

## 5. Accessibilità (WCAG 2.1 AA)
- Tab: `Tabs` Radix (frecce). Focus visibile con anello accent già nei controlli; target rimozione 24px (`size-6`) con area coarse ≥40 via `pointer-coarse`; pulsanti con `aria-label` espliciti.
- Dopo rimozione il focus passa al chip successivo o all'input del gruppo.
- Gruppi come `<section aria-labelledby>`; lista chip `<ul>`.
- Contrasto: badge danger/gold soft nei due temi usano toneSoft (già verificati); non comunicare con solo colore.
- `prefers-reduced-motion`: nessuna animazione di highlight/transizione oltre `--duration-fast` già azzerata.
- Errori annunciati (`role="alert"`), toast con undo raggiungibile da tastiera e non solo a tempo (pausa su hover/focus).

## 6. User flow
1. Utente apre `/tag` (sidebar o Ctrl+K) → scheda Casting → digita "comparsa" in "Da escludere" + Invio → chip.
2. Va in Casting → "3 esclusi dai tag" → accende "Mostra esclusi" → vede righe attenuate con "contiene: comparsa" → "Gestisci tag" per rimuovere il tag (con undo).
