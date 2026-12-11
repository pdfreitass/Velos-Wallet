using Velos.Application.Reminders;
using Velos.Domain.Reminders;

namespace Velos.Application.Abstractions;

/// <summary>Envio de Web Push (RFC 8291 + VAPID, ADR 0025). Nunca lança por resposta do serviço de push.</summary>
public interface IPushSender
{
    /// <summary><c>false</c> sem chave VAPID: os lembretes ficam indisponíveis.</summary>
    bool IsConfigured { get; }

    /// <summary>Chave pública VAPID em base64url, ou <c>null</c> sem configuração.</summary>
    string? PublicKey { get; }

    Task<PushOutcome> SendAsync(PushTarget target, ReminderMessage message, CancellationToken cancellationToken);
}
