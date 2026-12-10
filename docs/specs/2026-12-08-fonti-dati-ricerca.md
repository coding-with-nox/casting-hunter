# Fonti dati per bandi e contatti CRM — ricerca del 2026-12-08

Esito di due ricerche web (fonti verificate con chiamate reali dove indicato). Base per il livello connettori (`DataSource`).

## A. Fonti strutturate (API / open data)

| Fonte | Endpoint / dataset | Formato | Auth | Licenza | Produce | Frequenza | Note |
|---|---|---|---|---|---|---|---|
| ANAC Pubblicità a Valore Legale (PVL) | `GET https://pubblicitalegale.anticorruzione.it/api/v0/avvisi-full-text-search?cpv=92312000&dataPubblicazioneStart=dd/MM/yyyy&dataPubblicazioneEnd=dd/MM/yyyy&page=0&size=50`; `/api/v0/avvisi?keywords=...` (date obbligatorie); `/api/v0/avvisi/{id}` | JSON eForms | nessuna (serve User-Agent browser) | n.d. (BDNCP CC BY-SA) | Bandi + lead | giornaliera | **API non documentata**, `/avvisi` ha già smesso di accettare `cpv`; filtrare regione lato client (`luogo_nuts`/`luogo_istat`) |
| ANAC BDNCP open data (bulk) | `https://dati.anticorruzione.it/opendata/download/dataset/cig-2025/filesystem/cig_csv_2025_01.zip`; elenco: `/opendata/api/3/action/package_list` | CSV `;` in zip, JSON, OCDS | nessuna (User-Agent browser) | CC BY-SA 4.0 | Lead | mensile | ~90 MB zip/mese; filtrare in streaming su `cod_cpv` (923*, 79952000), `sezione_regionale`, `provincia`; campi: cig, oggetto_gara, importo_lotto, data_pubblicazione, cf/denominazione amministrazione |
| ANAC stazioni appaltanti | dataset `stazioni-appaltanti` | CSV ~13 MB | nessuna | CC BY-SA 4.0 | Anagrafica enti (CF) | annuale | chiave di dedup organizzazioni |
| EU Funding & Tenders (SEDIA) | `POST https://api.tech.ec.europa.eu/search-api/prod/rest/search?apiKey=SEDIA&text=***&pageSize=50&pageNumber=1` multipart `query` = `{"bool":{"must":[{"terms":{"type":["1","2","8"]}},{"terms":{"status":["31094501","31094502"]}},{"terms":{"frameworkProgramme":["43251814"]}}]}}`, `languages=["en"]` | JSON | apiKey pubblica `SEDIA` | riuso dati UE | Bandi (Creative Europe) | giornaliera | 43251814 = Creative Europe (dedotto) |
| TED API v3 | `POST https://api.ted.europa.eu/v3/notices/search` query esperta `classification-cpv IN (...) AND place-of-performance IN (ITI1)` | JSON | nessuna | riuso dati UE | Bandi + lead | settimanale | poche gare spettacolo sopra soglia |
| incentivi.gov.it | `https://www.incentivi.gov.it/open-data/incentivi/OpenData_Incentivi.csv` (e `.json`) | CSV/JSON | nessuna | CC BY 4.0 | Bandi | settimanale | **certificato TLS scaduto al 2026-12-08**: non disattivare la validazione, fonte in errore finché non rinnovato |
| Giovanisì (WP REST) | `https://giovanisi.it/wp-json/wp/v2/bando?per_page=100&_fields=id,date,link,title` | JSON | nessuna | n.d. | Bandi | giornaliera | header `X-WP-Total` |
| OpenCoesione | `https://opencoesione.gov.it/it/api/progetti/?format=json&tema=cultura-e-turismo&territorio=toscana-regione` | JSON paginato | nessuna | CC BY (dedotto) | Lead (enti beneficiari) | mensile | slug territorio da confermare |
| dati.gov.it CKAN | `https://www.dati.gov.it/opendata/api/3/action/package_search?q=spettacolo%20toscana` | vari | nessuna | varia | Anagrafiche/albi | import manuale | |
| dati.toscana.it CKAN | dataset `rt-luoghispett` | CSV | nessuna | CC BY | Anagrafica teatri | import manuale | risorsa CSV in 404, dati fermi al 2023 |
| inPA | `POST https://portale.inpa.gov.it/concorsi-smart/api/concorso-public-area/search-better?page=0&size=20` body `{"text":"teatro","status":["OPEN"]}` | JSON | nessuna | n.d. | Bandi | già attivo | quasi solo reclutamento |

Senza dati strutturati (monitor cambio pagina): portale bandi Regione Toscana (nessun RSS), Ministero della Cultura / DG Spettacolo, SIAE Per Chi Crea, ilsonar.it, pagine delle call ricorrenti.

## B. Call ricorrenti (registro iniziale)

| Apertura tipica | Call | Cat. | URL | Adatta a |
|---|---|---|---|---|
| feb→mar | Fondazione CR Firenze — Spettacolo dal vivo | contributo | https://fondazionecrfirenze.it | entrambe |
| feb→apr | Regione Toscana — produzione spettacolo dal vivo | contributo | https://www.regione.toscana.it | entrambe |
| mar→apr | Estate Fiorentina (Comune di Firenze) | rassegna | https://www.comune.fi.it | Penelope |
| mar (stima) | Inventaria — Festa del Teatro Off | premio/rassegna | n.d. | entrambe |
| mar-apr (stima) | Direction Under 30 | premio | https://www.teatrosocialegualtieri.it/direction-under-30/ | Le mani (under 30) |
| primavera | Prato Estate | rassegna | https://www.pratoestate.it | Penelope |
| mag-giu | Autunno Fiorentino — periferie | rassegna/contributo | https://amministrazionetrasparente.comune.firenze.it | Penelope |
| lug (anni alterni) | In-Box prosa | distribuzione | https://www.inboxproject.it/ | Le mani |
| estate→ott | Torino Fringe | festival | https://www.tofringe.it | entrambe |
| ago→ott | Premio Scenario | premio | https://www.associazionescenario.it | nuovo progetto under 35 |
| set→ott | SIAE/MiC Per Chi Crea | contributo | https://www.perchicrea.it | under 35 |
| set→ott | Teatri Riflessi | festival (corti) | https://www.iterculture.eu | entrambe |
| ott→nov | L'Italia dei Visionari (Kilowatt) | festival | https://www.ilsonar.it/infobandi.php?bando=visionari | entrambe |
| ott→apr | Culture Moves Europe | mobilità | https://culture.ec.europa.eu/culture-moves-europe | entrambe |
| ott-nov (stima) | FringeMI | festival | https://www.fringemi.com | entrambe |
| nov→dic | FNSV Progetti speciali (MiC) | contributo | https://cultura.gov.it | nuova produzione |
| triennale | Residenze artistiche Regione Toscana, Boarding Pass Plus, FNSV under 35 | residenza/contributo | — | indiretto |
| n.d. | Toscana Terra Accogliente (RAT+FTS), Bottom-Up (Umbria), Premio Tuttoteatro | residenza/premio | https://www.ilsonar.it | entrambe |

Date e importi da riverificare sulla pagina ufficiale prima di ogni stagione.
