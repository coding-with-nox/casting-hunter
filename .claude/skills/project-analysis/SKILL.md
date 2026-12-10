---
name: project-analysis
description: >
  Usa questa skill per analizzare la struttura di un progetto esistente e produrre
  un file di analisi leggibile sia dagli agenti del team che dal product owner.
  Triggera quando: si avvia una nuova sessione su un progetto esistente, serve
  capire lo stato del progetto prima di pianificare, il software-architect viene
  chiamato per un'analisi, oppure mancano informazioni sulla struttura per
  pianificare una feature. Il file prodotto diventa il "contesto condiviso" del
  team per tutta la sessione.
---

# project-analysis — Skill di analisi struttura progetto

## 1. Scopo

Produce `docs/analysis/project-structure.md` che risponde a:
> **"Cosa fa questo progetto, com'è strutturato, e cosa manca per poter lavorarci?"**

Destinatari: gli agenti del team (che lo leggono a inizio sessione per
orientarsi senza rileggere tutto il codice) e il product owner (che vede lo
stato di salute del progetto e le lacune che richiedono una sua decisione).

## 2. Chi esegue e quando

Esecutore: `software-architect` — è l'unico agente con Read/Grep/Glob/Bash e il
ruolo per un'analisi trasversale.

Quando: inizio sessione su progetto esistente; prima di pianificare una
feature complessa; dopo un ciclo di sviluppo significativo; on demand
("analizza il progetto").

Se emergono gap informativi, l'agente NON inventa e NON lascia TODO
silenziosi: li mette in sezione 7 e l'orchestratore li porta al product
owner prima di assegnare task di sviluppo.

## 3. Processo di analisi

### Step 1 — Rileva gli stack e scansiona

Il progetto può avere più stack (qui: .NET in `src/` + React in `frontend/`). Analizzali tutti.

.NET:
```bash
find . -type f \( -name "*.cs" -o -name "*.csproj" -o -name "*.sln*" -o -name "*.json" -o -name "*.md" -o -name "Dockerfile" -o -name "docker-compose*.yml" \) | grep -v -E "/(bin|obj|node_modules|\.git|Migrations)/" | sort
find . -name "*.csproj" -not -path "*/node_modules/*" | xargs grep -H "PackageReference\|ProjectReference\|TargetFramework"
dotnet list CastingRadar.slnx package --vulnerable --include-transitive 2>/dev/null || true
find ./tests -name "*.cs" | wc -l
```

Node/React:
```bash
cat frontend/package.json
find frontend/src -type f | sort
(cd frontend && npm audit --omit=dev 2>/dev/null | tail -5) || true
```

Se uno stack non rientra in questi, segnalalo in sezione 7 invece di improvvisare
comandi non verificati.

### Step 2 — Lettura dei file chiave

1. `README.md` 2. `CLAUDE.md` e `CODEX_CONTEXT.md` 3. `CastingRadar.slnx` 4. ogni `*.csproj`
5. Entità in `src/CastingRadar.Domain/Entities` 6. Use case in `src/CastingRadar.Application/UseCases`
7. `src/CastingRadar.Api/Program.cs` 8. `src/CastingRadar.Api/Endpoints/*` 9. `appsettings.json`
(mai i file con segreti) 10. `frontend/src/App.tsx`, `frontend/src/api/*`.

### Step 3 — Gap

Ogni sezione non compilabile con certezza → `[GAP — vedi sezione 7]` + domanda
in sezione 7. Non inventare mai business context, obiettivi, stakeholder,
vincoli, decisioni architetturali non tracciate nel codice.

## 4. Struttura del file di output

Produci `docs/analysis/project-structure.md` con ESATTAMENTE queste sezioni
(non rinominarle — sono il riferimento condiviso del team):

```markdown
# Analisi struttura progetto — [Nome Progetto]
**Generato da:** software-architect (agente) · **Data analisi:** [YYYY-MM-DD]
**Versione analisi:** [1.0/1.1/2.0] · **Stato:** Completa / Parziale (gap — vedi §7)

## 1. Panoramica
### 1.1 Cosa fa il progetto
### 1.2 Stack tecnologico (tabella Componente | Tecnologia | Versione)
### 1.3 Architettura adottata

## 2. Struttura dei progetti
### 2.1 Mappa della solution
### 2.2 Grafo delle dipendenze
### 2.3 Deviazioni dall'architettura dichiarata

## 3. Modello di dominio
### 3.1 Entità principali (tabella)
### 3.2 Value Objects
### 3.3 Domain Events
### 3.4 Regole di business tracciate

## 4. Funzionalità implementate
### 4.1 Use Cases/Commands/Queries (tabella ID|Nome|Tipo|Stato|Test)
### 4.2 Endpoint API esposti (tabella Metodo|Path|Use Case|Auth)
### 4.3 Funzionalità mancanti o stub

## 5. Stato dei test
### 5.1 Copertura stimata
### 5.2 Gap di test critici

## 6. Valutazione di salute del progetto
### 6.1 Punti di forza ✅ (max 5)
### 6.2 Problemi critici 🔴
### 6.3 Miglioramenti consigliati 🟡
### 6.4 Debito tecnico noto 🟢

## 7. Domande per il product owner
(tabella # | Sezione in attesa | Domanda | Impatto se non risposta — o "Nessun gap rilevato. Analisi completa.")

## 8. Prossimi passi consigliati (lista ordinata per priorità)
```

## 5. Regole non negoziabili

1. Zero invenzioni: non deducibile da codice/README/config → GAP in sezione 7.
2. Zero valutazioni estetiche: ogni giudizio motivato con riferimento concreto
   (file, riga, pattern).
3. Aggiornamento incrementale: se il file esiste già, aggiorna solo le sezioni
   cambiate, incrementa la versione.
4. Sezione 7 con domande → l'orchestratore non assegna task di sviluppo finché
   non arrivano le risposte.
5. Formato tabellare per le liste strutturate.
