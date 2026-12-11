namespace Velos.Domain.Cards;

/// <summary>A fatura que o Início mostra: a que fechou por último ou a aberta (spec 023, RN2).</summary>
public enum NextInvoiceStatus
{
    Closed,
    Open,
}

/// <param name="AmountCents">O que falta pagar (RN3) ou o total até agora (RN4); nunca negativo.</param>
/// <param name="TotalCents">O total da fatura (spec 016, RN10), como na tela da fatura.</param>
/// <param name="PaidCents">Na fechada, quanto os pagamentos depois do fechamento já abateram.</param>
public sealed record NextInvoice(Invoice Invoice, NextInvoiceStatus Status, long AmountCents, long TotalCents, long PaidCents);

/// <summary>Spec 023, RN2 a RN4. Regra pura: os totais chegam já somados do banco (RN7).</summary>
public static class NextInvoiceRules
{
    /// <param name="today">Hoje em São Paulo.</param>
    /// <param name="closed">A fatura que fechou por último (a anterior à aberta).</param>
    /// <param name="paidSinceClosingCents">Pagamentos ao cartão desde o fechamento de <paramref name="closed"/>.</param>
    public static NextInvoice Pick(
        DateOnly today, Invoice closed, long closedTotalCents, long paidSinceClosingCents, Invoice open, long openTotalCents)
    {
        ArgumentNullException.ThrowIfNull(closed);
        ArgumentNullException.ThrowIfNull(open);

        var paid = Math.Clamp(paidSinceClosingCents, 0, Math.Max(closedTotalCents, 0));
        var left = closedTotalCents - paid;
        if (today <= closed.DueDate && left > 0)
        {
            return new NextInvoice(closed, NextInvoiceStatus.Closed, left, closedTotalCents, paid);
        }

        return new NextInvoice(open, NextInvoiceStatus.Open, Math.Max(openTotalCents, 0), openTotalCents, 0);
    }
}
