# Filtro Attoriale + Bandi Internazionali — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Escludere di default i casting non-attoriali (tipo `Altro`), filtrare i bandi per discipline attoriali, e aggiungere un sub-tab "Internazionali" in BandiPhase3.

**Architecture:** Tutto frontend-only tranne due micro-cambi backend (record C# + migration DB). Il filtro Altro usa il default state di `useFilters`. Il filtro bandi usa uno stato locale. I bandi internazionali vengono identificati client-side tramite join su `BandoSource.regione === 'International'`. Nuova migration aggiunge 4 fonti internazionali come P3 curated.

**Tech Stack:** React 18, TypeScript, Vite (frontend); .NET 9 Minimal API, EF Core (backend); PostgreSQL.

## Global Constraints

- Modifiche chirurgiche — nessun refactor globale.
- Nessun nuovo endpoint API.
- Il `reset()` dei filtri candidature ripristina il default senza `Altro`, non azzera tutto.
- Discipline attoriali = `'Teatro'` e `'Spettacolo'`. Escluse: `'Musica'` e `'Danza'`.
- Le fonti internazionali hanno `regione = 'International'` e `category = 'P3 - Associazioni e organismi curati'`.
- IDs migration partono da 101 (ultimi presenti: fino a 90 in `20260409170000_AddAllToscanaTheatres`).

---

## File Map

| File | Azione |
|------|--------|
| `frontend/src/hooks/useFilters.ts` | Cambia default + reset per escludere Altro |
| `frontend/src/pages/BandiPhase3.tsx` | Toggle attoriale + sub-tab Internazionali + form P3 checkbox |
| `frontend/src/api/castingApi.ts` | Aggiungi `regione?` a `createCuratedBandoSource` |
| `src/CastingRadar.Api/Endpoints/BandiEndpoints.cs` | Aggiungi `Regione?` a `CreateCuratedBandoSourceRequest` |
| `src/CastingRadar.Infrastructure/Persistence/Migrations/20260624100000_AddInternationalBandoSources.cs` | Crea — pre-seed 4 fonti internazionali |

---

### Task 1: Default filter — escludi `Altro` in candidature

**Files:**
- Modify: `frontend/src/hooks/useFilters.ts`

**Interfaces:**
- Produces: costante `ACTING_TYPES: CastingType[]` esportata da questo file; `reset()` ripristina `{ types: ACTING_TYPES }`

- [ ] **Step 1: Modifica `useFilters.ts`**

Sostituisci l'intero contenuto con:

```typescript
import { useState } from 'react';
import type { CastingType, FilterState, SourceRegion } from '../api/types';

export const ACTING_TYPES: CastingType[] = [
  'Film', 'TV', 'Teatro', 'Pubblicità', 'Cortometraggio', 'Internazionale',
];

const DEFAULT_FILTER: FilterState = { types: ACTING_TYPES };

export function useFilters(initial?: FilterState) {
  const [filter, setFilter] = useState<FilterState>(initial ?? DEFAULT_FILTER);

  const setKeywords = (keywords: string) => setFilter(f => ({ ...f, keywords: keywords || undefined }));
  const toggleType = (type: CastingType) => setFilter(f => {
    const types = f.types ?? [];
    return { ...f, types: types.includes(type) ? types.filter(t => t !== type) : [...types, type] };
  });
  const toggleRegion = (region: SourceRegion) => setFilter(f => {
    const regions = f.regions ?? [];
    return { ...f, regions: regions.includes(region) ? regions.filter(r => r !== region) : [...regions, region] };
  });
  const setOnlyPaid = (onlyPaid: boolean) => setFilter(f => ({ ...f, onlyPaid }));
  const toggleShowHidden = () => setFilter(f => ({ ...f, showHidden: !f.showHidden }));
  const reset = () => setFilter(DEFAULT_FILTER);

  return { filter, setKeywords, toggleType, toggleRegion, setOnlyPaid, toggleShowHidden, reset };
}
```

- [ ] **Step 2: Verifica visiva**

Avvia frontend (`npm run dev` da `frontend/`). Apri Dashboard: i tipi Film/TV/Teatro/Pubblicità/Cortometraggio/Internazionale devono essere evidenziati (golden border), `Altro` deve apparire non selezionato. Nessun casting di tipo `Altro` deve essere visibile. "Reimposta filtri" deve ripristinare lo stesso stato (non mostrare Altro).

- [ ] **Step 3: Commit**

```bash
git add frontend/src/hooks/useFilters.ts
git commit -m "feat: exclude 'Altro' castings by default in dashboard filter"
```

---

### Task 2: Bandi dashboard — toggle "Solo attoriali"

**Files:**
- Modify: `frontend/src/pages/BandiPhase3.tsx` (solo la sezione state + filteredBandi + UI filtri)

**Interfaces:**
- Consumes: nessuna dipendenza da Task 1
- Produces: `onlyActorial` state e logica filtro visibili nella UI BandiPhase3

- [ ] **Step 1: Aggiungi stato `onlyActorial`**

In `BandiPhase3.tsx`, nel blocco `// Filters (dashboard)` (intorno a riga 83), aggiungi dopo `const [userStatusFilter, setUserStatusFilter] = useState<UserStatusFilter>('all');`:

```typescript
const [onlyActorial, setOnlyActorial] = useState(true);
```

- [ ] **Step 2: Aggiungi condizione in `filteredBandi`**

In `BandiPhase3.tsx`, nella pipeline `filteredBandi` (intorno a riga 159), aggiungi come prima condizione nel `.filter()` — subito dopo `const filteredBandi = [...bandi]`:

```typescript
.filter(b => {
  // Solo attoriali: escludi Musica e Danza
  if (onlyActorial && (b.discipline === 'Musica' || b.discipline === 'Danza')) return false;
  // ... resto delle condizioni esistenti
```

La riga da inserire è:
```typescript
if (onlyActorial && (b.discipline === 'Musica' || b.discipline === 'Danza')) return false;
```
Inseriscila come prima `if` nel blocco `.filter(b => {` esistente, prima del controllo sulla ricerca testuale.

- [ ] **Step 3: Aggiungi checkbox nella UI filtri**

In `BandiPhase3.tsx`, nella sezione `{/* Filters */}` (intorno a riga 411), nel `<div className="mt-3 flex flex-wrap items-center gap-3">` che contiene già "Solo pubblici" e il bottone "Reset filtri", aggiungi:

```tsx
<label className="inline-flex items-center gap-2 rounded-lg border border-[#262626] bg-[#101010] px-3 py-2 text-sm text-[#d0d0d0]">
  <input type="checkbox" checked={onlyActorial} onChange={e => setOnlyActorial(e.target.checked)} className="accent-[#d4af37]" />
  Solo attoriali
</label>
```

Posizionalo prima del checkbox "Solo pubblici".

- [ ] **Step 4: Aggiungi reset per `onlyActorial` nel bottone Reset filtri**

Trova il bottone "Reset filtri" (intorno a riga 470) e aggiungi `setOnlyActorial(true)` nell'`onClick`:

```tsx
onClick={() => {
  setSearch(''); setSourceFilter('all'); setIssuerTypeFilter('all');
  setDisciplineFilter('all'); setStatusFilter('all'); setSortMode('recent');
  setConfidenceFilter('all'); setOnlyPublic(false); setUserStatusFilter('all');
  setOnlyActorial(true);
}}
```

- [ ] **Step 5: Verifica visiva**

Apri tab Bandi → Dashboard. I bandi con discipline Musica/Danza non devono comparire. Il checkbox "Solo attoriali" deve essere checked. Toggling off deve mostrare anche i bandi musicali. Reset deve rimettere checked.

- [ ] **Step 6: Commit**

```bash
git add frontend/src/pages/BandiPhase3.tsx
git commit -m "feat: add 'solo attoriali' toggle in bandi dashboard, exclude Musica/Danza by default"
```

---

### Task 3: Bandi — sub-tab "Internazionali"

**Files:**
- Modify: `frontend/src/pages/BandiPhase3.tsx`

**Interfaces:**
- Consumes: `sources: BandoSource[]` già caricato nel componente; `bandi: Bando[]` già caricato
- Produces: sub-tab "Internazionali" visibile nella barra nav; lista bandi filtrata per fonte internazionale

- [ ] **Step 1: Aggiungi `'internazionali'` al tipo `BandiTab`**

In `BandiPhase3.tsx` riga ~17:

```typescript
type BandiTab = 'dashboard' | 'contatti' | 'impostazioni' | 'internazionali';
```

- [ ] **Step 2: Aggiungi sub-tab button nella nav bar**

Nella `<div className="flex gap-0.5">` della sub-tab bar (riga ~346), aggiungi il bottone per `'internazionali'` dopo `'dashboard'`:

```tsx
{(['dashboard', 'internazionali', 'contatti', 'impostazioni'] as BandiTab[]).map(t => (
  <button
    key={t}
    type="button"
    onClick={() => setBandiTab(t)}
    className={`px-4 py-2.5 text-sm font-medium capitalize transition-colors border-b-2 -mb-px ${
      bandiTab === t
        ? 'border-[#d4af37] text-[#f3d67a]'
        : 'border-transparent text-[#555] hover:text-[#999]'
    }`}
  >
    {t === 'dashboard' ? 'Dashboard' : t === 'internazionali' ? '🌍 Internazionali' : t === 'contatti' ? 'Contatti' : 'Impostazioni'}
  </button>
))}
```

Questo sostituisce il map esistente.

- [ ] **Step 3: Calcola `internationalSourceNames` come derived value**

Dopo le linee dei `const sourceOptions`, `const issuerTypeOptions`, ecc. (intorno a riga 151), aggiungi:

```typescript
const internationalSourceNames = new Set(
  sources.filter(s => s.regione === 'International').map(s => s.name)
);
const internationalBandi = bandi.filter(b => internationalSourceNames.has(b.sourceName));
```

- [ ] **Step 4: Aggiungi sezione `{/* ── INTERNAZIONALI ── */}`**

Dopo il blocco `{/* ── DASHBOARD ── */}` e prima di `{/* ── CONTATTI ── */}`, aggiungi:

```tsx
{/* ── INTERNAZIONALI ── */}
{bandiTab === 'internazionali' && (
  <div className="p-6 flex flex-col gap-5">
    {/* Header */}
    <section className="grid grid-cols-2 gap-3 md:grid-cols-3">
      <div className="rounded-xl border border-[#1e1e1e] bg-[#141414] p-4">
        <p className="text-[10px] uppercase tracking-[0.16em] text-[#666]">Bandi internazionali</p>
        <p className="mt-1 text-2xl font-semibold text-[#f5f5f5]">{internationalBandi.length}</p>
      </div>
      <div className="rounded-xl border border-emerald-800/30 bg-[#0d1a12] p-4">
        <p className="text-[10px] uppercase tracking-[0.16em] text-emerald-600">Considerati</p>
        <p className="mt-1 text-2xl font-semibold text-emerald-300">{internationalBandi.filter(b => b.userStatus === 'Considerato').length}</p>
      </div>
      <div className="rounded-xl border border-sky-900/30 bg-[#0d1322] p-4">
        <p className="text-[10px] uppercase tracking-[0.16em] text-sky-600">Fonti attive</p>
        <p className="mt-1 text-2xl font-semibold text-sky-300">{internationalSourceNames.size}</p>
      </div>
    </section>

    {/* Note lingua */}
    <div className="rounded-lg border border-sky-900/30 bg-sky-900/10 px-4 py-3 text-xs text-sky-300">
      🌍 I bandi internazionali sono pubblicati in lingua originale (inglese, francese, ecc.).
    </div>

    {/* Lista */}
    <section className="rounded-xl border border-[#1e1e1e] bg-[#141414] p-5">
      <div className="mb-4 flex items-center justify-between">
        <h3 className="text-xs font-semibold uppercase tracking-wider text-[#555]">Archivio internazionale</h3>
        <p className="text-xs text-[#777]">{internationalBandi.length} risultati</p>
      </div>
      {internationalBandi.length === 0 ? (
        <div className="rounded-xl border border-dashed border-[#2a2a2a] bg-[#101010] px-4 py-6">
          <p className="text-sm font-semibold text-[#f5f5f5]">Nessun bando internazionale</p>
          <p className="mt-1 text-sm text-[#7a7a7a]">Aggiungi fonti internazionali in Impostazioni → P3 (checkbox Internazionale), poi esegui lo scrape.</p>
        </div>
      ) : (
        <div className="flex flex-col gap-3">
          {[...internationalBandi]
            .sort((a, b) => new Date(b.publishedAt ?? b.createdAt).getTime() - new Date(a.publishedAt ?? a.createdAt).getTime())
            .map(bando => (
              <div
                key={bando.id}
                role="button"
                tabIndex={0}
                onClick={() => setSelectedBandoId(bando.id)}
                onKeyDown={e => { if (e.key === 'Enter' || e.key === ' ') setSelectedBandoId(bando.id); }}
                className={`w-full rounded-xl border px-4 py-4 text-left transition cursor-pointer ${
                  selectedBandoId === bando.id
                    ? 'border-[#d4af37]/40 bg-[#15120a]'
                    : bando.userStatus === 'Escluso'
                      ? 'border-[#1e1010] bg-[#0d0808] opacity-50 hover:opacity-70'
                      : bando.userStatus === 'Considerato'
                        ? 'border-emerald-800/40 bg-[#0a110e] hover:border-emerald-700/50'
                        : 'border-[#222] bg-[#101010] hover:border-[#343434]'
                }`}
              >
                <div className="flex items-start justify-between gap-4">
                  <div className="min-w-0 flex-1">
                    <div className="flex items-center gap-2 flex-wrap">
                      <span className="text-[10px] rounded-full border border-sky-800/40 bg-sky-900/20 px-1.5 py-0.5 text-sky-300">🌍 Int'l</span>
                      <p className="text-sm font-semibold text-[#f5f5f5]">{bando.title}</p>
                      {bando.sourceUrl && (
                        <a
                          href={bando.sourceUrl}
                          target="_blank"
                          rel="noreferrer"
                          onClick={e => e.stopPropagation()}
                          className="flex-shrink-0 rounded border border-[#333] bg-[#1a1a1a] px-1.5 py-0.5 text-[10px] text-[#aaa] hover:border-[#d4af37]/50 hover:text-[#f3d67a] transition-colors whitespace-nowrap"
                        >
                          ↗ pagina
                        </a>
                      )}
                    </div>
                    <p className="mt-0.5 text-xs text-[#8a8a8a]">{bando.issuerName} — {bando.sourceName}</p>
                    <p className="mt-2 text-xs text-[#9a9a9a]">{getPreview(bando.bodyText)}</p>
                  </div>
                  <div className={`min-w-[100px] rounded-xl border px-3 py-2 text-right flex-shrink-0 ${getDeadlineTone(bando.deadline)}`}>
                    <p className="text-[10px] uppercase tracking-[0.14em]">Scadenza</p>
                    <p className="mt-1 text-xs font-semibold">{formatDate(bando.deadline)}</p>
                  </div>
                </div>
                <div className="mt-3 flex flex-wrap gap-1.5 text-[11px]">
                  <span className={`rounded-md border px-2 py-0.5 ${getStatusTone(bando.status)}`}>{bando.status}</span>
                  {bando.discipline && <span className="rounded-md border border-sky-900/40 bg-sky-900/20 px-2 py-0.5 text-sky-200">{bando.discipline}</span>}
                  {bando.userStatus === 'Considerato' && <span className="rounded-md border border-emerald-700/40 bg-emerald-900/20 px-2 py-0.5 text-emerald-300">✓ Considerato</span>}
                  {bando.userStatus === 'Escluso' && <span className="rounded-md border border-red-800/40 bg-red-900/20 px-2 py-0.5 text-red-300">✕ Escluso</span>}
                </div>
              </div>
            ))}
        </div>
      )}
    </section>
  </div>
)}
```

Il `selectedBando` detail popup già esistente funziona perché usa `selectedBandoId` globale, che viene settato anche dal click sulle card internazionali.

- [ ] **Step 5: Verifica visiva**

Apri tab Bandi → sub-tab "🌍 Internazionali". Deve mostrare 0 risultati con messaggio che invita ad aggiungere fonti. Il popup dettaglio deve funzionare se ci sono bandi. Tornare a Dashboard: comportamento invariato.

- [ ] **Step 6: Commit**

```bash
git add frontend/src/pages/BandiPhase3.tsx
git commit -m "feat: add 'Internazionali' sub-tab in bandi, filtered by source regione=International"
```

---

### Task 4: Form P3 — checkbox "Fonte internazionale"

**Files:**
- Modify: `frontend/src/pages/BandiPhase3.tsx`

**Interfaces:**
- Consumes: `castingApi.createCuratedBandoSource` con `regione?` (Task 6 aggiunge questo param)
- Produces: stato `curatedInternazionale`, passato come `regione` nella chiamata API

- [ ] **Step 1: Aggiungi stato `curatedInternazionale`**

Nel blocco stato "Sources (impostazioni)" (intorno a riga 99), dopo `const [savingCurated, setSavingCurated] = useState(false);`:

```typescript
const [curatedInternazionale, setCuratedInternazionale] = useState(false);
```

- [ ] **Step 2: Aggiorna `handleCreateCuratedSource`**

Trova la chiamata `castingApi.createCuratedBandoSource` (intorno a riga 280):

```typescript
await castingApi.createCuratedBandoSource({
  name: curatedName.trim(),
  baseUrl: curatedBaseUrl.trim(),
  priority: 20,
  isOfficial: false,
});
```

Sostituisci con:

```typescript
await castingApi.createCuratedBandoSource({
  name: curatedName.trim(),
  baseUrl: curatedBaseUrl.trim(),
  priority: 20,
  isOfficial: false,
  regione: curatedInternazionale ? 'International' : undefined,
});
```

E dopo `setCuratedName(''); setCuratedBaseUrl('');` aggiungi `setCuratedInternazionale(false);`.

- [ ] **Step 3: Aggiungi checkbox nel form P3**

Nel form "Aggiungi fonte curata P3" (sezione Impostazioni, intorno a riga 821), nel `<div className="mt-3 grid ...">` che contiene i due input e il bottone, aggiungi una quarta riga sotto il grid:

```tsx
<label className="inline-flex items-center gap-2 mt-1 text-sm text-[#9fb9a8]">
  <input
    type="checkbox"
    checked={curatedInternazionale}
    onChange={e => setCuratedInternazionale(e.target.checked)}
    className="accent-[#d4af37]"
  />
  Fonte internazionale (regione = "International")
</label>
```

- [ ] **Step 4: Verifica visiva**

In Impostazioni → form P3: deve apparire il checkbox. Aggiungendo una fonte con checkbox checked, la fonte deve apparire con `regione = International` nella lista (visibile nel campo "Regione" mostrato accanto alla fonte).

- [ ] **Step 5: Commit** (parziale — Task 6 completa la chain)

```bash
git add frontend/src/pages/BandiPhase3.tsx
git commit -m "feat: add 'internazionale' checkbox in P3 curated source form"
```

---

### Task 5: Backend — `CreateCuratedBandoSourceRequest` + `Regione`

**Files:**
- Modify: `src/CastingRadar.Api/Endpoints/BandiEndpoints.cs`

**Interfaces:**
- Produces: `POST /api/bandi/sources/curated` ora accetta `regione?: string` nel body JSON e lo passa a `BandoSource.Create`

- [ ] **Step 1: Aggiungi `Regione` al record request**

In `BandiEndpoints.cs` riga ~270:

```csharp
public record CreateCuratedBandoSourceRequest(
    string Name,
    string BaseUrl,
    int? Priority,
    bool? IsOfficial,
    string? Regione);
```

- [ ] **Step 2: Passa `regione` a `BandoSource.Create`**

Nell'handler `MapPost("/sources/curated"`, trova il `BandoSource.Create(...)` call (intorno a riga 136) e aggiungi il parametro `regione`:

```csharp
var source = BandoSource.Create(
    name: request.Name.Trim(),
    category: "P3 - Associazioni e organismi curati",
    baseUrl: request.BaseUrl.Trim(),
    priority: request.Priority is > 15 ? request.Priority.Value : 20,
    isOfficial: request.IsOfficial ?? false,
    isEnabled: true,
    regione: request.Regione?.Trim());
```

- [ ] **Step 3: Build**

```bash
dotnet build src/CastingRadar.Api/CastingRadar.Api.csproj
```

Expected: `Build succeeded. 0 Error(s)`

- [ ] **Step 4: Commit**

```bash
git add src/CastingRadar.Api/Endpoints/BandiEndpoints.cs
git commit -m "feat: accept regione in CreateCuratedBandoSourceRequest endpoint"
```

---

### Task 6: Frontend API — `regione` in `createCuratedBandoSource`

**Files:**
- Modify: `frontend/src/api/castingApi.ts`

**Interfaces:**
- Produces: `createCuratedBandoSource` accetta `regione?: string` e lo include nel JSON body

- [ ] **Step 1: Aggiungi `regione?` al tipo parametro**

In `castingApi.ts` riga ~156:

```typescript
createCuratedBandoSource(data: { name: string; baseUrl: string; priority?: number; isOfficial?: boolean; regione?: string }): Promise<BandoSource> {
  return request<BandoSource>('/bandi/sources/curated', {
    method: 'POST',
    body: JSON.stringify(data),
  });
},
```

Nessun cambio al body — `JSON.stringify(data)` già include `regione` se presente.

- [ ] **Step 2: Verifica TypeScript**

```bash
cd frontend && npx tsc --noEmit
```

Expected: nessun errore.

- [ ] **Step 3: Commit**

```bash
git add frontend/src/api/castingApi.ts
git commit -m "feat: add regione param to createCuratedBandoSource API call"
```

---

### Task 7: Migration — pre-seed 4 fonti internazionali

**Files:**
- Create: `src/CastingRadar.Infrastructure/Persistence/Migrations/20260624100000_AddInternationalBandoSources.cs`

**Interfaces:**
- Produces: 4 righe in `BandoSources` con `regione = 'International'`, IDs 101–104

- [ ] **Step 1: Crea il file migration**

```csharp
using CastingRadar.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastingRadar.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(CastingRadarDbContext))]
    [Migration("20260624100000_AddInternationalBandoSources")]
    public partial class AddInternationalBandoSources : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
INSERT INTO ""BandoSources"" (""Id"", ""Name"", ""Category"", ""BaseUrl"", ""Priority"", ""IsOfficial"", ""IsEnabled"", ""Regione"", ""LastRunFound"", ""LastRunEligible"", ""LastRunNew"")
VALUES
(101, 'Creative Europe MEDIA',  'P3 - Associazioni e organismi curati', 'https://culture.ec.europa.eu/calls',                   20, false, true, 'International', 0, 0, 0),
(102, 'ResArtis',               'P3 - Associazioni e organismi curati', 'https://resartis.org/opportunities/',                  20, false, true, 'International', 0, 0, 0),
(103, 'IETM',                   'P3 - Associazioni e organismi curati', 'https://www.ietm.org/en/opportunities',                20, false, true, 'International', 0, 0, 0),
(104, 'Eurimages',              'P3 - Associazioni e organismi curati', 'https://www.coe.int/en/web/eurimages/calls-for-proposals', 20, false, true, 'International', 0, 0, 0)
ON CONFLICT (""Id"") DO NOTHING;
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DELETE FROM ""BandoSources"" WHERE ""Id"" IN (101, 102, 103, 104);");
        }
    }
}
```

- [ ] **Step 2: Aggiorna `CastingRadarDbContextModelSnapshot.cs`**

Non è richiesta modifica manuale — EF Core aggiorna il snapshot solo quando si usa `dotnet ef migrations add`. Poiché creiamo la migration manualmente (stessa convenzione degli altri file nel progetto), il snapshot non va toccato. La migration viene applicata al prossimo startup (`app.MigrateAsync()`).

- [ ] **Step 3: Build**

```bash
dotnet build src/CastingRadar.Infrastructure/CastingRadar.Infrastructure.csproj
```

Expected: `Build succeeded. 0 Error(s)`

- [ ] **Step 4: Test applicazione migration**

Avvia il backend. Nei log di startup deve apparire `Applying migration '20260624100000_AddInternationalBandoSources'`. Nel tab Impostazioni → Registry fonti, le 4 nuove fonti devono comparire con regione "International".

- [ ] **Step 5: Commit**

```bash
git add src/CastingRadar.Infrastructure/Persistence/Migrations/20260624100000_AddInternationalBandoSources.cs
git commit -m "feat: seed 4 international bando sources (Creative Europe, ResArtis, IETM, Eurimages)"
```

---

## Self-Review

**Spec coverage:**
- ✅ Candidature: Altro escluso di default (Task 1)
- ✅ Bandi: toggle solo attoriali, escludi Musica e Danza (Task 2)
- ✅ Internazionali: sub-tab (Task 3), join client-side su regione=International
- ✅ Form P3 checkbox (Task 4), backend record (Task 5), API TS (Task 6)
- ✅ Pre-seed 4 fonti (Task 7)
- ✅ Badge 🌍 su card internazionali (Task 3 Step 4)
- ✅ Nota "in lingua originale" (Task 3 Step 4)

**Placeholder scan:** Nessun TBD, nessun "handle edge cases" generico. Ogni step ha codice esplicito.

**Type consistency:**
- `internationalSourceNames`: `Set<string>` — usato correttamente con `.has()`
- `internationalBandi`: `Bando[]` — usa lo stesso tipo esistente
- `curatedInternazionale`: `boolean` — passato come `regione: curatedInternazionale ? 'International' : undefined`
- `createCuratedBandoSource` ora riceve `regione?: string` — il JSON.stringify lo include automaticamente
- `CreateCuratedBandoSourceRequest` ha `string? Regione` — naming C# PascalCase ✓
