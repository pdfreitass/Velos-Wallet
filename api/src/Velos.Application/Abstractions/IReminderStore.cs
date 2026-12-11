using Velos.Application.Common;
using Velos.Application.Reminders;

namespace Velos.Application.Abstractions;

/// <summary>Preferências e aparelhos da própria pessoa, pela sessão do usuário (RLS).</summary>
public interface IReminderStore
{
    Task<Result<ReminderState>> GetAsync(Guid userId, CancellationToken cancellationToken);

    Task<Result<Unit>> SaveSettingsAsync(Guid userId, ReminderSettings settings, CancellationToken cancellationToken);

    /// <summary>Grava o aparelho (RN7: muda o dono se o endereço já era de outra conta) e cria as preferências padrão, se faltarem.</summary>
    Task<Result<Unit>> SaveDeviceAsync(Guid userId, PushDevice device, CancellationToken cancellationToken);

    /// <summary><c>false</c> se o aparelho não existia (ou era de outra pessoa).</summary>
    Task<Result<bool>> RemoveDeviceAsync(Guid userId, string endpoint, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<PushTarget>>> ListDevicesAsync(Guid userId, CancellationToken cancellationToken);
}
