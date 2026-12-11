# Allegati materiali e modelli email — specifica UX

Estende `crm-fase2-spec.md` §8 (Materiali) e §9.2/9.6 (modelli, bozza). Stile da `design-direction.md`; solo token esistenti (`ok`, `warn`, `danger`, `ink-muted`, ecc.), nessun token nuovo.

## 1. Componenti esistenti da riusare (path reali)
- `frontend/src/components/crm/MaterialsPanel.tsx`: `MaterialFormDialog` (riga 33, aggiungere il blocco file), `MaterialVersionsDialog` (87, una riga per versione con `MaterialFileInfo`), `MaterialsPanel` (161). Pagina: `frontend/src/pages/distribuzione/MaterialsPage.tsx`.
- `frontend/src/components/crm/EmailSettings.tsx`: `TemplateDialog` (180, editor modelli), `EmailTemplatesCard` (234).
- `frontend/src/components/crm/EmailsTab.tsx`: `EmailDraftDialog` (169, anteprima e "Copia testo").
- `frontend/src/components/ui/`: `Field`, `Input`, `Button`, `IconButton`, `Badge`, `Alert`, `Checkbox` (con `label`/`description`), `Spinner`, `Skeleton`, `ConfirmDialog`, `useToast`.
- Nuovi (atomici, in `components/crm/`): `FileUploadField`, `MaterialFileInfo`, `AttachmentTypesPicker`, `AttachmentCandidateList`.

## 2. Materiali: file per versione

Nel `MaterialFormDialog`, campo "Link" non più obbligatorio da solo; sotto, blocco "File". Validazione: **almeno uno tra link e file** ("Aggiungi un link o carica un file.", `Field.error` sul blocco File).

```
Link   [https://...                          ]  (facoltativo se c'è un file)
File   ┌ nessun file ───────────────────────────────┐
       │ [Upload] Scegli un file                    │   PDF, PNG, JPEG, WEBP, DOCX · max 15 MB
       └────────────────────────────────────────────┘
con file:  [FileText] dossier-v3.pdf · 2,4 MB   [Scarica] [Sostituisci] [Rimuovi]
in corso:  [Spinner] Caricamento di dossier-v3.pdf… (role=status)   [Annulla]
errore:    [Alert danger] «foto.gif»: tipo non consentito. Usa PDF, PNG, JPEG, WEBP o DOCX.
           [Alert danger] «video.pdf» pesa 18 MB: il limite è 15 MB.
```
Mobile: stessi elementi impilati, pulsanti 40px, `Scarica/Sostituisci/Rimuovi` su una riga con wrap; da `sm` in linea.

```ts
interface FileUploadFieldProps {
  value?: { name: string; size: number; downloadUrl: string } | null;
  accept: string;            // '.pdf,.png,.jpg,.jpeg,.webp,.docx'
  maxBytes: number;          // 15 * 1024 * 1024
  uploading?: boolean; error?: string | null;
  onSelect: (f: File) => void; onRemove: () => void; onCancel?: () => void;
  disabled?: boolean; id: string;
}
interface MaterialFileInfoProps { name: string; size: number; downloadUrl?: string; compact?: boolean }
```
- Validazione client prima dell'upload (tipo da estensione + `file.type`, dimensione); il server rimane autorità (422/413 → stesso `Alert`). Errori mai solo colore: icona `TriangleAlert` + testo.
- "Sostituisci" apre di nuovo il selettore; il file vecchio resta fino a esito positivo. "Rimuovi" → `ConfirmDialog` "Rimuovere il file? Il link, se presente, resta." Se non c'è link né altro file, Salva torna in errore di validazione.
- Dimensione formattata `it-IT` ("2,4 MB", `tabular-nums`). Nome lungo: `truncate` + `title`.
- Elenco versioni e tabella: icona `Paperclip` + "File · 2,4 MB" accanto a `Link2` "Link"; versione con entrambi mostra entrambe le icone (con testo, non solo icona). `MaterialLinkActions` mostra "Apri" per link e "Scarica" per file.
- Stati: vuoto (nessun file), uploading (campo `aria-busy`, Salva disabilitato), errore server generico ("Caricamento non riuscito. Riprova." + Riprova), ok (Toast "File caricato").

## 3. Editor modelli: tipi di materiale da allegare

In `TemplateDialog` dopo "Corpo":
```
Allegati suggeriti   (gruppo di Checkbox, fieldset)
[x] Video  [ ] Audio  [x] Documento  [ ] Immagine  [ ] Altro
Verranno proposte le versioni approvate e condivisibili di questi tipi quando generi l'email.
```
```ts
type AttachmentKind = 'video' | 'audio' | 'document' | 'image' | 'other';
interface AttachmentTypesPickerProps { value: AttachmentKind[]; onChange: (v: AttachmentKind[]) => void; disabled?: boolean }
```
- `<fieldset><legend>Allegati suggeriti</legend>`; `Checkbox` in griglia 2 col mobile, riga wrap da `sm`. Nessuna selezione = valido (nessun materiale proposto).
- Suggerimento sotto il Corpo (`text-caption`) e voce nel menu "Inserisci variabile": `{{materiali}}` — "Elenco dei link ai materiali selezionati. I materiali caricati come file vanno in allegato e non compaiono come link." Se il corpo non contiene `{{materiali}}` e ci sono tipi scelti: `Alert info` non bloccante "Il testo non contiene {{materiali}}: i link non saranno inseriti nel corpo."

## 4. Generazione email: materiali candidati e bozza .eml

In `EmailDraftDialog`, sotto Anteprima:
```
┌ Scrivi email · Teatro Verdi ────────────────────────────────[X]┐
│ Nessun invio automatico: scarichi una bozza, la controlli e la │
│ invii dal tuo programma di posta (Outlook, Thunderbird).       │
│ Oggetto [...]   Corpo [...]  /  Anteprima                      │
│ ─ Materiali da includere ───────────────────────────────────── │
│ [x] [Link2]    Trailer v2 · link                               │
│ [x] [Paperclip] Dossier v3 · dossier.pdf · 2,4 MB              │
│ [ ] [Paperclip] Foto di scena v1 · foto.png · 6,1 MB           │
│ [!] «Scheda tecnica»: nessuna versione approvata  [Vai a Materiali] │
│ Allegati: 2 file · 8,5 MB di 20 MB                             │
│ [Copia testo]  [Prepara email (.eml)]               [Chiudi]   │
└────────────────────────────────────────────────────────────────┘
oltre limite: [Alert warn] Gli allegati pesano 23 MB: il limite è 20 MB. Deseleziona un file o invialo come link.
              [Prepara email (.eml)] disabilitato (aria-disabled + testo associato via aria-describedby)
```
```ts
interface AttachmentCandidate {
  materialId: string; name: string; version: number; kind: AttachmentKind;
  source: 'link' | 'file'; fileName?: string; size?: number; url?: string;
}
interface AttachmentCandidateListProps {
  candidates: AttachmentCandidate[]; selectedIds: string[];
  warnings: { kind: AttachmentKind | string; message: string }[];
  maxBytes: number;                          // 20 * 1024 * 1024
  onToggle: (id: string, on: boolean) => void; loading?: boolean;
}
```
- Candidati: solo visibilità Condivisibile e versione approvata, pre-selezionati. I link entrano nel testo tramite `{{materiali}}`; i file diventano allegati .eml. Il totale conta solo i file selezionati; se sono 0 il totale si nasconde.
- Avvisi per tipo scelto dal modello senza versione approvata: `Alert warn` (icona `TriangleAlert`), non bloccano.
- "Prepara email (.eml)": `Button primary` con `Download`; in corso `Spinner` + "Preparazione…"; ok Toast "Bozza scaricata: aprila con il tuo programma di posta" + `role=status`; errore server `Alert danger` + Riprova. "Copia testo" resta invariato (secondario).
- Stati: caricamento candidati (`Skeleton` 3 righe); nessun candidato `EmptyState compact` "Nessun materiale condivisibile per questo modello"; file sparito lato server → riga con `Alert danger` e checkbox disabilitata.
- Dopo il download riga `text-caption`: "Hai inviato l'email? Registra come inviata" (flusso esistente 9.6).

## 5. Accessibilità (WCAG 2.1 AA) — A11Y: PASSA con attenzioni
- Input file: `<input type="file">` reale, visivamente nascosto con `sr-only` (non `display:none`), associato a `<label>`; il `Button` "Scegli un file" lo attiva e mostra focus ring; `accept` + testo vincoli collegato via `aria-describedby`. Dopo selezione il focus resta sul pulsante; dopo "Rimuovi" torna a "Scegli un file"; dopo errore il focus va sull'Alert (`tabIndex=-1`) solo su invio form, altrimenti non si sposta.
- Live region unica `role="status"` (`aria-live="polite"`) per "Caricamento…", "File caricato", "Totale allegati: 8,5 MB"; errori in `role="alert"`. Il totale si annuncia con debounce, non a ogni checkbox.
- Pulsante `.eml` disabilitato: spiegazione visibile (non solo tooltip) e `aria-describedby`; preferire `aria-disabled` per restare focalizzabile.
- Icone link/file decorative (`aria-hidden`) con testo "Link"/"File"; `IconButton` con `label` ("Scarica {nome file}", "Rimuovi {nome file}").
- Contrasto: riuso coppie `tokens.md` (warn/danger-text su soft >= 4.5:1, bordi UI >= 3:1). Target >= 40px mobile.
- `prefers-reduced-motion`: spinner statico/ridotto come `Spinner` esistente, nessuna animazione aggiuntiva.
- Ordine di lettura: avviso "nessun invio" prima delle azioni; checkbox con label = nome + versione + tipo + dimensione.

## 6. Decisioni chiave per frontend-dev
1. Un solo `FileUploadField` riusabile, controllato dal form; upload immediato al submit del dialog o subito (a scelta backend: se subito, `uploading` blocca Salva).
2. Validazione "link o file" lato client e server; messaggi in italiano come da mockup.
3. Limiti: 15 MB per file (upload), 20 MB totale allegati .eml; costanti in un unico modulo condiviso.
4. `{{materiali}}` va aggiunto all'elenco chiuso delle variabili (altrimenti "variabile sconosciuta").
5. Nessun pulsante "Invia": copy esplicita in alto al dialog.
6. Download file via link autenticato (`Button as a` con `download`), non `window.open` su URL pubblico.
