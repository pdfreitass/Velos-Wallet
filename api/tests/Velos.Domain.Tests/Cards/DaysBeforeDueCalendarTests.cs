using Velos.Domain.Cards;

namespace Velos.Domain.Tests.Cards;

/// <summary>Spec 026: a fatura que fecha N dias antes do vencimento (RN1 a RN3).</summary>
public class DaysBeforeDueCalendarTests
{
    // A Cresol: vence no dia 7 e fecha 11 dias antes.
    private static readonly DaysBeforeDueCalendar Cresol = new(DaysBeforeDue: 11, DueDay: 7);

    [Fact]
    public void Ca1_the_march_invoice_closes_on_february_24()
    {
        var march = Cresol.ForMonth(new InvoiceMonth(2027, 3));

        Assert.Equal(new DateOnly(2027, 1, 28), march.PeriodStart);
        Assert.Equal(new DateOnly(2027, 2, 24), march.ClosingDate);
        Assert.Equal(new DateOnly(2027, 3, 7), march.DueDate);
        Assert.Equal(new InvoiceMonth(2027, 3), march.Month);
    }

    [Fact]
    public void Ca1_the_december_invoice_closes_on_november_26()
    {
        var december = Cresol.ForMonth(new InvoiceMonth(2026, 12));

        Assert.Equal(new DateOnly(2026, 10, 28), december.PeriodStart);
        Assert.Equal(new DateOnly(2026, 11, 26), december.ClosingDate);
        Assert.Equal(new DateOnly(2026, 12, 7), december.DueDate);
    }

    [Fact]
    public void Ca1_a_purchase_on_november_27_falls_in_january()
    {
        Assert.Equal(new InvoiceMonth(2026, 12), Cresol.InvoiceFor(new DateOnly(2026, 11, 26)).Month);
        Assert.Equal(new InvoiceMonth(2027, 1), Cresol.InvoiceFor(new DateOnly(2026, 11, 27)).Month);
        Assert.Equal(new DateOnly(2026, 12, 27), Cresol.InvoiceFor(new DateOnly(2026, 11, 27)).ClosingDate);
    }

    [Fact]
    public void Rn2_due_day_31_is_the_last_day_of_shorter_months()
    {
        var card = new DaysBeforeDueCalendar(DaysBeforeDue: 10, DueDay: 31);

        var february = card.ForMonth(new InvoiceMonth(2027, 2));
        Assert.Equal(new DateOnly(2027, 2, 28), february.DueDate);
        Assert.Equal(new DateOnly(2027, 2, 18), february.ClosingDate);

        var march = card.ForMonth(new InvoiceMonth(2027, 3));
        Assert.Equal(new DateOnly(2027, 2, 19), march.PeriodStart);
        Assert.Equal(new DateOnly(2027, 3, 21), march.ClosingDate);

        var leap = card.ForMonth(new InvoiceMonth(2028, 2));
        Assert.Equal(new DateOnly(2028, 2, 29), leap.DueDate);
        Assert.Equal(new DateOnly(2028, 2, 19), leap.ClosingDate);
    }

    [Fact]
    public void Rn5_twenty_five_days_before_day_1_can_skip_to_two_months_ahead()
    {
        var card = new DaysBeforeDueCalendar(DaysBeforeDue: 25, DueDay: 1);

        Assert.Equal(new DateOnly(2027, 2, 4), card.ForMonth(new InvoiceMonth(2027, 3)).ClosingDate);

        var invoice = card.InvoiceFor(new DateOnly(2027, 2, 28));
        Assert.Equal(new InvoiceMonth(2027, 4), invoice.Month);
        Assert.Equal(new DateOnly(2027, 3, 7), invoice.ClosingDate);
    }

    [Fact]
    public void For_month_and_invoice_for_agree_on_every_day_of_two_years()
    {
        var cards = new[]
        {
            Cresol, new DaysBeforeDueCalendar(10, 31), new DaysBeforeDueCalendar(25, 1),
            new DaysBeforeDueCalendar(1, 15), new DaysBeforeDueCalendar(25, 31),
        };
        foreach (var card in cards)
        {
            for (var day = new DateOnly(2027, 1, 1); day.Year <= 2028; day = day.AddDays(1))
            {
                var invoice = card.InvoiceFor(day);

                Assert.InRange(day, invoice.PeriodStart, invoice.ClosingDate);
                Assert.Equal(invoice, card.ForMonth(invoice.Month));
            }
        }
    }

    [Fact]
    public void The_invoices_are_back_to_back()
    {
        for (var month = new InvoiceMonth(2027, 1); month.Year < 2029; month = month.AddMonths(1))
        {
            Assert.Equal(Cresol.ForMonth(month).ClosingDate.AddDays(1), Cresol.ForMonth(month.AddMonths(1)).PeriodStart);
        }
    }

    [Fact]
    public void The_card_calendar_follows_the_days_the_card_has()
    {
        Assert.Equal(new InvoiceCalendar(27, 7), CardCalendar.Of(closingDay: 27, closingDaysBeforeDue: null, dueDay: 7));
        Assert.Equal(Cresol, CardCalendar.Of(closingDay: null, closingDaysBeforeDue: 11, dueDay: 7));
        Assert.Null(CardCalendar.Of(null, null, null));
        Assert.Null(CardCalendar.Of(null, null, 7));
        Assert.Null(CardCalendar.Of(27, null, null));
        Assert.Null(CardCalendar.Of(27, 11, 7));
    }

    [Fact]
    public void The_card_calendar_fails_closed_out_of_range()
    {
        Assert.Null(CardCalendar.Of(null, 26, 7));
        Assert.Null(CardCalendar.Of(null, 0, 7));
        Assert.Null(CardCalendar.Of(null, 11, 0));
        Assert.Null(CardCalendar.Of(40, null, 7));
        Assert.Null(CardCalendar.Of(27, null, 32));
    }
}
