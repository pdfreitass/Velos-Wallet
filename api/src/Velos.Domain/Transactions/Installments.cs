namespace Velos.Domain.Transactions;

/// <summary>
/// RN5 e RN6 da spec 016: dividir uma compra em parcelas e dar a data de cada uma. O mesmo cálculo
/// está no <c>splitInstallments</c> do front (<c>web/src/lib/utils/installments.ts</c>), para a prévia.
/// </summary>
public static class Installments
{
    public const int MinCount = 2;
    public const int MaxCount = 24;

    public static bool IsValidCount(int count) => count is >= MinCount and <= MaxCount;

    /// <summary>Cada parcela tem de valer pelo menos 1 centavo (o banco recusa valor zero).</summary>
    public static bool CanSplit(long totalCents, int count) => IsValidCount(count) && totalCents >= count;

    /// <summary>O total dividido em partes iguais; os centavos que sobram vão para a 1ª (RN5).</summary>
    public static IReadOnlyList<long> Split(long totalCents, int count)
    {
        if (!CanSplit(totalCents, count)) throw new ArgumentOutOfRangeException(nameof(count));

        var parcel = totalCents / count;
        var leftover = totalCents % count;
        return Enumerable.Range(0, count).Select(index => index == 0 ? parcel + leftover : parcel).ToList();
    }

    /// <summary>
    /// A parcela k cai na data da compra mais k−1 meses (RN6). Sempre a partir da data ORIGINAL:
    /// 31/01 → 28/02 → 31/03. Encadear (somar um mês à parcela anterior) daria 28/03.
    /// O <see cref="DateOnly.AddMonths"/> já usa o último dia quando o mês é mais curto.
    /// </summary>
    public static IReadOnlyList<DateOnly> Dates(DateOnly purchaseDate, int count)
    {
        if (!IsValidCount(count)) throw new ArgumentOutOfRangeException(nameof(count));

        return Enumerable.Range(0, count).Select(purchaseDate.AddMonths).ToList();
    }
}
