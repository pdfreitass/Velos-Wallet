using Velos.Domain.Cards;

namespace Velos.Domain.Tests.Cards;

/// <summary>Qual fatura o Início mostra e quanto falta pagar (spec 023, RN2 a RN4).</summary>
public class NextInvoiceRulesTests
{
    // Cartão que fecha dia 27 e vence dia 7.
    private static readonly InvoiceCalendar Calendar = new(27, 7);
    private static readonly Invoice Closed = Calendar.ForMonth(new InvoiceMonth(2026, 12)); // 28/10–27/11, vence 7/12
    private static readonly Invoice Open = Calendar.ForMonth(new InvoiceMonth(2027, 1));    // 28/11–27/12, vence 7/1

    [Fact]
    public void Ca1_before_the_due_date_the_closed_invoice_is_shown_in_full()
    {
        var next = Pick(new DateOnly(2026, 12, 1), closedTotal: 120_000, paid: 0, openTotal: 30_000);

        Assert.Equal((Closed, NextInvoiceStatus.Closed), (next.Invoice, next.Status));
        Assert.Equal((120_000L, 120_000L, 0L), (next.AmountCents, next.TotalCents, next.PaidCents));
    }

    [Fact]
    public void Ca2_payments_after_the_closing_reduce_what_is_left()
    {
        var next = Pick(new DateOnly(2026, 12, 1), closedTotal: 120_000, paid: 50_000, openTotal: 30_000);

        Assert.Equal(NextInvoiceStatus.Closed, next.Status);
        Assert.Equal((70_000L, 120_000L, 50_000L), (next.AmountCents, next.TotalCents, next.PaidCents));
    }

    [Fact]
    public void On_the_due_date_itself_the_closed_invoice_is_still_shown()
    {
        Assert.Equal(NextInvoiceStatus.Closed,
            Pick(new DateOnly(2026, 12, 7), closedTotal: 120_000, paid: 0, openTotal: 0).Status);
    }

    [Theory]
    [InlineData(2026, 12, 1, 120_000, 120_000)] // paga inteira antes do vencimento
    [InlineData(2026, 12, 1, 120_000, 150_000)] // pagou a mais: nada a pagar, sem valor negativo
    [InlineData(2026, 12, 8, 120_000, 0)]       // depois do vencimento, mesmo sem pagamento lançado
    [InlineData(2026, 12, 1, 0, 0)]             // fatura fechada sem compras
    public void Ca3_otherwise_the_open_invoice_is_shown(int year, int month, int day, long closedTotal, long paid)
    {
        var next = Pick(new DateOnly(year, month, day), closedTotal, paid, openTotal: 30_000);

        Assert.Equal((Open, NextInvoiceStatus.Open), (next.Invoice, next.Status));
        Assert.Equal((30_000L, 30_000L, 0L), (next.AmountCents, next.TotalCents, next.PaidCents));
    }

    [Fact]
    public void An_open_invoice_with_more_refunds_than_purchases_shows_zero_to_pay()
    {
        var next = Pick(new DateOnly(2026, 12, 10), closedTotal: 0, paid: 0, openTotal: -5_000);

        Assert.Equal((0L, -5_000L), (next.AmountCents, next.TotalCents));
    }

    private static NextInvoice Pick(DateOnly today, long closedTotal, long paid, long openTotal) =>
        NextInvoiceRules.Pick(today, Closed, closedTotal, paid, Open, openTotal);
}
