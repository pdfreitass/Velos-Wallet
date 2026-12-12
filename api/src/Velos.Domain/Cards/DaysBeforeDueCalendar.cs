namespace Velos.Domain.Cards;

/// <summary>
/// Spec 026, RN2: o vencimento é um dia do mês (29 a 31 viram o último dia dos meses curtos) e o
/// fechamento é o vencimento menos <see cref="DaysBeforeDue"/> dias. A Cresol, por exemplo, vence no
/// dia 7 e fecha 11 dias antes: em 27/12, mas em 26/11 e 24/02.
/// </summary>
public sealed record DaysBeforeDueCalendar(int DaysBeforeDue, int DueDay) : IInvoiceCalendar
{
    public Invoice InvoiceFor(DateOnly purchaseDate)
    {
        // O fechamento do mês da data já é anterior a qualquer dia do mês seguinte; com N até 25,
        // a fatura certa está no máximo dois meses à frente.
        var invoice = ForMonth(InvoiceMonth.Of(purchaseDate));
        while (purchaseDate > invoice.ClosingDate) invoice = ForMonth(invoice.Month.AddMonths(1));
        return invoice;
    }

    public Invoice ForMonth(InvoiceMonth month)
    {
        var due = month.ClampedDay(DueDay);
        var previousClosing = month.AddMonths(-1).ClampedDay(DueDay).AddDays(-DaysBeforeDue);
        return new Invoice(previousClosing.AddDays(1), due.AddDays(-DaysBeforeDue), due);
    }
}
