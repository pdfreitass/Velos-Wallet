namespace Velos.Domain.Reminders;

/// <summary>
/// Spec 029, RN6: qual aviso de limite saiu. Quem escolhe é o banco (<c>claim_due_limit_alerts</c>, 0030):
/// com várias categorias no mesmo dia, o caso mais grave.
/// </summary>
public enum LimitNotice
{
    /// <summary>Uma categoria chegou a 80% do limite do mês (<c>near</c>).</summary>
    Near,

    /// <summary>Uma categoria passou do limite do mês (<c>over</c>).</summary>
    Over,
}
