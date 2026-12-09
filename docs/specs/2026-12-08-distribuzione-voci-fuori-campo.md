# Voci Fuori Campo --- Piano operativo di promozione e distribuzione

## Specifica funzionale per integrazione nell'applicativo esistente tramite Claude Code

**Versione:** 1.0\
**Data:** 8 dicembre 2026\
**Destinazione:** Claude Code\
**Obiettivo:** integrare nell'applicativo già esistente un'area
operativa per gestire due campagne distinte di promozione e
distribuzione teatrale: **Penelope** (territorio Firenze--Prato) e **Le
mani** (distribuzione nazionale).

------------------------------------------------------------------------

# 1. Contesto e obiettivi

Voci Fuori Campo intende promuovere due produzioni con strategie,
territori, interlocutori e processi commerciali differenti.

## 1.1 Produzione A --- Penelope

-   **Responsabile operativo/commerciale:** l'utente che gestisce
    direttamente la promozione.
-   **Territorio iniziale:** Firenze e Prato; possibile estensione alle
    rispettive province e successivamente alla Toscana.
-   **Canale:** locali, spazi culturali e non convenzionali, circoli,
    librerie, associazioni, bistrot con sala eventi, pub con
    programmazione, festival e rassegne locali.
-   **Obiettivo:** ottenere date e repliche, preferibilmente con accordi
    economici sostenibili.
-   **Posizionamento commerciale:** evento culturale/teatrale ospitabile
    anche fuori dai teatri tradizionali.

**Titolo da confermare:** nella precedente pianificazione è stato
indicato *Resterò Testimone. Storia di un'Ancella, di Penelope e del
Potere*. Non considerare il titolo definitivo finché non viene
confermato.

## 1.2 Produzione B --- Le mani

-   **Referente artistica e distributiva:** Chiara Cappelli.
-   **Territorio:** Italia.
-   **Canale:** teatri, stagioni teatrali, circuiti regionali, festival,
    rassegne, Comuni, associazioni e organizzatori culturali.
-   **Obiettivo:** ottenere programmazioni, repliche, tournée e
    opportunità di circuitazione.
-   **Strategia:** contatti diretti continuativi + monitoraggio di
    bandi, call e opportunità pubbliche/private.

**Crediti attualmente comunicati:** - Titolo: *Le mani* - Testo: Llàtzer
García - Con: Chiara Cappelli e Federico Serafini - Regia: Angelo
Castaldo - Compagnia: Voci Fuori Campo

Non aggiungere durata, genere, sinossi, scheda tecnica, cachet o altri
crediti senza dati forniti e verificati.

------------------------------------------------------------------------

# 2. Principi di progettazione dell'integrazione

L'applicativo esiste già. Claude Code deve prima analizzare il
repository e l'architettura attuale e poi integrare le funzionalità
senza creare un secondo sistema parallelo.

## 2.1 Regole obbligatorie

1.  **Non riscrivere l'applicativo.** Ispezionare prima struttura,
    stack, convenzioni, autenticazione, database, componenti UI e
    pattern esistenti.
2.  **Riutilizzare** moduli, componenti, layout, design system, API,
    servizi e modelli già presenti.
3.  **Non introdurre dipendenze** se la funzionalità è realizzabile con
    ciò che è già installato.
4.  **Non duplicare dati** di persone, organizzazioni, luoghi, file o
    utenti già gestiti dall'applicativo.
5.  **Non inventare informazioni commerciali.** I dati non noti devono
    essere null/vuoti e segnalati come da completare.
6.  **Separare i due flussi** Penelope e Le mani, mantenendo però una
    struttura dati comune dove possibile.
7.  **Tracciare le attività**: ogni contatto, follow-up, trattativa,
    candidatura e data deve avere uno storico.
8.  **Rendere configurabili** obiettivi, priorità, stati e soglie;
    evitare valori rigidi nel codice.
9.  **Prevedere import/export CSV** per contatti e attività, se coerente
    con le funzionalità esistenti.
10. **Permessi:** rispettare il sistema di autenticazione/autorizzazione
    già presente. Se non esistono ruoli specifici, non inventare un
    sistema complesso: proporre una soluzione minima e documentarla.

## 2.2 Fase iniziale di Claude Code

Prima di modificare il codice: - analizzare README, struttura cartelle e
istruzioni di progetto; - identificare frontend, backend, database e
ORM; - individuare autenticazione e autorizzazioni; - individuare
modelli/entità già esistenti per contatti, aziende, eventi, file, task e
note; - individuare pattern per CRUD, validazione, paginazione, filtri,
audit e notifiche; - verificare migrazioni e convenzioni di naming; -
produrre un breve piano tecnico con file da modificare e rischi; -
procedere per incrementi piccoli e verificabili.

Non assumere uno stack tecnologico prima di averlo rilevato dal
repository.

------------------------------------------------------------------------

# 3. Modulo principale: Produzioni e campagne

Aggiungere una sezione di gestione delle produzioni/campagne, collegata
al CRM esistente.

## 3.1 Scheda produzione

Campi suggeriti:

  -----------------------------------------------------------------------
  Campo                   Tipo                    Note
  ----------------------- ----------------------- -----------------------
  Titolo                  Testo                   Obbligatorio

  Titolo alternativo      Testo                   Opzionale

  Compagnia               Relazione/testo         Voci Fuori Campo

  Descrizione breve       Testo lungo             Da inserire solo quando
                                                  approvata

  Sinossi                 Testo lungo             Da completare

  Cast                    Relazione/testo         Persone coinvolte

  Autore                  Testo/relazione         Per Le mani: Llàtzer
                                                  García

  Regia                   Testo/relazione         Per Le mani: Angelo
                                                  Castaldo

  Durata                  Numero + unità          Da confermare

  Genere/linguaggio       Tassonomia              Da confermare

  Stato produzione        Enum configurabile      In preparazione,
                                                  pronta, in
                                                  distribuzione, sospesa,
                                                  archiviata

  Materiali               Relazione file          Dossier, foto, trailer,
                                                  video, scheda tecnica

  Note interne            Testo lungo             Non pubblico
  -----------------------------------------------------------------------

## 3.2 Dati iniziali da precaricare

### Penelope

-   Nome campagna: `Penelope — Firenze e Prato`
-   Responsabile: utente corrente / da associare
-   Territorio: Firenze e Prato
-   Strategia: promozione territoriale e vendita diretta a spazi non
    convenzionali
-   Titolo spettacolo: da confermare
-   Stato: da preparare

### Le mani

-   Nome campagna: `Le mani — Distribuzione nazionale`
-   Responsabile: Chiara Cappelli / da associare all'utente
    corrispondente
-   Territorio: Italia
-   Strategia: distribuzione teatrale nazionale, contatti diretti e
    bandi/call
-   Titolo: Le mani
-   Autore: Llàtzer García
-   Interpreti: Chiara Cappelli, Federico Serafini
-   Regia: Angelo Castaldo
-   Compagnia: Voci Fuori Campo
-   Stato: in distribuzione / da confermare

------------------------------------------------------------------------

# 4. CRM: interlocutori, luoghi e organizzazioni

Il CRM è il nucleo operativo del sistema.

## 4.1 Tipologie di interlocutore

Prevedere categorie configurabili, con valori iniziali:

### Penelope

-   Circolo culturale / ARCI
-   Libreria
-   Bistrot / enoteca con spazio eventi
-   Pub / locale con palco
-   Spazio polifunzionale
-   Associazione culturale
-   Associazione femminile
-   Festival / rassegna
-   Spazio comunale
-   Altro

### Le mani

-   Teatro comunale
-   Teatro indipendente
-   Circuito teatrale regionale
-   Festival
-   Rassegna
-   Comune / ufficio cultura
-   Associazione culturale
-   Organizzatore / direzione artistica
-   Ente / fondazione
-   Residenza artistica
-   Altro

La categoria non deve essere un vincolo esclusivo: uno stesso soggetto
può avere più tipologie.

## 4.2 Campi organizzazione/luogo

  -----------------------------------------------------------------------
  Campo                               Descrizione
  ----------------------------------- -----------------------------------
  Nome                                Nome ufficiale

  Tipologia                           Una o più categorie

  Indirizzo                           Via, CAP, città, provincia,
                                      regione, nazione

  Sito web                            URL

  Email generale                      Email pubblica

  Telefono                            Numero pubblico

  Referente                           Persona di riferimento

  Ruolo referente                     Direttore artistico, programmatore,
                                      gestore, ufficio cultura ecc.

  Email referente                     Se pubblicamente
                                      disponibile/verificata

  Telefono referente                  Se disponibile/verificato

  Capienza                            Numero posti, se noto

  Spazi/tecnica                       Palco, sala, accessibilità,
                                      dotazioni, se verificate

  Programmazione                      Tipologia di spettacoli ospitati

  Fonte                               URL o riferimento da cui proviene
                                      il dato

  Data verifica                       Data dell'ultima verifica

  Affidabilità                        Da verificare, verificato, non
                                      aggiornato

  Note                                Informazioni operative

  Campagne collegate                  Penelope, Le mani o entrambe
  -----------------------------------------------------------------------

Non raccogliere dati personali non necessari. Preferire recapiti
professionali pubblici.

## 4.3 Persone e referenti

Una organizzazione può avere più referenti. Non inserire il referente
come semplice testo se il CRM supporta già entità persona.

Campi: - nome e cognome; - ruolo; - organizzazione; - email
professionale; - telefono professionale; - fonte del contatto; -
consenso/base giuridica e preferenze di contatto, se gestiti
dall'applicativo; - note professionali; - storico comunicazioni.

------------------------------------------------------------------------

# 5. Pipeline commerciale

Creare una pipeline indipendente per ciascuna campagna, utilizzando gli
stessi stati tecnici.

## 5.1 Stati suggeriti

1.  **Da qualificare** --- soggetto individuato ma non ancora valutato.
2.  **Da contattare** --- contatto selezionato e pronto per il primo
    invio.
3.  **Primo contatto effettuato** --- email/telefonata/messaggio
    registrato.
4.  **In attesa di risposta** --- follow-up pianificato.
5.  **Risposta ricevuta** --- interlocutore ha risposto.
6.  **Approfondimento richiesto** --- richiesti dossier, video, scheda
    tecnica o informazioni.
7.  **Trattativa** --- si discutono data, condizioni e compenso.
8.  **Proposta inviata** --- proposta economica/artistica inviata.
9.  **Confermato** --- data/accordo confermato.
10. **Perso / non interessato** --- opportunità chiusa negativamente.
11. **Da ricontattare in futuro** --- non ora, ma potenzialmente
    interessato.
12. **Sospeso** --- opportunità temporaneamente ferma.

Ogni cambio di stato deve essere tracciato con data, utente e nota
facoltativa.

## 5.2 Scheda opportunità

Un'opportunità collega: - una produzione; - una campagna; - una
organizzazione/luogo; - uno o più referenti; - uno stato; - una o più
attività; - eventuali proposte economiche; - una o più date; - note e
allegati.

Campi aggiuntivi: - priorità: alta, media, bassa; - probabilità di
chiusura (facoltativa, configurabile); - valore economico previsto; -
costi previsti; - margine previsto; - data primo contatto; - data ultimo
contatto; - prossima azione; - data prossima azione; - motivo di
perdita; - fonte lead (ricerca web, passaparola, rete, candidatura,
contatto in ingresso, altro).

------------------------------------------------------------------------

# 6. Attività, follow-up e comunicazioni

## 6.1 Tipi di attività

-   Ricerca interlocutore
-   Verifica dati
-   Email iniziale
-   Telefonata
-   Messaggio social
-   Follow-up
-   Invio dossier
-   Invio trailer/video
-   Incontro
-   Sopralluogo
-   Invio proposta economica
-   Negoziazione
-   Candidatura a bando/call
-   Conferma data
-   Promozione evento
-   Consuntivo post-evento
-   Altro

## 6.2 Campi attività

-   titolo;
-   tipo;
-   campagna;
-   produzione;
-   opportunità;
-   organizzazione/referente;
-   assegnatario;
-   data e ora;
-   scadenza;
-   stato: da fare, in corso, completata, annullata;
-   esito;
-   note;
-   allegati;
-   promemoria, se il sistema già lo supporta.

## 6.3 Regole di follow-up

Valori iniziali suggeriti, modificabili: - primo follow-up: 5-7 giorni
lavorativi dopo il primo invio; - secondo follow-up: 7-10 giorni
lavorativi dopo il primo follow-up; - dopo il secondo follow-up senza
risposta: spostare a `Da ricontattare in futuro` oppure chiudere,
secondo valutazione dell'operatore.

Non inviare email automaticamente senza approvazione umana. Se è già
presente un'integrazione email, predisporre bozze e registrare
invii/esiti secondo le funzioni esistenti.

------------------------------------------------------------------------

# 7. Piano specifico Penelope --- Firenze e Prato

## 7.1 Posizionamento

Proporre lo spettacolo come evento culturale/teatrale adatto anche a
spazi non convenzionali, non esclusivamente come acquisto di una data in
una stagione teatrale.

Punti di proposta: - rilettura di Penelope oltre il mito; - riflessione
sul potere e sulla condizione femminile; - esperienza di teatro di
narrazione in uno spazio raccolto.

Questi temi sono linee di posizionamento da verificare rispetto alla
sinossi e ai contenuti effettivi dello spettacolo prima di pubblicarli.

## 7.2 Target

Priorità alta: - circoli culturali e ARCI; - librerie indipendenti con
eventi; - associazioni culturali; - associazioni femminili; - spazi
polifunzionali.

Priorità media: - bistrot/enoteche con sala eventi; - pub con palco e
programmazione; - festival e rassegne locali; - spazi comunali.

Priorità bassa: - locali senza spazio dedicato o senza una
programmazione culturale documentata.

## 7.3 Area geografica

Fase 1: - Firenze; - Prato.

Fase 2: - comuni della provincia di Firenze; - comuni della provincia di
Prato.

Fase 3, solo dopo aver validato il modello: - resto della Toscana.

## 7.4 Modelli economici da proporre

Non fissare un prezzo unico nel software. Supportare tre modalità:

### A. Cachet fisso

L'organizzatore paga un importo concordato alla compagnia.

### B. Ripartizione incasso

L'incasso dei biglietti viene ripartito secondo percentuali e costi
concordati.

### C. Minimo garantito + percentuale

L'organizzatore garantisce un minimo alla compagnia e si concorda la
ripartizione dell'eventuale eccedenza.

Per ogni proposta registrare: - modalità; - cachet/minimo garantito; -
prezzo biglietto; - percentuali; - costi a carico di ciascuna parte; -
eventuali rimborsi; - trattamento fiscale/IVA se applicabile, da gestire
con i dati amministrativi corretti; - scadenze di pagamento; - note e
allegato dell'accordo.

### Esempio esclusivamente illustrativo

-   60 spettatori;
-   biglietto 12 euro;
-   incasso lordo 720 euro;
-   quota compagnia ipotetica 300 euro;
-   quota residua all'organizzatore prima dei costi eventualmente
    concordati.

Questo esempio non è un listino né una condizione commerciale approvata.

## 7.5 Obiettivi operativi iniziali

Target da configurare: - censire 40-50 spazi qualificati; - selezionare
almeno 30 contatti prioritari; - avviare il primo ciclo di contatti; -
ottenere 2-3 date nella prima finestra di 60 giorni; - obiettivo a
regime indicativo: circa 2 date al mese, da rivedere dopo i primi
risultati.

Sono obiettivi di lavoro, non previsioni garantite.

## 7.6 Piano 60 giorni

  -----------------------------------------------------------------------
  Periodo                 Attività                Output
  ----------------------- ----------------------- -----------------------
  Settimana 1             Completare dossier,     Kit commerciale
                          trailer, foto, scheda   
                          tecnica, condizioni     
                          economiche              

  Settimana 2             Censire e qualificare   Database
                          40-50 spazi             

  Settimana 3             Contattare 20           Prime attività
                          interlocutori           registrate

  Settimana 4             Telefonate e follow-up  Trattative

  Settimane 5-6           Negoziare e fissare     2-3 date target
                          date                    

  Settimane 7-8           Promuovere eventi,      Report e nuove
                          raccogliere dati e      opportunità
                          cercare repliche        
  -----------------------------------------------------------------------

## 7.7 Esempi di soggetti da verificare

Questi nomi sono piste di ricerca emerse nella pianificazione, non
contatti già verificati né disponibilità confermate: - Libreria Libri
Liberi --- Firenze; - Circolo ARCI Isolotto --- Firenze; - Circolo ARCI
Porta al Prato --- Firenze; - Circolo ARCI Mario Bencini --- Firenze; -
Officina Giovani --- Prato; - Circolo ARCI I Risorti --- Prato; - Ex
Chiesa di San Giovanni --- Prato; - L'appartamento --- Firenze; -
rete/comitato ARCI Firenze.

Per ogni soggetto, Claude Code non deve inserire email, telefoni,
capienze o referenti non verificati. Creare eventualmente record con
stato `Da verificare` e fonte da completare.

La rete ARCI può essere usata come canale per individuare circoli
interessati, ma non presumere che tutti ospitino teatro o abbiano spazi
adeguati.

Le biblioteche e gli spazi comunali possono avere regole specifiche e
limiti alle iniziative commerciali: verificare caso per caso prima di
proporre formule a pagamento.

------------------------------------------------------------------------

# 8. Piano specifico Le mani --- distribuzione nazionale

## 8.1 Posizionamento distributivo

Le mani deve essere proposto come produzione da inserire: - nelle
stagioni teatrali; - nelle programmazioni dei teatri indipendenti; - nei
circuiti regionali; - nei festival; - nelle rassegne; - nelle iniziative
culturali di Comuni e associazioni.

Non assumere una sinossi o un tema artistico non ancora forniti. Usare i
crediti ufficiali comunicati e richiedere il dossier artistico per
completare la scheda.

## 8.2 Segmentazione target

**Tier 1 --- Priorità alta** - circuiti teatrali regionali; - teatri con
stagione strutturata; - direzioni artistiche di teatri pubblici e
privati.

**Tier 2 --- Priorità media** - teatri indipendenti; - festival
teatrali; - rassegne; - sale comunali con programmazione.

**Tier 3 --- Canale complementare** - Comuni e uffici cultura; -
associazioni culturali; - organizzatori locali; - fondazioni e altri
enti promotori.

La priorità deve poter essere modificata dall'utente.

## 8.3 Circuiti e soggetti da mappare

Piste iniziali da verificare, senza presumere che accettino candidature
spontanee o che abbiano call aperte: - Fondazione Toscana Spettacolo ---
Toscana; - ATER Fondazione --- Emilia-Romagna; - Circuito CLAPS ---
Lombardia; - Piemonte dal Vivo --- Piemonte; - Teatro Pubblico Pugliese
--- Puglia; - AMAT --- Marche.

Per ogni circuito verificare: - modalità di proposta degli spettacoli; -
eventuali finestre annuali; - requisiti della compagnia; - requisiti
amministrativi; - condizioni economiche; - aree territoriali coperte; -
contatto corretto per la programmazione.

## 8.4 Richieste dirette e bandi/call

Gestire due canali paralleli.

### Canale A --- Distribuzione diretta

-   invio dossier a direzioni artistiche;
-   contatto con uffici programmazione;
-   telefonata di follow-up;
-   invio video integrale su richiesta o tramite link;
-   trattativa su date, cachet, viaggio, ospitalità e tecnica;
-   conferma e inserimento in calendario.

### Canale B --- Bandi e call

Categorie: 1. bandi per produzione; 2. bandi per
distribuzione/circuitazione; 3. call per festival e rassegne; 4.
residenze artistiche; 5. avvisi pubblici per programmazioni culturali.

Per ogni opportunità distinguere chiaramente: - contributo alla
produzione; - contributo alla circuitazione; - selezione per una
programmazione; - residenza; - acquisto di replica/cachet.

Non trattare tutte queste opportunità come equivalenti.

## 8.5 Kit distributivo Le mani

Materiali da predisporre: 1. dossier artistico; 2. sinossi breve e
lunga; 3. scheda tecnica; 4. trailer; 5. video integrale; 6. fotografie
in alta risoluzione; 7. biografie artistiche; 8. crediti completi; 9.
scheda economica; 10. scheda distributiva con durata, numero interpreti,
tempi di montaggio/smontaggio, disponibilità e logistica.

I dati non forniti restano da completare. Il video integrale può essere
condiviso tramite link riservato, evitando allegati pesanti.

## 8.6 Obiettivi operativi iniziali

Target da configurare: - mappare circa 100 teatri, circuiti, festival e
organizzatori; - primo invio a 30 interlocutori prioritari; - secondo
ciclo di 30-40 contatti; - avviare un flusso continuativo di
follow-up; - obiettivo iniziale: 2-3 date nel primo trimestre di
attività.

Obiettivo a regime indicativo da valutare dopo il primo trimestre: 1-2
repliche al mese, se domanda, disponibilità della compagnia e
sostenibilità economica lo consentono.

Sono target operativi, non previsioni garantite.

## 8.7 Piano 90 giorni

  -----------------------------------------------------------------------
  Periodo                 Attività                Output
  ----------------------- ----------------------- -----------------------
  Settimane 1-2           Completare dossier e    Kit distributivo
                          materiali               

  Settimane 3-4           Mappare 100             Database nazionale
                          interlocutori           

  Settimane 5-6           Primo invio a 30        Prime valutazioni
                          contatti                

  Settimane 7-8           Follow-up e telefonate  Incontri/trattative

  Settimane 9-10          Secondo gruppo di 30-40 Ampliamento pipeline
                          contatti                

  Settimane 11-12         Candidature e           Prime date target
                          negoziazioni            
  -----------------------------------------------------------------------

## 8.8 Opportunità e bandi: esempio da verificare

Nella ricerca preliminare è stato individuato come esempio di tipologia
di opportunità una call del TeCa -- Teatro Cassanese per una
programmazione settembre 2026--maggio 2027, rivolta anche a produzioni
indipendenti e monologhi/teatro di narrazione. La finestra temporale
potrebbe essere già chiusa o non più attuale: verificare l'avviso
ufficiale e monitorare eventuali edizioni successive.

Non creare una candidatura automatica sulla base di questa sola
indicazione.

------------------------------------------------------------------------

# 9. Dossier e materiali: gestione documentale

Ogni produzione deve avere una libreria di materiali con: - nome file; -
tipo documento; - versione; - data caricamento; - stato: bozza,
approvato, obsoleto; - lingua; - link/file; - note; - visibilità:
interna, condivisibile, pubblica.

Tipi documento: - dossier; - sinossi; - scheda tecnica; - trailer; -
video integrale; - foto; - locandina; - biografia; - comunicato
stampa; - proposta economica; - liberatorie/autorizzazioni, se
pertinenti.

Il sistema deve evitare che un vecchio dossier venga inviato per errore:
mostrare chiaramente la versione approvata e la data.

------------------------------------------------------------------------

# 10. Modulo bandi e call

Entità opportunità/bando con campi: - titolo; - ente promotore; -
categoria; - descrizione; - URL ufficiale; - territorio; - requisiti; -
scadenza; - periodo di svolgimento; - contributo/cachet, se indicato; -
costi ammissibili; - documenti richiesti; - produzione candidata; -
stato: da valutare, idoneo, non idoneo, in preparazione, inviato,
ammesso, escluso, concluso; - responsabile; - prossima azione; - note; -
data ultima verifica.

Prevedere filtri: - scadenza imminente; - regione; - tipologia; -
produzione compatibile; - stato candidatura.

Non dichiarare automaticamente un bando "aperto" senza data e fonte
ufficiale aggiornate.

------------------------------------------------------------------------

# 11. Calendario date e repliche

Ogni data confermata deve essere collegata a: - produzione; -
organizzazione/luogo; - opportunità; - data e ora; - indirizzo; -
referente; - stato: opzionata, confermata, svolta, annullata; -
cachet; - condizioni economiche; - costi; - logistica; - note
tecniche; - link biglietteria/prenotazione; - attività promozionali; -
consuntivo.

Distinguere chiaramente: - **opzione:** data non ancora confermata; -
**confermata:** accordo concluso; - **svolta:** replica realizzata.

------------------------------------------------------------------------

# 12. Dashboard e KPI

Creare una dashboard complessiva e due viste specifiche.

## 12.1 KPI comuni

-   organizzazioni censite;
-   organizzazioni verificate;
-   lead qualificati;
-   contatti effettuati;
-   tasso di risposta;
-   follow-up in scadenza;
-   trattative aperte;
-   proposte inviate;
-   date opzionate;
-   date confermate;
-   repliche svolte;
-   valore economico previsto;
-   ricavi confermati;
-   costi;
-   margine consuntivo;
-   bandi/call in scadenza.

## 12.2 KPI Penelope

-   spazi censiti a Firenze;
-   spazi censiti a Prato;
-   contatti per categoria;
-   date fissate per mese;
-   presenze;
-   incasso;
-   quota compagnia;
-   costi per replica;
-   margine per replica.

## 12.3 KPI Le mani

-   teatri per regione;
-   circuiti contattati;
-   festival contattati;
-   dossier inviati;
-   video richiesti/visionati, se tracciabile;
-   candidature inviate;
-   candidature ammesse;
-   date per regione;
-   cachet medio;
-   costi di tournée;
-   margine per replica e per tournée.

I KPI devono derivare dai dati registrati, non essere inseriti
manualmente come numeri riepilogativi.

------------------------------------------------------------------------

# 13. Email e modelli di comunicazione

Prevedere modelli modificabili, non invii automatici non supervisionati.

## 13.1 Email iniziale Penelope --- struttura

Oggetto suggerito:
`Proposta spettacolo teatrale — Penelope / Voci Fuori Campo`

Contenuto: - presentazione breve della compagnia; - titolo e descrizione
approvata dello spettacolo; - perché può essere adatto allo spazio; -
durata e necessità tecniche solo se confermate; - proposta di una data o
disponibilità a valutare il calendario; - link dossier e trailer; -
recapito del referente.

## 13.2 Email iniziale Le mani --- struttura

Oggetto suggerito:
`Proposta di programmazione — Le mani, Voci Fuori Campo`

Contenuto: - presentazione della compagnia; - crediti: testo Llàtzer
García, con Chiara Cappelli e Federico Serafini, regia Angelo
Castaldo; - richiesta di valutazione per stagione/rassegna/festival; -
link dossier, trailer e video integrale riservato; - disponibilità a
inviare scheda tecnica e proposta economica; - contatto di Chiara
Cappelli.

## 13.3 Follow-up

Modello breve: - richiamo alla precedente email e alla data di invio; -
domanda cortese sull'interesse; - disponibilità a fornire materiali o
fissare un confronto; - chiusura professionale.

Ogni modello deve consentire personalizzazione e anteprima prima
dell'invio.

------------------------------------------------------------------------

# 14. Ruoli e responsabilità

  -----------------------------------------------------------------------
  Attività                Penelope                Le mani
  ----------------------- ----------------------- -----------------------
  Ricerca contatti        Responsabile            Chiara
                          commerciale             

  Qualificazione spazi    Responsabile            Chiara
                          commerciale             

  Primo contatto          Responsabile            Chiara
                          commerciale             

  Negoziazione            Responsabile            Chiara
                          commerciale             

  Bandi/call              Supporto eventuale      Chiara

  Materiali artistici     Condivisione con Chiara Chiara/compagnia

  Organizzazione date     Responsabile            Chiara/compagnia
                          commerciale             

  Promozione locale       Responsabile            Compagnia +
                          commerciale + ospitante organizzatore

  Consuntivo              Responsabile            Chiara/compagnia
                          commerciale             
  -----------------------------------------------------------------------

I nominativi degli utenti e i permessi vanno associati agli account già
presenti nell'applicativo.

------------------------------------------------------------------------

# 15. Gestione economica

Per ogni opportunità e replica distinguere:

-   ricavo lordo;
-   cachet;
-   quota compagnia;
-   quota organizzatore;
-   incasso biglietteria;
-   percentuali;
-   viaggio;
-   vitto/alloggio;
-   personale tecnico;
-   noleggio attrezzature;
-   promozione;
-   altri costi;
-   importi fatturati;
-   importi incassati;
-   scadenze di pagamento.

Calcoli: - **Margine previsto** = ricavi previsti − costi previsti. -
**Margine consuntivo** = ricavi effettivi − costi effettivi. - **Tasso
di conversione** = opportunità vinte / opportunità chiuse. - **Tasso di
risposta** = contatti che hanno ricevuto risposta / contatti effettuati.

Gestire importi e valuta secondo le convenzioni già presenti nel
software. Non assumere aliquote fiscali o regimi IVA.

------------------------------------------------------------------------

# 16. Ricerca e verifica dei contatti

Se l'applicativo integra già ricerca web o fonti esterne, riutilizzare
l'integrazione. Altrimenti predisporre solo campi per inserimento
manuale e verifica, senza implementare scraping non autorizzato.

Regole: - ogni dato esterno deve avere una fonte; - memorizzare data di
verifica; - distinguere dato verificato da dato ipotizzato; - non
inventare email, numeri o nomi; - preferire siti ufficiali e pagine
istituzionali; - non inviare comunicazioni massive non richieste; -
rispettare privacy e preferenze di contatto.

------------------------------------------------------------------------

# 17. Requisiti UX

## 17.1 Navigazione

Aggiungere, adattandosi alla navigazione esistente: - Produzioni; -
Campagne; - CRM / Organizzazioni; - Opportunità; - Attività; -
Calendario; - Bandi e call; - Report.

Se alcune sezioni esistono già, estenderle invece di duplicarle.

## 17.2 Filtri principali

-   produzione;
-   campagna;
-   territorio;
-   regione/provincia;
-   categoria interlocutore;
-   stato pipeline;
-   priorità;
-   responsabile;
-   prossima azione;
-   data ultimo contatto;
-   bando in scadenza.

## 17.3 Viste utili

-   tabella CRM;
-   kanban pipeline;
-   calendario repliche;
-   calendario follow-up;
-   elenco bandi/call;
-   dashboard KPI.

La UI deve seguire il design system già presente.

------------------------------------------------------------------------

# 18. Criteri di accettazione

L'integrazione può considerarsi completata quando:

1.  È possibile creare/modificare le due produzioni.
2.  Ogni produzione può avere una campagna distinta.
3.  È possibile registrare organizzazioni e referenti senza
    duplicazioni.
4.  È possibile collegare un'organizzazione a una o più campagne.
5.  È possibile creare opportunità e spostarle nella pipeline.
6.  Ogni interazione è registrabile nello storico.
7.  È possibile pianificare follow-up e visualizzare quelli scaduti/in
    scadenza.
8.  È possibile gestire bandi e call con scadenze e stato.
9.  È possibile registrare date opzionate, confermate e svolte.
10. È possibile registrare ricavi, costi e margini.
11. Le dashboard mostrano dati calcolati dalle entità sottostanti.
12. Sono disponibili filtri per campagna, produzione, territorio e
    stato.
13. I dati non verificati sono chiaramente distinguibili.
14. I modelli email sono modificabili e richiedono approvazione prima
    dell'invio.
15. Le funzionalità rispettano autenticazione e autorizzazioni
    esistenti.
16. Le migrazioni sono reversibili o seguono le convenzioni del
    progetto.
17. Sono presenti test per i flussi principali e non vengono introdotte
    regressioni.

------------------------------------------------------------------------

# 19. Piano di implementazione tecnico suggerito

Claude Code deve adattare questo ordine all'architettura esistente.

## Fase 0 --- Analisi

-   repository audit;
-   mappa moduli esistenti;
-   proposta di integrazione;
-   identificazione dati riutilizzabili;
-   piano migrazioni.

## Fase 1 --- Modello dati

-   produzioni/campagne;
-   organizzazioni/referenti;
-   opportunità;
-   attività/interazioni;
-   bandi/call;
-   repliche;
-   documenti;
-   dati economici.

Riutilizzare entità già presenti dove possibile.

## Fase 2 --- CRM e pipeline

-   elenco e dettaglio organizzazioni;
-   filtri;
-   creazione opportunità;
-   kanban;
-   storico attività;
-   follow-up.

## Fase 3 --- Produzioni e materiali

-   schede Penelope e Le mani;
-   libreria documentale;
-   versioni e stato approvazione.

## Fase 4 --- Bandi, calendario ed economia

-   registro bandi/call;
-   calendario repliche;
-   condizioni economiche;
-   consuntivi.

## Fase 5 --- Dashboard e report

-   KPI;
-   filtri;
-   esportazioni;
-   viste per responsabile.

## Fase 6 --- Test e documentazione

-   test automatici;
-   test manuali;
-   migrazioni;
-   istruzioni utente;
-   riepilogo file modificati e scelte architetturali.

Dopo ogni fase: - eseguire test e controlli disponibili; - segnalare
eventuali limitazioni; - non procedere se ci sono errori bloccanti; -
aggiornare la documentazione.

------------------------------------------------------------------------

# 20. Informazioni da completare prima dell'uso operativo

Questi dati non sono stati confermati e devono rimanere esplicitamente
da completare.

## Penelope

-   titolo definitivo;
-   sinossi ufficiale;
-   durata;
-   interpreti e crediti completi;
-   eventuale presenza di musicista dal vivo;
-   scheda tecnica;
-   dimensioni minime dello spazio;
-   necessità audio/luci;
-   tempi di montaggio e smontaggio;
-   numero componenti in tournée;
-   cachet minimo;
-   condizioni di viaggio;
-   disponibilità calendario;
-   trailer e fotografie;
-   dossier approvato.

## Le mani

-   sinossi breve e lunga;
-   durata;
-   genere/linguaggio;
-   scheda tecnica;
-   dimensioni palco;
-   dotazione luci/audio;
-   tempi di montaggio e smontaggio;
-   numero componenti in tournée;
-   cachet richiesto;
-   spese incluse/escluse;
-   disponibilità calendario;
-   link trailer;
-   link video integrale;
-   fotografie;
-   dossier distributivo;
-   eventuali requisiti amministrativi della compagnia per partecipare a
    bandi/circuiti.

## Organizzazione

-   account/utente associato al responsabile Penelope;
-   account/utente associato a Chiara;
-   ruoli e permessi;
-   eventuali integrazioni email/calendario già disponibili;
-   modalità di archiviazione dei documenti;
-   valuta e impostazioni fiscali già adottate dall'applicativo.

------------------------------------------------------------------------

# 21. Prompt operativo da consegnare a Claude Code

Agisci come senior software engineer incaricato di integrare nel
repository esistente il modulo operativo descritto in questo documento.

**Prima di scrivere codice:** 1. analizza l'intero progetto e le
istruzioni già presenti; 2. individua stack, architettura, database,
autenticazione, design system e moduli CRM/calendario/file eventualmente
già esistenti; 3. confronta i requisiti con ciò che è già implementato;
4. presenta una proposta di integrazione che riutilizzi il più possibile
il codice esistente; 5. evidenzia ambiguità e dati mancanti senza
inventarli.

**Durante l'implementazione:** - non riscrivere parti non necessarie; -
non duplicare entità o funzionalità; - mantieni compatibilità con i
pattern del progetto; - implementa le funzionalità in fasi
incrementali; - aggiungi migrazioni e test; - usa dati seed solo per le
due produzioni e i crediti esplicitamente confermati; - gli
interlocutori territoriali elencati sono lead da verificare, non
contatti certificati; - non creare indirizzi email, numeri telefonici,
cachet, sinossi, durate o schede tecniche inventate; - non automatizzare
invii email senza conferma umana.

**Alla fine:** - riepiloga le funzionalità implementate; - elenca file
creati/modificati; - documenta le migrazioni; - riporta test eseguiti e
relativi risultati; - indica i dati che l'utente deve ancora
completare; - segnala le funzionalità non implementate e il motivo.

L'obiettivo non è costruire una nuova applicazione, ma integrare
nell'applicativo Voci Fuori Campo già esistente un sistema concreto per
gestire promozione, distribuzione, contatti, opportunità, bandi,
repliche e risultati economici delle due produzioni.
