namespace Velos.Domain.Reminders;

/// <summary>
/// Spec 024, RN3: qual aviso de meta saiu. Quem escolhe é o banco (<c>claim_due_goal_alerts</c>, 0027),
/// nesta ordem de prioridade.
/// </summary>
public enum GoalNotice
{
    /// <summary>Uma meta não atingida chegou a 90% do alvo (<c>near</c>).</summary>
    NearlyThere,

    /// <summary>Faltam 30 dias ou menos para o prazo de uma meta não atingida (<c>deadline</c>).</summary>
    DeadlineSoon,

    /// <summary>30 dias sem movimento nas metas não atingidas (<c>stalled</c>).</summary>
    Stalled,
}
