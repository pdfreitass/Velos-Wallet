using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Velos.Application.Abstractions;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// <c>select 1</c> pelo mesmo caminho da aplicação (role velos_api, pooler, TLS com a raiz do
/// Supabase). Se isto passa, a connection string, o certificado e a senha estão certos e o projeto
/// não está pausado. Tempo curto: o monitor quer uma resposta, não esperar o timeout padrão.
/// </summary>
public sealed partial class DatabaseHealth(VelosDbContext db, ILogger<DatabaseHealth> logger) : IDatabaseHealth
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public async Task<bool> CanQueryAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            await db.Database.ExecuteSqlRawAsync("select 1", timeout.Token);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogUnavailable(logger, ex);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Banco indisponível no /api/health/ready")]
    private static partial void LogUnavailable(ILogger logger, Exception exception);
}
