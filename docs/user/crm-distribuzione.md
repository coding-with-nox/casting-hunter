# Guida al CRM "Distribuzione"

Il CRM serve a seguire le trattative per portare le tue produzioni in teatri, rassegne e festival: chi hai contattato, cosa è successo, cosa devi fare dopo. Lo trovi nel menu **Distribuzione**: Pipeline, Organizzazioni, Attività, Calendario, Materiali, Report.

Tre regole valgono ovunque:

- **Nessun invio automatico.** Il programma suggerisce e prepara bozze; l'invio di email, messaggi o proposte lo fai sempre tu, fuori dal programma.
- **Nessun valore inventato.** Importi, cachet e percentuali nascono vuoti. Dove manca un dato vedi "Da completare" o "—".
- **I dati importati vanno verificati.** Le organizzazioni che arrivano da fonti pubbliche hanno l'etichetta **Da verificare** finché non le controlli tu.

## 1. La pipeline a 12 fasi

Ogni trattativa (una produzione proposta a un'organizzazione) sta in una fase. Le fasi, in ordine:

| # | Fase | Note |
|---|---|---|
| 1 | Da qualificare | |
| 2 | Da contattare | |
| 3 | Primo contatto effettuato | Genera un follow-up suggerito (vedi sotto). |
| 4 | In attesa di risposta | Può generare un sollecito suggerito. |
| 5 | Risposta ricevuta | |
| 6 | Approfondimento richiesto | |
| 7 | Trattativa | |
| 8 | Proposta inviata | Genera un follow-up suggerito. |
| 9 | Confermato | Fase di chiusura positiva. |
| 10 | Perso / non interessato | Fase di chiusura negativa. |
| 11 | Da ricontattare in futuro | |
| 12 | Sospeso | |

Sposti una trattativa di fase dalla sua scheda o dal menu della card. Le fasi e i loro nomi sono configurabili: se il tuo elenco differisce, vale quello in Impostazioni.

Ogni card mostra l'affidabilità dell'organizzazione (**Da verificare**, **Verificato**, **Non aggiornato**) e la prossima azione. Puoi filtrare la pipeline anche per affidabilità.

## 2. "Da fare" e follow-up suggeriti

La pagina **Attività** raccoglie le cose da fare, divise in:

- **Scadute**: la data è passata.
- **Oggi** e **prossimi 7 giorni**.
- **Da fare**: senza data o oltre i 7 giorni.

La **prossima azione** di una trattativa non si scrive a parte: è l'attività aperta con la scadenza più vicina. Se la completi o la annulli, la prossima azione si aggiorna. Una trattativa senza attività aperte mostra "Nessuna azione pianificata".

### Follow-up suggeriti

In background il programma crea attività **suggerite** (una sola volta per situazione) quando:

| Situazione | Suggerimento (valori predefiniti) |
|---|---|
| La trattativa passa a "Primo contatto effettuato" | Follow-up dopo 7 giorni |
| La trattativa passa a "Proposta inviata" | Follow-up alla proposta dopo 5 giorni |
| La trattativa resta "In attesa di risposta" da 10 giorni | Valutare un sollecito |

I giorni sono regole di configurazione e possono cambiare.

Un suggerimento è contrassegnato come tale. Puoi **accettarlo** (diventa un'attività normale) oppure **rifiutarlo** (viene annullato). Il programma non scrive e non invia nulla al posto tuo.

## 3. Proposte economiche

Nella scheda di una trattativa, scheda **Proposte**, registri le condizioni offerte o richieste.

- Ogni modifica crea una **nuova versione**: lo storico resta consultabile, la più recente è in alto.
- Campi: importo e valuta, condizioni, data di invio, validità, note. Tutti facoltativi: nessun importo è precompilato.
- Stato: **Bozza**, **Inviata**, **Accettata**, **Rifiutata**, **Sostituita**. Passando a "Inviata" la data di invio si compila da sola.

Il programma **non invia** la proposta: registra solo ciò che hai concordato o spedito.

## 4. Date, repliche e calendario

### Ingaggi e repliche

Nella scheda **Date** di una trattativa crei un **ingaggio** (titolo, luogo, note) e vi aggiungi le **repliche**: ciascuna con inizio, fine facoltativa, luogo e note.

Stato dell'ingaggio: **Ipotesi**, **Opzionata**, **Confermata**, **Svolta**, **Annullata**.

### Pagina Calendario

Mostra le repliche (e, se vuoi, le scadenze delle attività) nei prossimi giorni. Da qui puoi:

- **Importare un file `.ics`** (**Importa .ics**): max 2 MB. Le date già presenti non vengono duplicate (si confronta l'identificativo dell'evento). Degli eventi ricorrenti si importa solo la prima occorrenza. Alla fine ricevi un riepilogo: importate, duplicate, saltate, avvisi.
- **Esportare** le date in `.ics`, tutte oppure una singola replica, da aprire in Google Calendar, Outlook, Apple Calendar. Le repliche annullate sono esportate come annullate.

### Link segreto del feed

Per vedere le date nel tuo calendario esterno e tenerle aggiornate, puoi attivare un **feed `.ics` con link segreto** (Impostazioni, sezione calendario).

- Il link viene mostrato **una sola volta**, quando lo generi: copialo subito. Se lo perdi, generane uno nuovo.
- **Rigenerare** il link rende inutilizzabile il precedente. **Disattivare** il feed lo spegne.
- Chiunque abbia il link vede le tue date (solo lettura, senza altre credenziali): trattalo come una password e non condividerlo.
- Il feed contiene le repliche, non le attività.

## 5. Materiali come link

Nella pagina **Materiali** (e dalla scheda di una produzione o di una trattativa) raccogli dossier, video, foto e documenti **come link**: il programma non carica né conserva file.

- Sono ammessi solo indirizzi `http` o `https` (Drive, YouTube, ecc.).
- Tipo: **Video**, **Audio**, **Documento**, **Immagine**, **Altro**. Titolo e note a piacere.
- Controlla che il link sia condivisibile con chi lo riceverà.

## 6. Email (IMAP in sola lettura)

Puoi collegare la casella email per vedere nella trattativa i messaggi scambiati.

- **Sola lettura.** Il programma legge la posta, non può inviare, rispondere, spostare o cancellare. Non c'è **nessun invio automatico**.
- Configurazione in **Impostazioni, sezione Email**: server, porta, sicurezza (connessione cifrata obbligatoria), utente, password, cartella. Il pulsante di prova verifica i dati senza salvarli. La password è conservata cifrata e non è mai mostrata.
- La sincronizzazione parte da sola ogni pochi minuti; all'inizio scarica solo gli ultimi giorni. Puoi richiederla subito.
- I messaggi sono abbinati a trattative e contatti automaticamente (per conversazione o indirizzo). Quelli non abbinati si collegano a mano.
- **Apri in webmail**: se in Impostazioni hai inserito il modello di link alla tua webmail, il pulsante apre il messaggio; altrimenti copia l'oggetto per cercarlo a mano nella webmail. Il modello usa i segnaposto `{messageId}`, `{subject}`, `{from}`, `{uid}` e deve iniziare con `https://`.
- **Modelli di email**: producono una **bozza** da copiare nel tuo client di posta, con i dati della trattativa. I dati mancanti restano segnati come "[... da completare]".

## 7. Report ed export CSV

La pagina **Report** mostra, con filtro per campagna e periodo (data di creazione della trattativa):

- **Conversione**: quante trattative arrivano in ogni fase e il tasso di successo per campagna.
- **Tempi**: giorni medi per fase, fino alla conferma e alla prima risposta.
- **Pipeline**: numero e valore per fase. Il valore **pesato** è valore × probabilità; una trattativa senza probabilità conta 0 ed è segnalata, così i totali non sembrano più alti del vero.

Con pochi dati i numeri compaiono come "—": meglio nessun numero che un numero sbagliato.

Dalla stessa pagina scarichi tre **CSV**: trattative, organizzazioni, contatti.

- Formato: UTF-8 con BOM, separatore `;`, apribili direttamente in Excel.
- Le celle che iniziano con `=`, `+`, `-`, `@` sono neutralizzate per evitare che Excel le esegua come formule: un carattere in più all'inizio della cella è voluto.
- I file contengono dati personali di contatto: conservali con cura.

## Domande aperte

`[TODO: da validare con il product owner: elenco definitivo delle regole di follow-up (giorni per fase) e testi delle etichette della UI]`
