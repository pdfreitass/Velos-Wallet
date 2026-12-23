using Velos.Application.Common;
using Velos.Application.Limits;

namespace Velos.Application.Abstractions;

/// <summary>
/// Os limites por categoria (spec 029). O <c>userId</c> vem do <see cref="IUserContext"/>; a
/// implementação filtra por ele além da RLS.
/// </summary>
public interface ICategoryLimitStore
{
    /// <summary>
    /// Todas as categorias de despesa com o gasto do mês que começa em <paramref name="monthStart"/>:
    /// com limite primeiro, da mais usada para a menos; empate e sem limite, por nome (pt-BR).
    /// </summary>
    Task<Result<IReadOnlyList<CategoryLimitRow>>> ListAsync(Guid userId, DateOnly monthStart, CancellationToken cancellationToken);

    /// <param name="limitCents"><c>null</c> tira o limite.</param>
    /// <returns><c>false</c> se a categoria não existe para este usuário.</returns>
    Task<Result<bool>> SetAsync(Guid userId, Guid categoryId, long? limitCents, CancellationToken cancellationToken);
}
