using CastingRadar.Domain.Entities;

namespace CastingRadar.Application.Interfaces;

public interface INotificationService
{
    Task SendAsync(CastingCall castingCall, CancellationToken cancellationToken = default);

    /// <summary>Avviso di cambio su una pagina monitorata (no-op se Telegram non e' configurato).</summary>
    Task SendPageChangeAsync(string callName, string url, CancellationToken cancellationToken = default);
}
