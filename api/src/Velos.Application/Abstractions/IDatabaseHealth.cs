namespace Velos.Application.Abstractions;

/// <summary>
/// O banco responde? Usado só pelo /api/health/ready (monitor externo). Nunca lança: falha de
/// conexão, de TLS ou de senha vira <c>false</c>, e o motivo fica só no log.
/// </summary>
public interface IDatabaseHealth
{
    Task<bool> CanQueryAsync(CancellationToken cancellationToken);
}
