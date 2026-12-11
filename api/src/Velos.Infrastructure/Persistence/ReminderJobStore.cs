using Microsoft.EntityFrameworkCore;
using Velos.Application.Abstractions;
using Velos.Application.Reminders;

namespace Velos.Infrastructure.Persistence;

/// <summary>O agendador, pelo papel <c>velos_jobs</c> (ADR 0025): só as funções da 0017.</summary>
internal sealed class ReminderJobStore(JobDbSession session) : IReminderJobStore
{
    public async Task<IReadOnlyList<DueReminder>> ClaimDueAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var rows = await session.RunAsync(
            (db, ct) => db.Database.SqlQuery<DueRow>($"""
                select user_id as "UserId", local_date as "LocalDate", entries_today as "EntriesToday"
                from public.claim_due_reminders({now.ToUniversalTime()})
                """).ToListAsync(ct),
            cancellationToken);
        return rows.Select(row => new DueReminder(row.UserId, row.LocalDate, row.EntriesToday)).ToList();
    }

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
