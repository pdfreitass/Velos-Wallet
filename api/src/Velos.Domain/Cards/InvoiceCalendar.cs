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
public sealed record InvoiceCalendar(int ClosingDay, int DueDay)
{
    /// <summary>A fatura em que cai uma compra feita em <paramref name="date"/>.</summary>
    public Invoice InvoiceFor(DateOnly date)
    {
        var closesThisMonth = date <= DayIn(date.Year, date.Month, ClosingDay);
        var closingMonth = InvoiceMonth.Of(date).AddMonths(closesThisMonth ? 0 : 1);
        return ClosingIn(closingMonth);
    }

    /// <summary>A fatura que vence em <paramref name="month"/> ("fatura de janeiro").</summary>
    public Invoice ForMonth(InvoiceMonth month) => ClosingIn(month.AddMonths(DueInSameMonth ? 0 : -1));

    /// <summary>RN4: vencimento maior que o fechamento = mesmo mês; senão, o mês seguinte.</summary>
    private bool DueInSameMonth => DueDay > ClosingDay;

    private Invoice ClosingIn(InvoiceMonth closingMonth)
    {
        var closing = DayIn(closingMonth, ClosingDay);
        var previousClosing = DayIn(closingMonth.AddMonths(-1), ClosingDay);
        var due = DayIn(closingMonth.AddMonths(DueInSameMonth ? 0 : 1), DueDay);
        return new Invoice(previousClosing.AddDays(1), closing, due);
    }

    private static DateOnly DayIn(InvoiceMonth month, int day) => DayIn(month.Year, month.Month, day);

    /// <summary>RN2: dia 29 a 31 vira o último dia dos meses mais curtos.</summary>
    private static DateOnly DayIn(int year, int month, int day) =>
        new(year, month, Math.Min(day, DateTime.DaysInMonth(year, month)));
}
