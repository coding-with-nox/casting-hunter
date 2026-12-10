namespace CastingRadar.Domain.Entities;

/// <summary>Violazione di una regola di dominio (mappata a 400 dall'API).</summary>
public class DomainValidationException(string message) : Exception(message);
