using Velos.Domain.Cards;

namespace Velos.Domain.Tests.Cards;

/// <summary>A situação de pagamento da fatura fechada (spec 025, RN2 a RN4).</summary>
public class InvoicePaymentRulesTests
{
    [Fact]
    public void Ca1_paid_in_full_is_paid_with_nothing_left()
    {
        var payment = InvoicePaymentRules.Status(totalCents: 120_000, paidCents: 120_000);

        Assert.Equal(new InvoicePayment(InvoicePaymentStatus.Paid, RemainingCents: 0, OverpaidCents: 0), payment);
    }

    [Fact]
    public void Paying_more_than_the_total_is_paid_and_reports_the_excess()
    {
        var payment = InvoicePaymentRules.Status(totalCents: 120_000, paidCents: 150_000);

        Assert.Equal(new InvoicePayment(InvoicePaymentStatus.Paid, RemainingCents: 0, OverpaidCents: 30_000), payment);
    }

    [Fact]
    public void Ca2_paid_in_part_leaves_the_difference()
    {
        var payment = InvoicePaymentRules.Status(totalCents: 120_000, paidCents: 50_000);

        Assert.Equal(new InvoicePayment(InvoicePaymentStatus.Partial, RemainingCents: 70_000, OverpaidCents: 0), payment);
    }

    [Fact]
    public void Ca3_without_payment_the_whole_total_is_left()
    {
        var payment = InvoicePaymentRules.Status(totalCents: 120_000, paidCents: 0);

        Assert.Equal(new InvoicePayment(InvoicePaymentStatus.Unpaid, RemainingCents: 120_000, OverpaidCents: 0), payment);
    }

    [Theory]
    [InlineData(0, 0, 0)]           // fatura fechada sem compras
    [InlineData(-5_000, 0, 0)]      // só estornos: nunca "falta" negativo
    [InlineData(0, 10_000, 10_000)] // pagou uma fatura vazia: tudo passou
    [InlineData(-5_000, 10_000, 10_000)]
    public void Rn3_zero_or_negative_total_is_nothing_due(long total, long paid, long overpaid)
    {
        var payment = InvoicePaymentRules.Status(total, paid);

        Assert.Equal(new InvoicePayment(InvoicePaymentStatus.NothingDue, RemainingCents: 0, overpaid), payment);
    }

    [Fact]
    public void Rn4_what_is_left_is_never_below_zero_and_carries_no_interest()
    {
        foreach (var paid in new long[] { 0, 1, 119_999, 120_000, 120_001, 1_000_000 })
        {
            var payment = InvoicePaymentRules.Status(120_000, paid);

            Assert.InRange(payment.RemainingCents, 0, 120_000);
            Assert.Equal(120_000, payment.RemainingCents + Math.Min(paid, 120_000));
        }
    }

    [Fact]
    public void A_negative_paid_sum_counts_as_no_payment()
    {
        // Os pagamentos são transferências (sempre positivas); a guarda só impede um "falta" acima do total.
        var payment = InvoicePaymentRules.Status(totalCents: 120_000, paidCents: -1);

        Assert.Equal(new InvoicePayment(InvoicePaymentStatus.Unpaid, RemainingCents: 120_000, OverpaidCents: 0), payment);
    }
}
