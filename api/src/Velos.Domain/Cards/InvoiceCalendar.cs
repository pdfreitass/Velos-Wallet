namespace Velos.Domain.Cards;

/// <summary>Uma fatura: o período de compras (RN3), o fechamento, o vencimento e o mês que lhe dá nome.</summary>
public sealed record Invoice(DateOnly PeriodStart, DateOnly ClosingDate, DateOnly DueDate)
{
    public InvoiceMonth Month => InvoiceMonth.Of(DueDate);
}

/// <summary>
/// RN2, RN3 e RN4 da spec 016. A fatura não é guardada: sai dos dois dias do cartão e da data das
/// transações (ADR 0024).
/// </summary>
public sealed record InvoiceCalendar(int ClosingDay, int DueDay) : IInvoiceCalendar
{
    /// <summary>A fatura em que cai uma compra feita em <paramref name="purchaseDate"/>.</summary>
    public Invoice InvoiceFor(DateOnly purchaseDate)
    {
        var closesThisMonth = purchaseDate <= InvoiceMonth.Of(purchaseDate).ClampedDay(ClosingDay);
        var closingMonth = InvoiceMonth.Of(purchaseDate).AddMonths(closesThisMonth ? 0 : 1);
        return ClosingIn(closingMonth);
    }

    /// <summary>A fatura que vence em <paramref name="month"/> ("fatura de janeiro").</summary>
    public Invoice ForMonth(InvoiceMonth month) => ClosingIn(month.AddMonths(DueInSameMonth ? 0 : -1));

    /// <summary>RN4: vencimento maior que o fechamento = mesmo mês; senão, o mês seguinte.</summary>
    private bool DueInSameMonth => DueDay > ClosingDay;

    private Invoice ClosingIn(InvoiceMonth closingMonth)
    {
        var closing = closingMonth.ClampedDay(ClosingDay);
        var previousClosing = closingMonth.AddMonths(-1).ClampedDay(ClosingDay);
        var due = closingMonth.AddMonths(DueInSameMonth ? 0 : 1).ClampedDay(DueDay);
        return new Invoice(previousClosing.AddDays(1), closing, due);
    }
}
