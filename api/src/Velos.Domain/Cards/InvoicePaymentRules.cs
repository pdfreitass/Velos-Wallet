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
/// <param name="OverpaidCents">O que os pagamentos passaram do total e da dívida anterior; zero se não passaram.</param>
/// <param name="PreviousDebtPaidCents">A parte dos pagamentos que cobriu o que o cartão já devia antes desta fatura (RN9).</param>
public sealed record InvoicePayment(
    InvoicePaymentStatus Status, long RemainingCents, long OverpaidCents, long PreviousDebtPaidCents);

/// <summary>Spec 025, RN2 a RN4 e RN9. Regra pura: total, pago e dívida chegam já somados do banco (RN6).</summary>
public static class InvoicePaymentRules
{
    /// <summary>Os pagamentos passam do total? Só então a dívida anterior muda a resposta (RN9).</summary>
    public static bool Exceeds(long totalCents, long paidCents) => paidCents > Math.Max(totalCents, 0);

    /// <param name="totalCents">O total da fatura (spec 016, RN10).</param>
    /// <param name="paidCents">A soma dos pagamentos desta fatura (RN1).</param>
    /// <param name="previousDebtCents">O que o cartão já devia antes desta fatura (RN9); zero se nada devia.</param>
    public static InvoicePayment Status(long totalCents, long paidCents, long previousDebtCents)
    {
        var due = Math.Max(totalCents, 0);
        var paid = Math.Max(paidCents, 0);
        var remaining = due - Math.Min(paid, due);
        var excess = paid - Math.Min(paid, due);
        // Um total negativo (só estornos) já abateu parte da dívida anterior.
        var previousDebt = Math.Max(previousDebtCents + Math.Min(totalCents, 0), 0);
        var previousDebtPaid = Math.Min(excess, previousDebt);

        var status = (due, paid) switch
        {
            (0, _) => InvoicePaymentStatus.NothingDue,
            (_, 0) => InvoicePaymentStatus.Unpaid,
            _ when remaining == 0 => InvoicePaymentStatus.Paid,
            _ => InvoicePaymentStatus.Partial,
        };

        return new InvoicePayment(status, remaining, excess - previousDebtPaid, previousDebtPaid);
    }
}
