using System.Security.Cryptography;
using System.Text;

namespace CastingRadar.Domain.Entities;

/// <summary>
/// Link segreto del feed calendario (.ics). Del token e' salvato solo l'hash SHA-256: il valore in chiaro
/// esiste unicamente nella risposta della rotazione.
/// </summary>
public class CalendarFeedSetting
{
    public Guid Id { get; private set; }
    public bool Enabled { get; private set; }
    public string? TokenHash { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private CalendarFeedSetting() { }

    public static CalendarFeedSetting CreateDisabled() =>
        new() { Id = Guid.NewGuid(), UpdatedAt = DateTime.UtcNow };

    public static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>Genera un nuovo token (32 byte, base64url), salva l'hash, abilita il feed e restituisce il token in chiaro.</summary>
    public string Rotate()
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        TokenHash = HashToken(token);
        Enabled = true;
        UpdatedAt = DateTime.UtcNow;
        return token;
    }

    public void Disable()
    {
        Enabled = false;
        TokenHash = null;
        UpdatedAt = DateTime.UtcNow;
    }

    public bool Matches(string? token)
    {
        if (!Enabled || TokenHash is null || string.IsNullOrEmpty(token)) return false;
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(TokenHash), Encoding.ASCII.GetBytes(HashToken(token)));
    }
}
