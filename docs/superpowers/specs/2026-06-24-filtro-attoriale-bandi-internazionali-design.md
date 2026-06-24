# Filtro attoriale + Bandi internazionali

**Data:** 2026-06-24  
**Scope:** Frontend-only (+ migration DB per fonti int'l)

---

## Problema

1. **Candidature (Dashboard)**: mostra casting di ogni tipo incluso `Altro` (non attoriale).
2. **Bandi**: mostra tutti i bandi artistici senza distinguere attoriali da musicali/danza.
3. **Mancanza sezione internazionale**: nessuna visibilità su bandi/opportunità fuori Italia.

---

## Soluzione

### 1. Candidature — escludi `Altro` di default

**File:** `frontend/src/hooks/useFilters.ts`, `frontend/src/components/FilterPanel.tsx`

- `useFilters`: valore iniziale di `types` = `['Film','TV','Teatro','Pubblicità','Cortometraggio','Internazionale']` (tutti tranne `Altro`)
- Reset ripristina questi default (non svuota l'array)
- `FilterPanel`: aggiungi checkbox "Includi 'Altro'" — se checked, aggiunge `Altro` all'array; se unchecked, lo rimuove
- Nessun cambio backend — `getCastings` già passa `types[]` come query param

### 2. Bandi — toggle "Solo attoriali"

**File:** `frontend/src/pages/BandiPhase3.tsx`

- Nuovo state: `onlyActorial: boolean` default `true`
- Discipline che passano quando ON: `'Teatro'`, `'Spettacolo'` (fallback generico)
- Discipline escluse: `'Musica'`, `'Danza'`
- Implementazione in `filteredBandi`:
  ```ts
  if (onlyActorial && (b.discipline === 'Musica' || b.discipline === 'Danza')) return false;
  ```
- UI: checkbox "Solo attoriali" nel pannello filtri accanto a "Solo pubblici"

### 3. Bandi Internazionali — nuovo sub-tab

**File:** `frontend/src/pages/BandiPhase3.tsx`

- `BandiTab` aggiunge `'internazionali'`
- Sub-tab button aggiunto nella barra navigazione
- Filtraggio client-side: bandi dove `sources.find(s => s.name === b.sourceName)?.regione === 'International'`
- La tab mostra stesso layout card del dashboard, con badge "🌍" e nota "Contenuto in lingua originale"
- **Form P3**: aggiungi checkbox "Fonte internazionale" → se checked, `regione = 'International'` nella chiamata `createCuratedBandoSource`
- **API**: `createCuratedBandoSource` accetta `{ name, baseUrl, priority, isOfficial }` — aggiungere `regione?: string` sia in `castingApi.ts` che in `CreateCuratedBandoSourceRequest` (record C#) e passarlo a `BandoSource.Create` nell'endpoint (2 righe backend)

### 4. Pre-seed fonti internazionali

**File:** nuova migration EF Core

Fonti da aggiungere con `regione = 'International'`, `category = 'P3'`, `priority = 20`:

| Nome | URL |
|------|-----|
| Creative Europe MEDIA | https://culture.ec.europa.eu/calls |
| ResArtis | https://resartis.org/opportunities/ |
| IETM | https://www.ietm.org/en/opportunities |
| Eurimages | https://www.coe.int/en/web/eurimages/calls-for-proposals |

---

## Confini

- **Nessun cambio al backend API** (endpoint, handler, repository) — tutto front-end
- **Unica eccezione**: migration DB per fonti internazionali
- **Nessun campo nuovo** su `Bando` entity
- **Nessun nuovo scraper** — le fonti int'l usano il generic P3 curated scraper esistente

---

## File modificati

| File | Tipo cambio |
|------|-------------|
| `frontend/src/hooks/useFilters.ts` | Default types senza Altro |
| `frontend/src/components/FilterPanel.tsx` | Checkbox "Includi Altro" |
| `frontend/src/pages/BandiPhase3.tsx` | Toggle attoriale + sub-tab Internazionali + checkbox P3 form |
| `frontend/src/api/castingApi.ts` | `createCuratedBandoSource` aggiunge `regione` param |
| `frontend/src/api/types.ts` | (opzionale) aggiungi `regione?` a `createCuratedBandoSource` params |
| Nuova migration EF Core | Pre-seed 4 fonti internazionali |
