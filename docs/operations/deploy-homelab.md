# Deploy su homelab (Docker Compose)

Guida operativa per mettere in produzione CastingRadar con `docker-compose.yml`: tre servizi (`db`, `api`, `worker`) e tre volumi (`pgdata`, `dpkeys`, `scrapetmp`).

> **TODO: attivare Keycloak con ruolo `castingradar-admin`**
>
> Oggi l'accesso è protetto solo dalla chiave API (`CASTINGRADAR_API_KEY`). Keycloak è predisposto ma **non attivo**: serve un realm, un client con `audience` corretta, il ruolo `castingradar-admin` assegnato all'utente e le variabili `Keycloak__*` (vedi sotto). Finché non è fatto, chiunque conosca la chiave API può leggere e scrivere tutto.
> `[TODO: da validare con il product owner: data prevista, URL del realm Keycloak, utenti da abilitare]`

## 1. Prerequisiti

- Docker e Docker Compose v2 sull'host.
- Un file `.env` accanto a `docker-compose.yml` (non va in git).
- Porta `5050` dell'host libera (mappata su `8080` del container `api`).

## 2. Variabili d'ambiente

### Obbligatorie

Se mancano, `docker compose` si ferma con un messaggio esplicito.

| Variabile | A cosa serve |
|---|---|
| `POSTGRES_PASSWORD` | Password dell'utente `castingradar` di PostgreSQL. Usata da `db`, `api` e `worker`. |
| `CASTINGRADAR_API_KEY` | Chiave API: l'`api` la riceve come `Auth__ApiKey`. Il frontend la invia nell'header `X-Api-Key` su tutte le rotte `/api`. Usa un valore lungo e casuale. |

Per generare una chiave: `openssl rand -base64 32`.

### Opzionali

| Variabile | Dove | Effetto |
|---|---|---|
| `TELEGRAM_BOT_TOKEN`, `TELEGRAM_CHAT_ID` | `api`, `worker` | Notifiche Telegram. Vuote = notifiche disattivate. Sono già inoltrate dal compose. |
| `App__PublicBaseUrl` | `api` | Base URL pubblico usato per costruire il link segreto del feed calendario `.ics` (es. `https://castingradar.tuodominio.it`). Senza, il link usa lo schema e l'host della richiesta. |
| `Network__KnownProxies__0` (e `__1`, ...) | `api` | IP dei reverse proxy da cui fidarsi per `X-Forwarded-For` e `X-Forwarded-Proto`. |
| `Network__KnownNetworks__0` (e `__1`, ...) | `api` | Come sopra, in notazione CIDR (es. `172.18.0.0/16`). |
| `DataProtection__KeysPath` | `api`, `worker` | Cartella delle chiavi che cifrano la password IMAP. Nel compose vale `/keys`, montata dal volume `dpkeys` **condiviso da api e worker**. Non rimuovere il volume né dividerlo. |
| `Keycloak__Enabled`, `Keycloak__Authority`, `Keycloak__Audience`, `Keycloak__RequireHttps` | `api` | Autenticazione Keycloak (JWT). Vedi sezione 6. |

Note importanti:

- Il compose inoltra all'`api` le variabili `.env` `APP_PUBLIC_BASE_URL`, `KEYCLOAK_ENABLED`, `KEYCLOAK_AUTHORITY`, `KEYCLOAK_AUDIENCE`. Le righe `Network__*` sono commentate: per un reverse proxy usare un override.
- Con `Network__KnownProxies`/`KnownNetworks` vuoti, gli header `X-Forwarded-*` sono ignorati e il limite di tentativi falliti per IP vede solo l'IP del proxy.

Esempio `docker-compose.override.yml` (Compose lo carica da solo) per il reverse proxy:

```yaml
services:
  api:
    environment:
      Network__KnownProxies__0: "172.18.0.10"
      # Keycloak__RequireHttps: "true"   # quando Keycloak è attivo
```

Esempio `.env`:

```env
POSTGRES_PASSWORD=...
CASTINGRADAR_API_KEY=...
TELEGRAM_BOT_TOKEN=
TELEGRAM_CHAT_ID=
APP_PUBLIC_BASE_URL=
```

## 3. Avvio

```bash
docker compose up -d --build
docker compose ps            # db deve risultare healthy
docker compose logs -f api worker
```

Al primo avvio `api` applica le migrazioni e crea le fonti dati di serie (vedi [fonti-dati.md](fonti-dati.md)). Se compare nei log `Autenticazione DISATTIVATA`, né la chiave API né Keycloak sono configurati: correggi prima di esporre il servizio.

Verifiche rapide:

```bash
curl http://localhost:5050/api/health          # {"status":"ok"}
curl http://localhost:5050/api/auth/status     # {"mode":"apikey"}
```

Alla prima apertura dell'app nel browser compare la pagina `/accesso`: incolla `CASTINGRADAR_API_KEY`. La chiave resta nel browser (localStorage).

Aggiornamento: `git pull && docker compose up -d --build`. I volumi non vengono toccati.

> Non usare `docker compose down -v`: cancella database, chiavi e file temporanei.

## 4. Backup e ripristino

Due elementi da salvare **insieme**: il database e il volume `dpkeys`. Senza le chiavi, la password IMAP salvata nel database non è più decifrabile (andrebbe reinserita nelle Impostazioni).

I nomi reali dei volumi hanno come prefisso il nome del progetto Compose: controlla con `docker volume ls` (qui si assume `castingradar_`).

### Database

```bash
docker compose exec -T db pg_dump -U castingradar -Fc castingradar > backup-db-$(date +%F).dump
```

Ripristino (su stack con `db` attivo e database vuoto):

```bash
docker compose exec -T db pg_restore -U castingradar -d castingradar --clean --if-exists < backup-db-AAAA-MM-GG.dump
```

### Volume delle chiavi

```bash
docker run --rm -v castingradar_dpkeys:/keys:ro -v "$PWD":/backup alpine \
  tar czf /backup/backup-dpkeys-$(date +%F).tgz -C /keys .
```

Ripristino (con `api` e `worker` fermi):

```bash
docker compose stop api worker
docker run --rm -v castingradar_dpkeys:/keys -v "$PWD":/backup alpine \
  tar xzf /backup/backup-dpkeys-AAAA-MM-GG.tgz -C /keys
docker compose start api worker
```

Il volume `scrapetmp` contiene solo download temporanei (zip ANAC): non serve salvarlo. Il file di backup delle chiavi è un segreto: conservalo cifrato e separato dal dump del database.

`[TODO: da validare con il product owner: frequenza di backup, destinazione (NAS/cloud), tempo di conservazione]`

## 5. Rotazione della chiave API

1. Genera una nuova chiave e sostituisci `CASTINGRADAR_API_KEY` in `.env`.
2. Ricrea il solo servizio api: `docker compose up -d api`. Il `worker` non usa la chiave.
3. Il browser che invia la vecchia chiave riceve `401`, cancella la chiave salvata e torna a `/accesso`: inserisci la nuova.
4. Aggiorna eventuali script o strumenti che chiamano l'API con `X-Api-Key`.

Dieci risposte `401` dallo stesso IP in un minuto fanno rispondere `429` (con `Retry-After: 60`) a quell'IP. Attendi un minuto.

La rotazione **non** cambia il link segreto del calendario: quello si rigenera dall'app (Impostazioni, feed calendario) e invalida il precedente. Le uniche rotte raggiungibili senza chiave (solo in lettura) sono `/api/health`, `/api/auth/status` e il feed `.ics` con link segreto.

## 6. Keycloak (da attivare)

Comportamento già implementato nel codice:

- Con `Keycloak__Enabled=true` la chiave API **non è più usata**: le chiamate `/api` richiedono un token JWT valido (`Authority`, `Audience`).
- Le scritture (`POST`, `PUT`, `DELETE`, `PATCH`) sui gruppi protetti richiedono il ruolo `castingradar-admin`. Il ruolo è letto da `role`/`roles` o da `realm_access.roles` del token.

Passi da completare (non ancora eseguiti, vedi riquadro in cima):

1. Creare realm e client in Keycloak, con `audience` uguale a `Keycloak__Audience`.
2. Creare il ruolo `castingradar-admin` e assegnarlo agli utenti autorizzati.
3. Impostare in `.env` `KEYCLOAK_ENABLED=true`, `KEYCLOAK_AUTHORITY` e `KEYCLOAK_AUDIENCE`, poi ricreare `api`.
4. Verificare `curl .../api/auth/status` -> `{"mode":"keycloak"}`.

`[TODO: da validare con il product owner: gestione del login lato frontend con Keycloak (flusso e redirect) non documentata in questa guida]`

## 7. Problemi comuni

| Sintomo | Causa probabile |
|---|---|
| `POSTGRES_PASSWORD obbligatoria` all'avvio | Variabile mancante in `.env`. |
| App apre sempre `/accesso` | Chiave errata o cambiata: reinseriscila. |
| `429` su tutte le chiamate | Troppi `401` dal tuo IP: attendi un minuto. |
| Password IMAP da reinserire dopo un ripristino | Volume `dpkeys` non ripristinato insieme al database. |
| Run manuale che non parte | Il `worker` è fermo (`docker compose ps`): i run manuali li esegue lui. |
