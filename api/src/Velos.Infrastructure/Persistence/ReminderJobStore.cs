using Microsoft.EntityFrameworkCore;
using Velos.Application.Abstractions;
using Velos.Application.Reminders;
using Velos.Domain.Reminders;

namespace Velos.Infrastructure.Persistence;

/// <summary>O agendador, pelo papel <c>velos_jobs</c> (ADR 0025): só as funções da 0017, 0019, 0026, 0027 e 0028.</summary>
internal sealed class ReminderJobStore(JobDbSession session) : IReminderJobStore
{
    public async Task<IReadOnlyList<DueReminder>> ClaimDueAsync(
        ReminderKind kind, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var at = now.ToUniversalTime();
        var rows = await session.RunAsync(
            (db, ct) => db.Database.SqlQuery<DueRow>(ClaimQuery(kind, at)).ToListAsync(ct),
            cancellationToken);
        return rows.Select(row => new DueReminder(row.UserId, row.LocalDate, row.EntriesToday, ToGoalNotice(row.Notice))).ToList();
    }

    /// <summary>
    /// O tipo do aviso de meta que a 0027 devolve. Um valor desconhecido é erro (o ciclo regista e segue),
    /// nunca um texto trocado.
    /// </summary>
    private static GoalNotice? ToGoalNotice(string? notice) => notice switch
    {
        null => null,
        "near" => GoalNotice.NearlyThere,
        "deadline" => GoalNotice.DeadlineSoon,
        "stalled" => GoalNotice.Stalled,
        _ => throw new InvalidOperationException($"Aviso de meta desconhecido: {notice}"),
    };

    /// <summary>Uma função por aviso (0017, 0019, 0026, 0027 e 0028); o nome da função nunca vem de fora.</summary>
    private static FormattableString ClaimQuery(ReminderKind kind, DateTimeOffset at) => kind switch
    {
        ReminderKind.Day => $"""
            select user_id as "UserId", local_date as "LocalDate", entries_today as "EntriesToday", null::text as "Notice"
            from public.claim_due_reminders({at})
            """,
        ReminderKind.Month => $"""
            select user_id as "UserId", local_date as "LocalDate", 0 as "EntriesToday", null::text as "Notice"
            from public.claim_due_month_reminders({at})
            """,
        ReminderKind.Spending => $"""
            select user_id as "UserId", local_date as "LocalDate", 0 as "EntriesToday", null::text as "Notice"
            from public.claim_due_spending_alerts({at})
            """,
        ReminderKind.Goal => $"""
            select user_id as "UserId", local_date as "LocalDate", 0 as "EntriesToday", notice as "Notice"
            from public.claim_due_goal_alerts({at})
            """,
        ReminderKind.WeekSummary => $"""
            select user_id as "UserId", local_date as "LocalDate", 0 as "EntriesToday", null::text as "Notice"
            from public.claim_due_week_summaries({at})
            """,
        ReminderKind.MonthSummary => $"""
            select user_id as "UserId", local_date as "LocalDate", 0 as "EntriesToday", null::text as "Notice"
            from public.claim_due_month_summaries({at})
            """,
        ReminderKind.Market => $"""
            select user_id as "UserId", local_date as "LocalDate", 0 as "EntriesToday", null::text as "Notice"
            from public.claim_due_market_reminders({at})
            """,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public async Task<IReadOnlyList<PushTarget>> TargetsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userIds);
        if (userIds.Count == 0) return [];

        var ids = userIds.ToArray();
        var rows = await session.RunAsync(
            (db, ct) => db.Database.SqlQuery<TargetRow>($"""
                select user_id as "UserId", endpoint as "Endpoint", p256dh as "P256dh", auth as "Auth"
                from public.reminder_push_targets({ids})
                """).ToListAsync(ct),
            cancellationToken);
        return rows.Select(row => row.ToTarget()).ToList();
    }

    public Task ForgetAsync(string endpoint, CancellationToken cancellationToken) =>
        session.RunAsync(
            (db, ct) => db.Database.ExecuteSqlAsync($"select public.forget_push_subscription({endpoint})", ct),
            cancellationToken);

    private sealed class DueRow
    {
        public Guid UserId { get; init; }

        public DateOnly LocalDate { get; init; }

        public int EntriesToday { get; init; }

        public string? Notice { get; init; }
    }
}
