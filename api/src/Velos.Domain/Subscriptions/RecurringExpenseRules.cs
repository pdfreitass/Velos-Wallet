namespace Velos.Domain.Subscriptions;

/// <summary>
/// Spec 027, o radar de assinaturas. Os limites que a consulta usa (RN1, RN2, RN7) e as datas que o
/// handler calcula. Só sugere: nada é guardado (RN5).
/// </summary>
public static class RecurringExpenseRules
{
    /// <summary>RN1: os últimos 6 meses, contando o atual.</summary>
    public const int WindowMonths = 6;

    /// <summary>RN2: em 3 meses ou mais da janela.</summary>
    public const int MinMonths = 3;

    /// <summary>RN2: o maior valor é no máximo 25 % maior que o menor.</summary>
    public const int MaxVariationPercent = 25;

    /// <summary>RN8: o banco lança a compra até 7 dias depois da data escrita na descrição.</summary>
    public const int PostingDelayDays = 7;

    /// <summary>RN8: ou na véspera dela.</summary>
    public const int PostingAdvanceDays = 1;

    /// <summary>RN7: no máximo 50 sugestões.</summary>
    public const int MaxItems = 50;

    /// <summary>RN1: o dia 1 do mês de 5 meses atrás.</summary>
    public static DateOnly WindowStart(DateOnly today) => FirstDay(today).AddMonths(-(WindowMonths - 1));

    /// <summary>RN2: "ainda cobrada" é cobrada neste mês ou no anterior; a janela disso começa aqui.</summary>
    public static DateOnly ActiveSince(DateOnly today) => FirstDay(today).AddMonths(-1);

    /// <summary>RN4: a última mais um mês (31 vira o último dia do mês curto).</summary>
    public static DateOnly NextCharge(DateOnly lastCharge) => lastCharge.AddMonths(1);

    private static DateOnly FirstDay(DateOnly day) => new(day.Year, day.Month, 1);
}
