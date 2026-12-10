# CastingRadar

Aggregatore automatico di bandi di casting per attrici italiane. Aggrega da 7 fonti italiane e internazionali, deduplica, filtra per profilo e notifica via Telegram.

## Stack

- **Backend**: .NET 9, ASP.NET Core Minimal API
- **Worker**: BackgroundService con PeriodicTimer (ogni 6 ore)
- **Scraping**: AngleSharp + HttpClient con Polly (retry + circuit breaker)
- **Database**: SQLite (dev) / PostgreSQL (prod) tramite Entity Framework Core 9
- **Notifiche**: Telegram Bot API
- **Frontend**: React 18 + TypeScript + TailwindCSS (Vite)

## Funzionalità

- **Casting e bandi**: aggregazione, deduplica, filtro per profilo e notifiche Telegram.
- **Connettori dati**: livello unico di fonti (`DataSources`) con schedulazione per fonte nel Worker, rispetto di robots.txt e User-Agent, licenze e provenienza dei dati, stato di salute e run manuale dalla pagina **Fonti dati** (`/fonti`). Fonti attive: ANAC (PVL, CIG, stazioni appaltanti), EU SEDIA, TED, Incentivi Italia, Giovanisì, OpenCoesione, import CKAN, monitor delle call ricorrenti.
- **CRM Distribuzione** (Fase 1 e 2): pipeline a 12 fasi, attività "Da fare" con follow-up suggeriti, proposte economiche versionate, date e repliche con calendario (import/export `.ics` e feed con link segreto), materiali come link, email IMAP in sola lettura, report ed export CSV. Nessun invio automatico.
- **Autenticazione**: chiave API (`X-Api-Key`) oggi attiva; Keycloak con ruolo `castingradar-admin` predisposto ma da attivare.

## Documentazione

| Documento | Contenuto |
|---|---|
| [Deploy su homelab](docs/operations/deploy-homelab.md) | Variabili d'ambiente, avvio, backup, rotazione chiave API, Keycloak |
| [Fonti dati](docs/operations/fonti-dati.md) | Tabella delle fonti, licenze, run manuale, lettura dello stato |
| [Guida al CRM Distribuzione](docs/user/crm-distribuzione.md) | Guida utente in italiano |
| [Progetto tecnico dei connettori](docs/analysis/connectors-design.md) | Design del livello connettori |
| [Contratto API CRM Fase 2](docs/analysis/crm-fase2-api.md) | Endpoint e DTO del CRM |

## Prerequisiti

- [.NET 9 SDK](https://dotnet.microsoft.com/download)
- [Node.js 20+](https://nodejs.org/) (per il frontend)
- Docker + Docker Compose (opzionale, per produzione e debug containerizzato)

---

## Avvio locale (sviluppo senza Docker)

### 1. Ripristina dipendenze

```bash
dotnet restore CastingRadar.slnx
cd frontend && npm install && cd ..
```

### 2. Avvia il backend

```bash
dotnet run --project src/CastingRadar.Api
# API disponibile su http://localhost:5050
# Il database SQLite (castingradar.db) viene creato automaticamente
```

### 3. Avvia il frontend (terminale separato)

```bash
cd frontend
npm run dev
# App disponibile su http://localhost:5173
# Le chiamate /api/* sono proxate automaticamente verso http://localhost:5050
```

### 4. Build frontend per produzione embedded

```bash
cd frontend
npm run build
# Output in src/CastingRadar.Api/wwwroot/
# Dopo la build, dotnet run serve anche la SPA su http://localhost:5050
```

---

## Docker Compose — Produzione

Esegui **solo** con `docker-compose.yml`. Usa immagini Release ottimizzate, nessuna porta di debug esposta.

### 1. Crea il file `.env`

```bash
cp .env.example .env   # se esiste, altrimenti crea manualmente
```

```env
TELEGRAM_BOT_TOKEN=123456:ABC-DEF...
TELEGRAM_CHAT_ID=123456789
POSTGRES_PASSWORD=password_sicura
# Chiave API obbligatoria: header X-Api-Key su tutte le rotte /api (Keycloak da attivare: vedi docs/operations/deploy-homelab.md, con Keycloak la chiave non e' usata)
CASTINGRADAR_API_KEY=chiave_lunga_casuale
# Base URL pubblico del link segreto del feed .ics (App__PublicBaseUrl), facoltativa:
# docker-compose.yml non la inoltra, va aggiunta con un override (vedi docs/operations/deploy-homelab.md)
# App__PublicBaseUrl=https://tuodominio
```

### 2. Avvia lo stack

```bash
docker compose up -d
```

```
Servizi avviati:
  db       → PostgreSQL 16 (interno, non esposto)
  api      → http://localhost:5050
  worker   → background scraper (nessuna porta)
```

### 3. Comandi utili

```bash
# Visualizza i log in tempo reale
docker compose logs -f

# Log solo dell'API
docker compose logs -f api

# Ferma tutto
docker compose down

# Ferma e rimuove anche i volumi (attenzione: cancella il DB)
docker compose down -v
```

---

## Docker Compose — Debug

Esegui con **entrambi** i file sovrapposti: `docker-compose.yml` + `docker-compose.debug.yml`.
Il secondo file fa override del primo aggiungendo strumenti di debug senza modificare il compose di produzione.

> Per i dettagli completi (porte, comandi attach, variabili) vedi [debug.md](debug.md).

### 1. Avvia lo stack di debug

```bash
docker compose -f docker-compose.yml -f docker-compose.debug.yml up -d
```

```
Servizi avviati:
  db          → PostgreSQL 16 (porta 5432 esposta per DBeaver/psql)
  api         → http://localhost:5050  (dotnet watch, sorgenti montati)
  api         → porta 2222             (VSDBG remote attach)
  worker      → porta 2223             (VSDBG remote attach)
  adminer     → http://localhost:8090  (GUI database, tema dark)
  vsdbg-installer → sidecar, installa il debugger e si chiude
```

### 2. Ferma lo stack di debug

```bash
docker compose -f docker-compose.yml -f docker-compose.debug.yml down
```

### 3. Rebuild dopo modifiche ai `.csproj` o ai Dockerfile

```bash
docker compose -f docker-compose.yml -f docker-compose.debug.yml up -d --build
```

---

## Configurazione Telegram

1. Crea un bot con [@BotFather](https://t.me/BotFather) → ottieni il **Bot Token**
2. Invia un messaggio al bot, poi usa [@userinfobot](https://t.me/userinfobot) → ottieni il **Chat ID**
3. Imposta i valori nel file `.env` oppure dalla pagina **Impostazioni** nell'app

---

## Test

```bash
dotnet test CastingRadar.slnx
```

---

## API endpoints

| Metodo | Path | Descrizione |
|--------|------|-------------|
| GET | `/api/castings` | Lista casting (filtri: keywords, types, regions, onlyPaid, gender) |
| GET | `/api/castings/{id}` | Dettaglio casting |
| POST | `/api/castings/{id}/favorite` | Toggle preferito |
| POST | `/api/castings/{id}/applied` | Segna come candidata |
| GET | `/api/sources` | Stato delle fonti |
| POST | `/api/sources/scrape-all` | Trigger scraping manuale (rate limit: 3/10min) |
| POST | `/api/sources/{name}/scrape` | Scraping di una singola fonte |
| GET | `/api/profile` | Profilo utente |
| PUT | `/api/profile` | Aggiorna preferenze |
| GET | `/api/stats` | Statistiche |
| GET | `/health` | Health check |

---

## Fonti supportate

| Fonte | Regione |
|-------|---------|
| Ticonsiglio | Italia |
| AttoriCasting | Italia |
| iMoviez | Italia |
| iCasting | Italia (tier gratuito) |
| CastingEProvini | Italia |
| Mandy | Europa |
| Backstage | Internazionale |
