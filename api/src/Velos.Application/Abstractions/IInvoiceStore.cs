using Velos.Application.Cards;
using Velos.Application.Common;

namespace Velos.Application.Abstractions;

/// <summary>
/// As linhas e os totais de um período da fatura (spec 016, RN10). O <c>userId</c> vem SEMPRE do
/// <see cref="IUserContext"/>; a implementação filtra por ele além da RLS.
/// </summary>
public interface IInvoiceStore
{
    /// <param name="periodStart">Primeiro dia do período (o dia seguinte ao fechamento anterior).</param>
    /// <param name="closingDate">O dia do fechamento, inclusive.</param>
    Task<Result<InvoicePeriod>> GetPeriodAsync(
        Guid userId, Guid cardId, DateOnly periodStart, DateOnly closingDate, CancellationToken cancellationToken);

    /// <summary>
    /// Só as somas de vários períodos, numa sessão e numa consulta (spec 023): a mesma conta do
    /// <see cref="GetPeriodAsync"/>, sem as linhas. Um item por período pedido, na mesma ordem; o
    /// período sem lançamentos (ou de cartão que não é da pessoa) vem com zero.
    /// </summary>
    /// <param name="periods">No máximo <see cref="MaxTotalsPeriods"/>.</param>
    Task<Result<IReadOnlyList<InvoicePeriodTotals>>> GetTotalsAsync(
        Guid userId, IReadOnlyList<InvoicePeriodKey> periods, CancellationToken cancellationToken);

    /// <summary>50 contas por pessoa (cota da migration 0023) × 2 períodos por cartão.</summary>
    public const int MaxTotalsPeriods = 100;
}
