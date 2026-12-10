# Fonti dati

Le fonti sono righe della tabella `DataSources`, create al primo avvio dai connettori (seed) e gestite dalla pagina **Fonti dati** (`/fonti`). Il `worker` le esegue secondo la frequenza di ciascuna; l'`api` non scarica nulla.

Ogni fonte ha un tipo (`Kind`):

| Tipo | Produce |
|---|---|
| `Casting` | Annunci di casting. |
| `Bando` | Bandi e avvisi (pagina Bandi). |
| `Lead` | Enti e organizzazioni candidati al CRM (stato iniziale "Da verificare"). |
| `PageMonitor` | Segnalazione di cambi di pagina (hash del testo, nessun contenuto ripubblicato). |

Dati di licenza, frequenza e policy qui sotto vengono dai seed dei connettori in `src/CastingRadar.Infrastructure/Connectors/`. Dopo il primo avvio l'utente può modificare URL, frequenza e abilitazione dalla UI: il seeder non sovrascrive mai le righe esistenti, quindi i valori reali in `/fonti` prevalgono su questa tabella.

## Tabella delle fonti

Frequenza = intervallo tra un run e l'altro. "Rob." = policy robots.txt; "UA" = User-Agent (Honest = `CastingRadar/<versione> (+<contatto>)`; Browser = UA fisso da browser, ammesso solo con motivazione scritta nel seed).

| Fonte (nome in `/fonti`) | Connettore | Tipo | Licenza | Frequenza | Rob. / UA | Note |
|---|---|---|---|---|---|---|
| ANAC - Pubblicità a Valore Legale | `anac-pvl` | Bando (+ lead) | Da verificare (dati BDNCP correlati CC BY-SA 4.0) | giornaliera | Respect / Browser | API non documentata, schema soggetto a variazioni. UA browser perché il firewall ANAC rifiutava i client non browser: da rivalutare. CPV `92312000`, `923*`, `79952000`. |
| ANAC - Open data CIG (bulk mensile) | `anac-bulk-cig` | Lead | CC BY-SA 4.0 | settimanale (dati mensili) | Respect / Browser | Zip ~90 MB/mese scaricato in `scrapetmp`. Un mese non ancora pubblicato (404) non è un errore. |
| ANAC - Anagrafica stazioni appaltanti | `anac-stazioni-appaltanti` | Lead | CC BY-SA 4.0 | ogni 30 giorni | Respect / Honest | Dataset annuale. |
| EU Funding & Tenders (SEDIA) | `eu-sedia` | Bando | Riuso dati UE (condizioni da verificare) | giornaliera | Respect / Honest | Creative Europe (CREA-CULT, CREA-MEDIA). Possibili doppioni con la fonte curata "Creative Europe MEDIA". |
| TED - Tenders Electronic Daily (API v3) | `ted-v3` | Bando (+ lead) | Riuso dati UE (condizioni da verificare) | settimanale | Respect / Honest | **CPV 923\* rumoroso** (vedi sotto). Possibili doppioni con ANAC PVL. |
| Incentivi Italia (OpenData Incentivi) | `incentivi-gov` | Bando | CC BY 4.0 (attribuzione: MIMIT - Incentivi Italia) | settimanale | Respect / Honest | Sede su `incentivitalia.gov.it` (vedi sotto). |
| Giovanisì (API WordPress) | `giovanisi-wp` | Bando | Da verificare | giornaliera | Respect / Honest | Solo titolo, data e link: il testo del bando è povero, quindi lo stato è "Da rivedere". |
| OpenCoesione - progetti cultura | `opencoesione` | Lead | CC BY 4.0 | settimanale | Respect / Honest | `robots.txt` con `Crawl-delay: 20`. Codici fiscali di 16 caratteri (persone fisiche) scartati. |
| dati.gov.it - Associazioni di spettacolo dal vivo (Umbria, L.R. 17/04) | `ckan-import` | Lead | CC BY 4.0 (attribuzione a Regione Umbria) | manuale | Respect / Honest | CSV di circa 75 righe. |
| dati.gov.it - Censimento spazi di pubblico spettacolo (Lazio) | `ckan-import` | Lead | n.d. | manuale | Respect / Honest | **Disattivata di serie**: il CSV risponde HTTP 500 (verifica 2026-12-09). |
| dati.toscana.it - rt-luoghispett (Luoghi dello spettacolo) | `ckan-import` | Lead | CC BY | manuale | Respect / Honest | **Disattivata di serie**: la risorsa CSV risponde 404, dati fermi al 2023. |
| Call ricorrenti (una fonte per call con URL) | `page-monitor` | PageMonitor | n.d. | settimanale | Respect / Honest | Segnala che la pagina è cambiata, non che il bando è aperto. Molti URL sono home page: rilevazione rumorosa. Una fonte è disattivata di serie (Prato Estate, URL non raggiungibile). Elenco completo in `/fonti`. |
| Scraper bandi esistenti (compresa inPA) | `legacy-bando` | Bando | n.d. | `[TODO: da validare con il product owner]` | transitorio: ReportOnly / Browser | Fonti P1/P2/P3 già presenti prima dei connettori. Frequenze proposte dal design: P1 giornaliera, P2/P3 settimanale (domanda aperta Q4). |
| Scraper casting esistenti | `legacy-casting` | Casting | n.d. | 6 ore (360 min) | transitorio: ReportOnly / Browser | Ticonsiglio, AttoriCasting, iMoviez, iCasting, CastingEProvini, Mandy, Backstage e fonti generiche aggiunte dall'utente. |

Per le fonti legacy il robots.txt viene solo segnalato nei log (non blocca) e l'UA è un browser fisso: è una fase transitoria in attesa di passare a `Respect` / `Honest` fonte per fonte. Il contatto da inserire nell'UA onesto non è ancora definito: `[TODO: da validare con il product owner: indirizzo di contatto per Scraping:UserAgent]`.

### Note sulle fonti

**Incentivi su `incentivitalia.gov.it`.** L'host storico `www.incentivi.gov.it` ha il certificato TLS scaduto (verifica 2026-12-09). Il connettore usa l'URL del catalogo dati.gov.it, su `www.incentivitalia.gov.it` (certificato valido), file aggiornato ogni giorno. La validazione TLS non viene mai disattivata: un certificato non valido genera un errore senza retry e la fonte riprova da sola a frequenza ridotta. Il destinatario del bando è dedotto da `Tipologia_Soggetto` (euristica da verificare): date e importi vanno riverificati sulla fonte primaria (campo `Link_istituzionale`).

**CPV 923\* su TED rumoroso.** La famiglia CPV `923*` comprende anche servizi non artistici (per esempio spiaggia `92332000`, giostre `92331000`). La pertinenza è affidata al profilo di scoring `opportunity`: aspettati bandi irrilevanti da scartare a mano. Lo stesso vale per ANAC PVL, che usa gli stessi CPV.

**Altre avvertenze.**

- I dati importati dai connettori nascono con affidabilità "Da verificare" e con la provenienza (fonte, URL, data di rilevazione).
- Le licenze CC BY / CC BY-SA richiedono attribuzione. L'effetto legale della CC BY-SA 4.0 su un'app privata va confermato: `[TODO: da validare con il product owner]`.
- Se due fonti pubblicano lo stesso bando (ANAC PVL e TED, SEDIA e Creative Europe MEDIA) compaiono due righe: la deduplicazione tra fonti non c'è ancora.

## Lanciare un run manuale

Un run manuale non viene eseguito dall'API: la richiesta viene messa in coda e la prende il `worker` al prossimo ciclo (circa 30 secondi, `Scheduler:PollSeconds`). Il `worker` deve quindi essere attivo.

### Dalla UI

1. Apri **Fonti dati** (`/fonti`).
2. Sulla riga della fonte (o nel suo pannello di dettaglio) premi **Esegui ora**.
3. Il pulsante mostra "richiesta", poi "in coda", poi "in esecuzione"; l'elenco si aggiorna da solo.

### Dall'API

```bash
curl -X POST -H "X-Api-Key: $CASTINGRADAR_API_KEY" http://localhost:5050/api/sources/<id>/run
```

| Risposta | Significato |
|---|---|
| `202` | Richiesta presa in carico (se già in coda, resta la data originale). |
| `404` | Fonte non trovata. |
| `409` | Fonte disattivata, già in esecuzione o connettore non disponibile. |
| `429` | Troppe richieste manuali (limite di 10 per finestra). |

L'`<id>` si legge da `GET /api/sources?kind=Bando` (campo `id`). Le fonti con frequenza **manuale** (import CKAN) partono solo in questo modo.

## Leggere lo stato in /fonti

Ogni fonte mostra un badge di salute:

| Badge | Significato | Cosa fare |
|---|---|---|
| In salute | Ultimo run riuscito entro i tempi. | Niente. |
| Non aggiornata | L'ultimo successo risale a oltre il doppio della frequenza. | Controlla se il `worker` gira; prova "Esegui ora". |
| In errore | Tre o più run falliti di fila. Il badge riporta il numero. | Apri il dettaglio e leggi l'errore dell'ultimo run. |
| Bloccata | Il sito vieta l'accesso automatico (robots.txt). Riprova dopo almeno 24 ore. | Non forzare: valuta con il product owner. |
| Disattivata | Fonte spenta. | Riattivala dal dettaglio se serve. |
| Mai eseguita | Nessun run ancora. | Avvia un run manuale. |

Nel dettaglio di una fonte trovi: ultimo run (data, esito, trovati / idonei / nuovi, durata), prossimo run, licenza e obblighi di attribuzione, policy robots e UA, storico degli ultimi run e, per le fonti `PageMonitor`, i cambi di pagina da marcare come verificati.

Esiti di un run: Riuscito, Parziale (alcuni elementi acquisiti prima di un errore), Errore, Bloccato (robots.txt), Saltato (fonte già in esecuzione).

Dopo un errore la fonte non viene martellata: il prossimo tentativo è a frequenza × 2, 4, 8 (massimo 8 volte la frequenza e 7 giorni). Una fonte bloccata riprova non prima di 24 ore. Quando il problema si risolve la fonte riprende da sola.

Il rispetto dei siti è imposto dal sistema, non dal singolo connettore: ritardo minimo di 2 secondi tra richieste allo stesso host, `Crawl-delay` rispettato (massimo 30 s), robots.txt in cache per 24 ore, massimo 5 redirect, richieste verso indirizzi privati bloccate.
