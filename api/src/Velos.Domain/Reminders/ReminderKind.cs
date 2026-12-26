namespace Velos.Domain.Reminders;

/// <summary>Os avisos (specs 020, 024 e 029), na ordem em que o ciclo os tenta.</summary>
public enum ReminderKind
{
    /// <summary>10:00 a 11:59, segunda a sexta: o mercado (spec 019).</summary>
    Market,

    /// <summary>
    /// 15:00 a 17:59, uma vez por mês: o mês passou da média (spec 024). Vem antes do <see cref="Month"/>:
    /// no dia em que sai, o banco marca o das 15h como enviado.
    /// </summary>
    Spending,

    /// <summary>15:00 a 17:59: os gastos do mês.</summary>
    Month,

    /// <summary>12:00 a 13:59, no máximo um a cada 7 dias: as metas (spec 024, RN3).</summary>
    Goal,

    /// <summary>Segunda, 08:00 a 09:59: o resumo da semana anterior (spec 024, RN4).</summary>
    WeekSummary,

    /// <summary>Dia 1, 08:00 a 09:59: o resumo do mês que fechou (spec 024, RN5).</summary>
    MonthSummary,

    /// <summary>18:00 a 19:59, no máximo um por dia: os limites por categoria (spec 029, RN6).</summary>
    Limit,

    /// <summary>Da hora escolhida até 21:59: lançar o dia (spec 018).</summary>
    Day,
}
