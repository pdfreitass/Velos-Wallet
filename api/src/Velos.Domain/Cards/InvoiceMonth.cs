using System.Globalization;

namespace Velos.Domain.Cards;

/// <summary>O mês que dá nome à fatura: o mês do VENCIMENTO, como nos bancos (RN4). Texto <c>yyyy-MM</c>.</summary>
public readonly record struct InvoiceMonth(int Year, int Month)
{
    public static InvoiceMonth Of(DateOnly date) => new(date.Year, date.Month);

    public InvoiceMonth AddMonths(int months)
    {
        var first = new DateOnly(Year, Month, 1).AddMonths(months);
        return new InvoiceMonth(first.Year, first.Month);
    }

    /// <summary>O dia <paramref name="day"/> deste mês; 29 a 31 viram o último dia dos meses curtos (RN2).</summary>
    public DateOnly ClampedDay(int day) => new(Year, Month, Math.Min(day, DateTime.DaysInMonth(Year, Month)));

    public static bool TryParse(string? text, out InvoiceMonth month)
    {
        month = default;
        if (text is not { Length: 7 }) return false;
        if (!DateOnly.TryParseExact(text + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return false;

        month = Of(date);
        return true;
    }

    public override string ToString() => $"{Year:D4}-{Month:D2}";
}
