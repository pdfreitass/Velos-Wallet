namespace Velos.Domain.Cards;

/// <summary>A situação de pagamento de uma fatura fechada (spec 025, RN2 e RN3).</summary>
public enum InvoicePaymentStatus
{
    /// <summary>Os pagamentos cobrem o total.</summary>
    Paid,

    /// <summary>Há pagamento, mas abaixo do total.</summary>
    Partial,

    /// <summary>Nenhum pagamento lançado para esta fatura.</summary>
    Unpaid,

    /// <summary>Total zero ou negativo (só estornos).</summary>
    NothingDue,
}

/// <param name="RemainingCents">O que falta pagar (RN4): total − pago, nunca abaixo de zero.</param>
/// <param name="OverpaidCents">O que os pagamentos passaram do total; zero se não passaram.</param>
public sealed record InvoicePayment(InvoicePaymentStatus Status, long RemainingCents, long OverpaidCents);

/// <summary>Spec 025, RN2 a RN4. Regra pura: total e pago chegam já somados do banco (RN6).</summary>
public static class InvoicePaymentRules
{
    /// <param name="totalCents">O total da fatura (spec 016, RN10).</param>
    /// <param name="paidCents">A soma dos pagamentos desta fatura (RN1).</param>
    public static InvoicePayment Status(long totalCents, long paidCents)
    {
        var due = Math.Max(totalCents, 0);
        var paid = Math.Max(paidCents, 0);
        var remaining = due - Math.Min(paid, due);
        var overpaid = paid - Math.Min(paid, due);

        var status = (due, paid) switch
        {
            (0, _) => InvoicePaymentStatus.NothingDue,
            (_, 0) => InvoicePaymentStatus.Unpaid,
            _ when remaining == 0 => InvoicePaymentStatus.Paid,
            _ => InvoicePaymentStatus.Partial,
        };

        return new InvoicePayment(status, remaining, overpaid);
    }
}
