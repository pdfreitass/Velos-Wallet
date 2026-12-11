using Microsoft.EntityFrameworkCore;
using Velos.Application.Abstractions;
using Velos.Application.Reminders;
using Velos.Domain.Reminders;

namespace Velos.Infrastructure.Persistence;

/// <summary>O agendador, pelo papel <c>velos_jobs</c> (ADR 0025): só as funções da 0017, da 0019 e da 0026.</summary>
internal sealed class ReminderJobStore(JobDbSession session) : IReminderJobStore
{
    public async Task<IReadOnlyList<DueReminder>> ClaimDueAsync(
        ReminderKind kind, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var at = now.ToUniversalTime();
        var rows = await session.RunAsync(
            (db, ct) => db.Database.SqlQuery<DueRow>(ClaimQuery(kind, at)).ToListAsync(ct),
            cancellationToken);
        return rows.Select(row => new DueReminder(row.UserId, row.LocalDate, row.EntriesToday)).ToList();
    }

    /// <summary>Uma função por aviso (0017, 0019 e 0026); o nome da função nunca vem de fora.</summary>
    private static FormattableString ClaimQuery(ReminderKind kind, DateTimeOffset at) => kind switch
    {
        ReminderKind.Day => $"""
            select user_id as "UserId", local_date as "LocalDate", entries_today as "EntriesToday"
            from public.claim_due_reminders({at})
            """,
        ReminderKind.Month => $"""
            select user_id as "UserId", local_date as "LocalDate", 0 as "EntriesToday"
            from public.claim_due_month_reminders({at})
            """,
        ReminderKind.Spending => $"""
            select user_id as "UserId", local_date as "LocalDate", 0 as "EntriesToday"
            from public.claim_due_spending_alerts({at})
            """,
        ReminderKind.Market => $"""
            select user_id as "UserId", local_date as "LocalDate", 0 as "EntriesToday"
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
    }
}
