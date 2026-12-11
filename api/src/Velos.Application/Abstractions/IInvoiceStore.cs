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
}
