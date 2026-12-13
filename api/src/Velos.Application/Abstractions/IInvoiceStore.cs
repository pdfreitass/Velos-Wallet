using Velos.Application.Cards;
using Velos.Application.Common;

namespace Velos.Application.Abstractions;

/// <summary>
/// As linhas e os totais de um período da fatura (spec 016, RN10). O <c>userId</c> vem SEMPRE do
/// <see cref="IUserContext"/>; a implementação filtra por ele além da RLS.
/// </summary>
public interface IInvoiceStore
{
    /// <summary>
    /// As compras e estornos do período e os pagamentos DESTA fatura (spec 025, RN1): as transferências
    /// para o cartão depois do fechamento, até o fechamento seguinte, inclusive. O pagamento no dia do
    /// fechamento paga a fatura anterior, porque esta só fecha no fim do dia.
    /// </summary>
    /// <param name="periodStart">Primeiro dia do período (o dia seguinte ao fechamento anterior).</param>
    /// <param name="closingDate">O dia do fechamento, inclusive.</param>
    /// <param name="nextClosingDate">O fechamento da fatura seguinte: o fim da janela dos pagamentos.</param>
    Task<Result<InvoicePeriod>> GetPeriodAsync(
        Guid userId, Guid cardId, DateOnly periodStart, DateOnly closingDate, DateOnly nextClosingDate,
        CancellationToken cancellationToken);

    /// <summary>
    /// Só as linhas do <see cref="GetPeriodAsync"/>, sem as somas: para quem já as pediu ao
    /// <see cref="GetTotalsAsync"/> (a tela sem mês escolhe a fatura pelas somas, spec 025 RN8, e não
    /// soma de novo). Compras e pagamentos têm cada um o seu teto, para um grupo nunca esconder o outro.
    /// </summary>
    Task<Result<InvoiceLines>> GetLinesAsync(
        Guid userId, Guid cardId, DateOnly periodStart, DateOnly closingDate, DateOnly nextClosingDate,
        CancellationToken cancellationToken);

    /// <summary>
    /// Só as somas de vários períodos, numa sessão e numa consulta (spec 023): a mesma conta do
    /// <see cref="GetPeriodAsync"/>, sem as linhas. Um item por período pedido, na mesma ordem; o
    /// período sem lançamentos (ou de cartão que não é da pessoa) vem com zero.
    /// </summary>
    /// <param name="periods">No máximo <see cref="MaxTotalsPeriods"/>.</param>
    Task<Result<IReadOnlyList<InvoicePeriodTotals>>> GetTotalsAsync(
        Guid userId, IReadOnlyList<InvoicePeriodKey> periods, CancellationToken cancellationToken);

    /// <summary>
    /// O que o cartão já devia antes desta fatura (spec 025, RN9): o saldo inicial e as compras de antes do
    /// período, menos os estornos e os pagamentos até o fechamento. Nunca negativo. Soma o histórico do
    /// cartão: pedir só quando os pagamentos passam do total.
    /// </summary>
    Task<Result<long>> GetPreviousDebtAsync(
        Guid userId, Guid cardId, DateOnly periodStart, DateOnly closingDate, CancellationToken cancellationToken);

    /// <summary>50 contas por pessoa (cota da migration 0023) × 2 períodos por cartão.</summary>
    public const int MaxTotalsPeriods = 100;
}
