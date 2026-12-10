# Tag di ricerca

Branch: `feat/search-tags`. Specifica UX: `docs/ux/search-tags-spec.md`.

## Scopo

I tag affinano la ricerca: decidono quali annunci vedere. Ci sono due insiemi separati, uno per i **Casting** e uno per i **Bandi**. Si gestiscono dalla pagina `/tag`.

## Tipi di tag

| Tipo | Regola |
|---|---|
| Da includere | L'annuncio deve contenere almeno uno di questi termini. Se non ce ne sono, non filtra. |
| Obbligatori | L'annuncio deve contenerli tutti. |
| Da escludere | Basta un termine per escludere l'annuncio. |

## Come avviene il match

Il termine viene cercato in titolo e descrizione.

- Maiuscole e accenti sono ignorati.
- Vale la parola intera: `attrice` non corrisponde a `trattrice`.
- Un `*` finale indica un prefisso: `attri*` corrisponde ad attrice, attrici, attrito.
- Le frasi di più parole tollerano spazi o a-capo multipli tra le parole.
- Lunghezza massima del termine: 60 caratteri.

## Effetto sugli annunci

- Gli annunci che non passano i tag sono **nascosti in lettura**. Non vengono mai scartati né cancellati.
- L'interruttore **Mostra esclusi** (`?esclusi=1`) li rende visibili, ciascuno con il motivo dell'esclusione.
- Il contatore **"N esclusi dai tag"** indica quanti annunci sono nascosti.
- Le notifiche Telegram dei nuovi casting partono solo per quelli che passano i tag Casting.

## API

| Metodo | Percorso | Note |
|---|---|---|
| GET | `/api/tags?scope=Casting\|Bandi` | Elenco dei tag dell'insieme. |
| POST | `/api/tags` | Body `{scope, mode, term}`. Risposte: 201 creato, 400 non valido, 409 duplicato. |
| DELETE | `/api/tags/{id}` | Rimuove il tag. |

Sugli elenchi:

- `GET /api/castings` e `GET /api/bandi` accettano `showExcluded`.
- Le risposte includono i campi `excludedReason` e `matchedTags`.
- L'header `X-Excluded-Count` riporta il numero di annunci esclusi dai tag.

## Migrazione e cambio di comportamento

La migrazione `20261210181932_AddSearchTags` converte le vecchie parole escluse dei bandi in tag Bandi di tipo Da escludere, con `*` finale. L'endpoint `/api/bandi/exclusions` resta come alias.

Cambia il comportamento:

| | Prima | Ora |
|---|---|---|
| Quando agisce | In acquisizione: i bandi corrispondenti venivano scartati | In lettura: i bandi vengono nascosti e restano recuperabili |
| Tipo di match | Sottostringa | Parola intera o prefisso (`*`) |
