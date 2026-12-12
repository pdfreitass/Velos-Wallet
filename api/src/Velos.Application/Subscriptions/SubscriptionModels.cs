namespace Velos.Application.Subscriptions;

/// <summary>Spec 027: as despesas de <see cref="From"/> a <see cref="Until"/>; "ainda cobrada" desde <see cref="ActiveSince"/>.</summary>
public sealed record RecurringWindow(DateOnly From, DateOnly ActiveSince, DateOnly Until);

/// <summary>Uma despesa que se repete (RN2), com a última cobrança (RN3). Os valores vieram do banco.</summary>
public sealed record RecurringExpense(
    string Description,
    string? CategoryName,
    string? AccountName,
    long AmountCents,
    long YearlyCents,
    DateOnly LastDate,
    int Months);

/// <summary>As sugestões e a contagem e os totais de TODAS elas (o limite corta a lista, não a soma), feitos no banco.</summary>
public sealed record RecurringExpenses(
    IReadOnlyList<RecurringExpense> Items, int TotalCount, long MonthlyTotalCents, long YearlyTotalCents);

/// <summary>Uma linha da tela "Assinaturas": a próxima cobrança e se ela já passou sem ser lançada (RN4).</summary>
public sealed record SubscriptionItemView(
    string Description,
    string? CategoryName,
    string? AccountName,
    long AmountCents,
    long YearlyCents,
    DateOnly LastDate,
    DateOnly NextChargeDate,
    bool IsLate,
    int Months);

/// <summary>A tela "Assinaturas" (spec 027). Só sugere: nada é guardado (RN5).</summary>
public sealed record SubscriptionRadarView(
    IReadOnlyList<SubscriptionItemView> Items,
    int TotalCount,
    long MonthlyTotalCents,
    long YearlyTotalCents,
    int WindowMonths,
    DateOnly From,
    DateOnly Until);
