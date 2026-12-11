using Velos.Application.Transactions;

namespace Velos.Application.Cards;

/// <summary>
/// Uma fatura do cartão (spec 016). <see cref="Month"/> e <see cref="OpenMonth"/> em <c>yyyy-MM</c>
/// (o mês do VENCIMENTO, RN4); a aberta é a que recebe as compras de hoje.
/// <see cref="TotalCents"/> = despesas − estornos do período (RN10): é o valor a pagar.
/// Pagamentos (transferências para o cartão) ficam à parte (<see cref="Payments"/>).
/// </summary>
public sealed record InvoiceView(
    Guid AccountId,
    string AccountName,
    string Month,
    string OpenMonth,
    DateOnly PeriodStart,
    DateOnly ClosingDate,
    DateOnly DueDate,
    long TotalCents,
    long PaymentsCents,
    long? CreditLimitCents,
    long? AvailableCents,
    IReadOnlyList<TransactionListItem> Items,
    IReadOnlyList<TransactionListItem> Payments);

/// <summary>Um período de fatura a somar (spec 023): o cartão, o primeiro dia e o fechamento, inclusive.</summary>
public sealed record InvoicePeriodKey(Guid CardId, DateOnly PeriodStart, DateOnly ClosingDate);

/// <summary>Só as somas de um período (spec 016, RN10), sem as linhas.</summary>
public sealed record InvoicePeriodTotals(Guid CardId, DateOnly PeriodStart, long TotalCents, long PaymentsCents);

/// <summary>O que o banco devolve para um período: as linhas e as somas (feitas no SQL).</summary>
public sealed record InvoicePeriod(
    long TotalCents,
    long PaymentsCents,
    IReadOnlyList<TransactionListItem> Items,
    IReadOnlyList<TransactionListItem> Payments);
