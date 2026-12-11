using Microsoft.EntityFrameworkCore;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// Sessão do agendador (ADR 0025): abre uma transação e assume o papel <c>velos_jobs</c>, que só
/// executa as funções da 0017 (nenhuma tabela). Mesmo cuidado da <see cref="UserDbSession"/>: o
/// papel morre no fim da transação (<c>is_local = true</c>) e a conexão volta limpa ao pool.
/// </summary>
public sealed class JobDbSession(VelosDbContext db)
{
    public async Task<T> RunAsync<T>(
        Func<VelosDbContext, CancellationToken, Task<T>> work,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(work);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"select set_config('role', 'velos_jobs', true)", cancellationToken);

        var result = await work(db, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}
