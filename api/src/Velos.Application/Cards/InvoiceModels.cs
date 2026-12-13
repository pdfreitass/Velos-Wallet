using Velos.Application.Transactions;
using Velos.Domain.Cards;

namespace Velos.Application.Cards;

/// <summary>
/// Uma fatura do cartão (spec 016). <see cref="Month"/> e <see cref="OpenMonth"/> em <c>yyyy-MM</c>
/// (o mês do VENCIMENTO, RN4); a aberta é a que recebe as compras de hoje.
/// <see cref="TotalCents"/> = despesas − estornos do período (RN10): é o valor a pagar.
/// <see cref="PaymentsCents"/> e <see cref="Payments"/> são os pagamentos DESTA fatura (spec 025, RN1):
/// as transferências para o cartão depois do fechamento, até o fechamento seguinte.
/// <see cref="PaymentStatus"/>, <see cref="RemainingCents"/>, <see cref="OverpaidCents"/> e
/// <see cref="PreviousDebtPaidCents"/> só existem na fatura fechada (spec 025, RN2 a RN4 e RN9); na aberta e
/// nas futuras vêm <c>null</c> (RN3).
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
    InvoicePaymentStatus? PaymentStatus,
    long? RemainingCents,
    long? OverpaidCents,
    long? PreviousDebtPaidCents,
    long? CreditLimitCents,
    long? AvailableCents,
    IReadOnlyList<TransactionListItem> Items,
    IReadOnlyList<TransactionListItem> Payments);

/// <summary>Um período de fatura a somar (spec 023): o cartão, o primeiro dia e o fechamento, inclusive.</summary>
public sealed record InvoicePeriodKey(Guid CardId, DateOnly PeriodStart, DateOnly ClosingDate);

/// <summary>Só as somas de um período (spec 016, RN10), sem as linhas.</summary>
public sealed record InvoicePeriodTotals(Guid CardId, DateOnly PeriodStart, long TotalCents, long PaymentsCents);

/// <summary>As linhas de uma fatura: compras e estornos do período e, à parte, os pagamentos desta fatura.</summary>
public sealed record InvoiceLines(
    IReadOnlyList<TransactionListItem> Items,
    IReadOnlyList<TransactionListItem> Payments);

/// <summary>O que o banco devolve para um período: as linhas e as somas (feitas no SQL).</summary>
public sealed record InvoicePeriod(
    long TotalCents,
    long PaymentsCents,
    IReadOnlyList<TransactionListItem> Items,
    IReadOnlyList<TransactionListItem> Payments);
