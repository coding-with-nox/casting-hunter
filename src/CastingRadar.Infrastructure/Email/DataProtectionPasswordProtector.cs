using System.Security.Cryptography;
using CastingRadar.Application.Crm;
using Microsoft.AspNetCore.DataProtection;

namespace CastingRadar.Infrastructure.Email;

/// <summary>Cifra la password IMAP con ASP.NET Data Protection (chiavi condivise tra Api e Worker).</summary>
public sealed class DataProtectionPasswordProtector(IDataProtectionProvider provider) : IPasswordProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("CastingRadar.Crm.ImapPassword.v1");

    public string Protect(string plainText) => _protector.Protect(plainText);

    public string? Unprotect(string protectedValue)
    {
        try { return _protector.Unprotect(protectedValue); }
        catch (CryptographicException) { return null; }
    }
}
