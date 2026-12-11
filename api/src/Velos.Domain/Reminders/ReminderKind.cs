namespace Velos.Domain.Reminders;

/// <summary>Os três avisos do dia (spec 020), na ordem em que saem.</summary>
public enum ReminderKind
{
    /// <summary>10:00 a 11:59, segunda a sexta: o mercado (spec 019).</summary>
    Market,

    /// <summary>15:00 a 17:59: os gastos do mês.</summary>
    Month,

    /// <summary>Da hora escolhida até 21:59: lançar o dia (spec 018).</summary>
    Day,
}
