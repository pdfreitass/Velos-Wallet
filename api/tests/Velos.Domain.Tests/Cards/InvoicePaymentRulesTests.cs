using Velos.Domain.Cards;

namespace Velos.Domain.Tests.Cards;

/// <summary>A situação de pagamento da fatura fechada (spec 025, RN2 a RN4).</summary>
public class InvoicePaymentRulesTests
{
    [Fact]
    public void Ca1_paid_in_full_is_paid_with_nothing_left()
    {
        var payment = InvoicePaymentRules.Status(totalCents: 120_000, paidCents: 120_000, previousDebtCents: 0);

        Assert.Equal(new InvoicePayment(InvoicePaymentStatus.Paid, RemainingCents: 0, OverpaidCents: 0, PreviousDebtPaidCents: 0), payment);
    }

    [Fact]
    public void Paying_more_than_the_total_is_paid_and_reports_the_excess()
    {
        var payment = InvoicePaymentRules.Status(totalCents: 120_000, paidCents: 150_000, previousDebtCents: 0);

        Assert.Equal(new InvoicePayment(InvoicePaymentStatus.Paid, RemainingCents: 0, OverpaidCents: 30_000, PreviousDebtPaidCents: 0), payment);
    }

    [Fact]
    public void Ca2_paid_in_part_leaves_the_difference()
    {
        var payment = InvoicePaymentRules.Status(totalCents: 120_000, paidCents: 50_000, previousDebtCents: 0);

        Assert.Equal(new InvoicePayment(InvoicePaymentStatus.Partial, RemainingCents: 70_000, OverpaidCents: 0, PreviousDebtPaidCents: 0), payment);
    }

    [Fact]
    public void Ca3_without_payment_the_whole_total_is_left()
    {
        var payment = InvoicePaymentRules.Status(totalCents: 120_000, paidCents: 0, previousDebtCents: 0);

        Assert.Equal(new InvoicePayment(InvoicePaymentStatus.Unpaid, RemainingCents: 120_000, OverpaidCents: 0, PreviousDebtPaidCents: 0), payment);
    }

    [Theory]
    [InlineData(0, 0, 0)]           // fatura fechada sem compras
    [InlineData(-5_000, 0, 0)]      // só estornos: nunca "falta" negativo
    [InlineData(0, 10_000, 10_000)] // pagou uma fatura vazia: tudo passou
    [InlineData(-5_000, 10_000, 10_000)]
    public void Rn3_zero_or_negative_total_is_nothing_due(long total, long paid, long overpaid)
    {
        var payment = InvoicePaymentRules.Status(total, paid, previousDebtCents: 0);

        Assert.Equal(new InvoicePayment(InvoicePaymentStatus.NothingDue, RemainingCents: 0, overpaid, PreviousDebtPaidCents: 0), payment);
    }

    [Fact]
    public void Rn4_what_is_left_is_never_below_zero_and_carries_no_interest()
    {
        foreach (var paid in new long[] { 0, 1, 119_999, 120_000, 120_001, 1_000_000 })
        {
            var payment = InvoicePaymentRules.Status(120_000, paid, previousDebtCents: 0);

            Assert.InRange(payment.RemainingCents, 0, 120_000);
            Assert.Equal(120_000, payment.RemainingCents + Math.Min(paid, 120_000));
        }
    }

    [Fact]
    public void A_negative_paid_sum_counts_as_no_payment()
    {
        // Os pagamentos são transferências (sempre positivas); a guarda só impede um "falta" acima do total.
        var payment = InvoicePaymentRules.Status(totalCents: 120_000, paidCents: -1, previousDebtCents: 0);

        Assert.Equal(new InvoicePayment(InvoicePaymentStatus.Unpaid, RemainingCents: 120_000, OverpaidCents: 0, PreviousDebtPaidCents: 0), payment);
    }

    /// <summary>
    /// RN9: o que passa do total abate primeiro o que o cartão já devia antes desta fatura (o saldo inicial,
    /// uma fatura antiga em aberto); só o resto é "a mais".
    /// </summary>
    [Theory]
    [InlineData(0, 90_000, 90_000, 0, 90_000)] // cartão que entrou no Velos com a fatura fechada
    [InlineData(20_000, 90_000, 90_000, 0, 70_000)] // paga esta e parte da antiga
    [InlineData(120_000, 150_000, 10_000, 20_000, 10_000)] // paga as duas e ainda sobra
    [InlineData(120_000, 120_000, 50_000, 0, 0)] // só esta: a antiga continua em aberto
    [InlineData(120_000, 50_000, 50_000, 0, 0)] // em parte: nada passa do total
    [InlineData(-5_000, 10_000, 8_000, 7_000, 3_000)] // o estorno já abateu parte da dívida antiga
    [InlineData(-5_000, 10_000, 3_000, 10_000, 0)] // o estorno já abateu a dívida antiga inteira
    [InlineData(120_000, 170_000, 50_000, 0, 50_000)] // paga as duas, na conta exata
    [InlineData(0, 10_000, -1, 10_000, 0)] // dívida negativa não existe
    public void Rn9_the_excess_pays_the_older_debt_first(long total, long paid, long previousDebt, long overpaid, long previousPaid)
    {
        var payment = InvoicePaymentRules.Status(total, paid, previousDebt);

        Assert.Equal((overpaid, previousPaid), (payment.OverpaidCents, payment.PreviousDebtPaidCents));
        // A dívida antiga só explica o que passou: a situação e o que falta são os mesmos sem ela.
        var alone = InvoicePaymentRules.Status(total, paid, previousDebtCents: 0);
        Assert.Equal((alone.Status, alone.RemainingCents), (payment.Status, payment.RemainingCents));
    }
}
