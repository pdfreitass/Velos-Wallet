using Velos.Domain.Transactions;

namespace Velos.Domain.FixedItems;

/// <summary>RN4 da spec 030: o texto da situação sai daqui (nunca só a cor).</summary>
public enum FixedItemStatus
{
    /// <summary>Antes do dia: "Vence dia 10".</summary>
    Upcoming,

    /// <summary>No dia: "Vence hoje".</summary>
    Today,

    /// <summary>Passou o dia sem confirmação: "Venceu dia 10".</summary>
    Late,

    /// <summary>Há um lançamento ligado: "Paga em 10/01".</summary>
    Done,

    /// <summary>A pessoa pulou o mês.</summary>
    Skipped,
}

/// <summary>
/// Contas fixas (spec 030). Uma conta fixa não é um lançamento: nada aqui entra em saldo ou total (RN1).
/// Os meses são sempre representados pelo dia 1.
/// </summary>
public static class FixedItemRules
{
    /// <summary>O nome vira a descrição do lançamento (RN5): o mesmo teto.</summary>
    public const int NameMaxLength = TransactionRules.DescriptionMaxLength;

    public const int MinDueDay = 1;

    public const int MaxDueDay = 31;

    public static DateOnly MonthOf(DateOnly date) => new(date.Year, date.Month, 1);

    /// <summary>RN2: 29, 30 e 31 viram o último dia nos meses mais curtos.</summary>
    public static DateOnly DueDate(DateOnly monthStart, int dueDay) =>
        new(monthStart.Year, monthStart.Month, Math.Min(dueDay, DateTime.DaysInMonth(monthStart.Year, monthStart.Month)));

    /// <summary>RN3: este mês; se o dia já passou, o seguinte.</summary>
    public static DateOnly DefaultStart(DateOnly today, int dueDay)
    {
        var month = MonthOf(today);
        return DueDate(month, dueDay) < today ? month.AddMonths(1) : month;
    }

    public static FixedItemStatus StatusOf(DateOnly dueDate, DateOnly today, bool isDone, bool isSkipped)
    {
        if (isDone) return FixedItemStatus.Done;
        if (isSkipped) return FixedItemStatus.Skipped;
        if (dueDate == today) return FixedItemStatus.Today;
        return dueDate < today ? FixedItemStatus.Late : FixedItemStatus.Upcoming;
    }

    /// <summary>RN5: a data que o "Paguei" já traz. Um lançamento nunca fica no futuro (spec 004, RN4).</summary>
    public static DateOnly SuggestedDate(DateOnly dueDate, DateOnly today) => dueDate < today ? dueDate : today;
}
