using Velos.Domain.Cards;

namespace Velos.Domain.Tests.Cards;

/// <summary>RN2, RN3 e RN4 da spec 016.</summary>
public class InvoiceCalendarTests
{
    // Cartão de exemplo: fecha no dia 27, vence no dia 7.
    private static readonly InvoiceCalendar Card = new(ClosingDay: 27, DueDay: 7);

    [Fact]
    public void Ca1_a_purchase_on_dec_10_falls_in_the_january_invoice()
    {
        var invoice = Card.InvoiceFor(new DateOnly(2026, 12, 10));

        Assert.Equal(new DateOnly(2026, 11, 28), invoice.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 27), invoice.ClosingDate);
        Assert.Equal(new DateOnly(2027, 1, 7), invoice.DueDate);
        Assert.Equal(new InvoiceMonth(2027, 1), invoice.Month);
    }

    [Fact]
    public void Ca1_the_second_parcel_on_jan_10_falls_in_the_february_invoice()
    {
        var invoice = Card.InvoiceFor(new DateOnly(2027, 1, 10));

        Assert.Equal(new DateOnly(2027, 2, 7), invoice.DueDate);
        Assert.Equal(new InvoiceMonth(2027, 2), invoice.Month);
    }

    [Fact]
    public void Ca4_the_closing_day_belongs_to_the_invoice_that_closes_and_the_next_day_to_the_next_one()
    {
        Assert.Equal(new InvoiceMonth(2027, 1), Card.InvoiceFor(new DateOnly(2026, 12, 27)).Month);
        Assert.Equal(new InvoiceMonth(2027, 2), Card.InvoiceFor(new DateOnly(2026, 12, 28)).Month);
    }

    [Fact]
    public void Rn4_due_day_after_closing_day_is_in_the_same_month()
    {
        var card = new InvoiceCalendar(ClosingDay: 3, DueDay: 10);

        var invoice = card.InvoiceFor(new DateOnly(2027, 3, 2));

        Assert.Equal(new DateOnly(2027, 3, 3), invoice.ClosingDate);
        Assert.Equal(new DateOnly(2027, 3, 10), invoice.DueDate);
        Assert.Equal(new InvoiceMonth(2027, 3), invoice.Month);
    }

    [Fact]
    public void Rn4_equal_days_mean_the_next_month()
    {
        var invoice = new InvoiceCalendar(ClosingDay: 10, DueDay: 10).InvoiceFor(new DateOnly(2027, 3, 5));

        Assert.Equal(new DateOnly(2027, 4, 10), invoice.DueDate);
    }

    [Fact]
    public void Rn2_day_31_is_the_last_day_of_shorter_months()
    {
        var card = new InvoiceCalendar(ClosingDay: 31, DueDay: 10);

        var february = card.InvoiceFor(new DateOnly(2027, 2, 15));
        Assert.Equal(new DateOnly(2027, 2, 1), february.PeriodStart);        // janeiro fechou no dia 31
        Assert.Equal(new DateOnly(2027, 2, 28), february.ClosingDate);

        var march = card.InvoiceFor(new DateOnly(2027, 3, 1));
        Assert.Equal(new DateOnly(2027, 3, 1), march.PeriodStart);           // o dia seguinte a 28/02
        Assert.Equal(new DateOnly(2027, 3, 31), march.ClosingDate);
        Assert.Equal(new DateOnly(2027, 4, 10), march.DueDate);

        var leap = card.InvoiceFor(new DateOnly(2028, 2, 29));
        Assert.Equal(new DateOnly(2028, 2, 29), leap.ClosingDate);
    }

    [Fact]
    public void Rn2_due_day_31_also_clamps()
    {
        var invoice = new InvoiceCalendar(ClosingDay: 20, DueDay: 31).InvoiceFor(new DateOnly(2027, 2, 10));

        Assert.Equal(new DateOnly(2027, 2, 28), invoice.DueDate);
    }

    [Fact]
    public void Invoice_by_month_is_the_one_named_after_the_due_month()
    {
        var invoice = Card.ForMonth(new InvoiceMonth(2027, 1));

        Assert.Equal(new DateOnly(2026, 11, 28), invoice.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 27), invoice.ClosingDate);
        Assert.Equal(new DateOnly(2027, 1, 7), invoice.DueDate);
    }

    [Fact]
    public void For_month_and_invoice_for_agree_on_every_day_of_a_year()
    {
        foreach (var card in new[] { Card, new InvoiceCalendar(31, 10), new InvoiceCalendar(3, 10), new InvoiceCalendar(29, 5) })
        {
            for (var day = new DateOnly(2027, 1, 1); day.Year == 2027; day = day.AddDays(1))
            {
                var invoice = card.InvoiceFor(day);

                Assert.InRange(day, invoice.PeriodStart, invoice.ClosingDate);
                Assert.Equal(invoice, card.ForMonth(invoice.Month));
            }
        }
    }

    [Theory]
    [InlineData("2027-01", true)]
    [InlineData("2027-12", true)]
    [InlineData("2027-13", false)]
    [InlineData("2027-1", false)]
    [InlineData("janeiro", false)]
    [InlineData("", false)]
    public void Month_is_parsed_from_yyyy_mm(string text, bool valid)
    {
        Assert.Equal(valid, InvoiceMonth.TryParse(text, out _));
    }

    [Theory]
    [InlineData(2027, 2, 31, 28)]
    [InlineData(2028, 2, 31, 29)]
    [InlineData(2027, 4, 31, 30)]
    [InlineData(2027, 1, 31, 31)]
    [InlineData(2027, 2, 7, 7)]
    public void Rn2_clamped_day_is_the_last_day_of_shorter_months(int year, int month, int day, int expected) =>
        Assert.Equal(new DateOnly(year, month, expected), new InvoiceMonth(year, month).ClampedDay(day));

    [Fact]
    public void Month_prints_as_yyyy_mm() =>
        Assert.Equal("2027-01", new InvoiceMonth(2027, 1).ToString());
}
