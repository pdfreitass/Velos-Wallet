namespace Velos.Domain.Reminders;

/// <summary>
/// RN2 e RN3 da spec 018 e RN2 da spec 020. A mesma faixa está na check de <c>reminder_settings.remind_at</c> (0017) e
/// no Zod do front (<c>web/src/lib/validations/reminders.ts</c>). Horário de Brasília em tudo.
/// </summary>
public static class ReminderRules
{
    public const int StepMinutes = 30;

    /// <summary>RN3: padrão do lembrete diário.</summary>
    public static readonly TimeOnly DefaultTime = new(21, 0);

    public static readonly TimeOnly EarliestTime = new(8, 0);

    public static readonly TimeOnly LatestTime = new(21, 30);

    /// <summary>RN2: a partir daqui nada é enviado até as 08:00 do dia seguinte.</summary>
    public static readonly TimeOnly QuietFrom = new(22, 0);

    /// <summary>Spec 020, RN2: o aviso do mercado ("Bom dia") só sai de manhã, em dia útil.</summary>
    public static readonly TimeOnly MarketFrom = new(10, 0);

    public static readonly TimeOnly MarketUntil = new(12, 0);

    /// <summary>
    /// A mesma janela de <c>claim_due_market_reminders</c> (0019). Quem decide é o banco; isto só
    /// evita ir ao Banco Central nos minutos em que ninguém pode receber o aviso.
    /// </summary>
    public static bool IsMarketWindow(DateTime localNow)
    {
        var time = TimeOnly.FromDateTime(localNow);
        return localNow.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)
            && time >= MarketFrom
            && time < MarketUntil;
    }

    /// <summary>Spec 020 e spec 024: o aviso do mês e o alerta de gasto, das 15:00 às 17:59, todo dia.</summary>
    public static readonly TimeOnly AfternoonFrom = new(15, 0);

    public static readonly TimeOnly AfternoonUntil = new(18, 0);

    /// <summary>
    /// A mesma janela de <c>claim_due_spending_alerts</c> (0026). Quem decide é o banco; isto só evita a
    /// chamada (e as somas) nas outras 21 horas do dia.
    /// </summary>
    public static bool IsAfternoonWindow(DateTime localNow)
    {
        var time = TimeOnly.FromDateTime(localNow);
        return time >= AfternoonFrom && time < AfternoonUntil;
    }

    /// <summary>Spec 024: a janela dos avisos de meta, das 12:00 às 13:59; no máximo um por semana (RN3).</summary>
    public static readonly TimeOnly LunchFrom = new(12, 0);

    public static readonly TimeOnly LunchUntil = new(14, 0);

    /// <summary>
    /// A mesma janela de <c>claim_due_goal_alerts</c> (0027). Quem decide é o banco; isto só evita a
    /// chamada (e as somas dos aportes) nas outras 22 horas do dia.
    /// </summary>
    public static bool IsLunchWindow(DateTime localNow)
    {
        var time = TimeOnly.FromDateTime(localNow);
        return time >= LunchFrom && time < LunchUntil;
    }

    /// <summary>Spec 029, RN6: a janela dos avisos de limite, das 18:00 às 19:59; no máximo um por dia.</summary>
    public static readonly TimeOnly EveningFrom = new(18, 0);

    public static readonly TimeOnly EveningUntil = new(20, 0);

    /// <summary>
    /// A mesma janela de <c>claim_due_limit_alerts</c> (0030). Quem decide é o banco; isto só evita a
    /// chamada (e a soma dos gastos do mês) nas outras 22 horas do dia.
    /// </summary>
    public static bool IsEveningWindow(DateTime localNow)
    {
        var time = TimeOnly.FromDateTime(localNow);
        return time >= EveningFrom && time < EveningUntil;
    }

    /// <summary>Spec 024: os resumos, das 08:00 às 09:59; o da semana na segunda, o do mês no dia 1 (RN4, RN5).</summary>
    public static readonly TimeOnly MorningFrom = new(8, 0);

    public static readonly TimeOnly MorningUntil = new(10, 0);

    /// <summary>A mesma janela de <c>claim_due_week_summaries</c> (0028): evita a chamada nos outros dias.</summary>
    public static bool IsWeekSummaryTime(DateTime localNow) =>
        localNow.DayOfWeek == DayOfWeek.Monday && IsMorning(localNow);

    /// <summary>A mesma janela de <c>claim_due_month_summaries</c> (0028).</summary>
    public static bool IsMonthSummaryTime(DateTime localNow) => localNow.Day == 1 && IsMorning(localNow);

    private static bool IsMorning(DateTime localNow)
    {
        var time = TimeOnly.FromDateTime(localNow);
        return time >= MorningFrom && time < MorningUntil;
    }

    /// <summary>RN3: de 08:00 a 21:30, de 30 em 30 minutos, sem segundos.</summary>
    public static bool IsValidTime(TimeOnly time) =>
        time >= EarliestTime
        && time <= LatestTime
        && time.Ticks % (TimeSpan.TicksPerMinute * StepMinutes) == 0;

    /// <summary>As opções da tela, na ordem.</summary>
    public static IReadOnlyList<TimeOnly> AllowedTimes { get; } = BuildAllowedTimes();

    private static TimeOnly[] BuildAllowedTimes()
    {
        var times = new List<TimeOnly>();
        for (var time = EarliestTime; time <= LatestTime; time = time.AddMinutes(StepMinutes))
        {
            times.Add(time);
        }

        return [.. times];
    }
}
