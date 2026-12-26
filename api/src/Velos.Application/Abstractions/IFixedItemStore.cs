using Velos.Application.Common;
using Velos.Application.FixedItems;
using Velos.Domain.Transactions;

namespace Velos.Application.Abstractions;

/// <summary>
/// As contas fixas (spec 030). O <c>userId</c> vem do <see cref="IUserContext"/>; a implementação filtra por ele
/// além da RLS. Conta fixa de outra pessoa e inexistente têm a mesma resposta. Meses são o dia 1.
/// </summary>
public interface IFixedItemStore
{
    Task<Result<FixedItemsOfMonth>> GetMonthAsync(Guid userId, DateOnly month, CancellationToken cancellationToken);

    /// <summary>
    /// Despesas e receitas de <paramref name="from"/> a <paramref name="until"/> sem conta fixa, sem parcelas,
    /// da mais nova para a mais antiga.
    /// </summary>
    Task<Result<IReadOnlyList<UnlinkedTransaction>>> ListUnlinkedAsync(
        Guid userId, DateOnly from, DateOnly until, CancellationToken cancellationToken);

    Task<Result<FixedItemDetail?>> GetAsync(Guid userId, Guid itemId, CancellationToken cancellationToken);

    Task<Result<Guid>> CreateAsync(
        Guid userId, TransactionType type, FixedItemData data, DateOnly startsOn, CancellationToken cancellationToken);

    /// <returns><c>false</c> se não existe para este usuário.</returns>
    Task<Result<bool>> UpdateAsync(Guid userId, Guid itemId, FixedItemData data, CancellationToken cancellationToken);

    Task<Result<bool>> PauseAsync(Guid userId, Guid itemId, CancellationToken cancellationToken);

    /// <param name="startsOn">Volta a valer daqui: os meses em que ficou pausada não viram atraso.</param>
    Task<Result<bool>> ResumeAsync(Guid userId, Guid itemId, DateOnly startsOn, CancellationToken cancellationToken);

    /// <summary>RN10: os lançamentos ficam.</summary>
    Task<Result<bool>> DeleteAsync(Guid userId, Guid itemId, CancellationToken cancellationToken);

    /// <summary>RN5: cria o lançamento e liga-o ao mês, numa transação só.</summary>
    Task<Result<FixedMonthChange>> SettleAsync(
        Guid userId, Guid itemId, DateOnly month, long amountCents, DateOnly paidOn, CancellationToken cancellationToken);

    /// <summary>RN6: liga um lançamento que já existe.</summary>
    Task<Result<FixedMonthChange>> LinkAsync(
        Guid userId, Guid itemId, DateOnly month, Guid transactionId, CancellationToken cancellationToken);

    Task<Result<FixedMonthChange>> SkipAsync(Guid userId, Guid itemId, DateOnly month, CancellationToken cancellationToken);

    /// <summary>Volta para "falta": desfaz a ligação ou o pulo. O lançamento fica.</summary>
    Task<Result<FixedMonthChange>> UndoAsync(Guid userId, Guid itemId, DateOnly month, CancellationToken cancellationToken);
}
