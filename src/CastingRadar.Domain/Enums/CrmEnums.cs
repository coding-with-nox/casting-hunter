using System.Text.Json.Serialization;

namespace CastingRadar.Domain.Enums;

/// <summary>Le 12 fasi della pipeline commerciale (spec §5.1). Salvate come stringa.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OpportunityStage
{
    DaQualificare,
    DaContattare,
    PrimoContattoEffettuato,
    InAttesaDiRisposta,
    RispostaRicevuta,
    ApprofondimentoRichiesto,
    Trattativa,
    PropostaInviata,
    Confermato,
    Perso,
    DaRicontattareInFuturo,
    Sospeso,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OpportunityPriority { Alta, Media, Bassa }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum Reliability { DaVerificare, Verificato, NonAggiornato }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActivityStatus { DaFare, InCorso, Completata, Annullata }

/// <summary>Tipi di attività (spec §6.1).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActivityType
{
    RicercaInterlocutore,
    VerificaDati,
    EmailIniziale,
    Telefonata,
    MessaggioSocial,
    FollowUp,
    InvioDossier,
    InvioTrailerVideo,
    Incontro,
    Sopralluogo,
    InvioPropostaEconomica,
    Negoziazione,
    CandidaturaBando,
    ConfermaData,
    PromozioneEvento,
    ConsuntivoPostEvento,
    Altro,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ProposalStatus { Bozza, Inviata, Accettata, Rifiutata, Sostituita }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum EngagementStatus { Ipotesi, Opzionata, Confermata, Svolta, Annullata }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MaterialKind { Video, Audio, Documento, Immagine, Altro }

/// <summary>Interno = solo il team; Condivisibile = ammesso nelle comunicazioni esterne.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MaterialVisibility { Interno, Condivisibile }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum EmailDirection { In, Out }
