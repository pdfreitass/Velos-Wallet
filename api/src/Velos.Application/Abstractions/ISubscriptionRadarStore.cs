using Velos.Application.Common;
using Velos.Application.Subscriptions;

namespace Velos.Application.Abstractions;

/// <summary>Spec 027: as despesas que se repetem, achadas e somadas no banco (RLS + filtro pelo usuário).</summary>
public interface ISubscriptionRadarStore
{
    /// <summary>RN1 a RN3 e RN7: no máximo <paramref name="maxItems"/>, as de maior valor primeiro.</summary>
    Task<Result<RecurringExpenses>> FindRecurringAsync(
        Guid userId, RecurringWindow window, int maxItems, CancellationToken cancellationToken);
}
