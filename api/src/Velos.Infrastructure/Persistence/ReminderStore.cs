using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Reminders;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// Preferências e aparelhos pela sessão do usuário (RLS). Toda query filtra <c>user_id = {userId}</c>
/// além da RLS. Gravar aparelho passa pela função <c>save_push_subscription</c> (RN7, 0017).
/// </summary>
internal sealed class ReminderStore(UserDbSession session, ILogger<ReminderStore> logger) : IReminderStore
{
    /// <summary>Teto defensivo: ninguém tem mais aparelhos do que isto.</summary>
    /// <summary>O banco guarda no máximo 10 aparelhos por pessoa (0018).</summary>
    private const int MaxDevices = 10;

    public Task<Result<ReminderState>> GetAsync(Guid userId, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "ler lembretes", () =>
            session.AsUserAsync(async (db, ct) =>
            {
                var settings = await db.Database.SqlQuery<SettingsRow>($"""
                    select enabled as "Enabled", remind_at as "RemindAt",
                           month_enabled as "MonthEnabled", market_enabled as "MarketEnabled",
                           spending_enabled as "SpendingEnabled", goal_enabled as "GoalEnabled",
                           week_summary_enabled as "WeekSummaryEnabled", month_summary_enabled as "MonthSummaryEnabled",
                           limit_enabled as "LimitEnabled"
                    from public.reminder_settings where user_id = {userId}
                    """).SingleOrDefaultAsync(ct);
                var devices = await db.Database.SqlQuery<int>($"""
                    select count(*)::int as "Value" from public.push_subscriptions where user_id = {userId}
                    """).SingleAsync(ct);
                return new ReminderState(settings?.ToSettings(), devices);
            }, cancellationToken));

    public Task<Result<Unit>> SaveSettingsAsync(Guid userId, ReminderSettings settings, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "salvar lembretes", async () =>
        {
            ArgumentNullException.ThrowIfNull(settings);
            await session.AsUserAsync(
                (db, ct) => db.Database.ExecuteSqlAsync($"""
                    insert into public.reminder_settings
                      (user_id, enabled, remind_at, month_enabled, market_enabled, spending_enabled, goal_enabled,
                       week_summary_enabled, month_summary_enabled, limit_enabled)
                    values ({userId}, {settings.Enabled}, {settings.Time}, {settings.MonthEnabled}, {settings.MarketEnabled},
                            {settings.SpendingEnabled}, {settings.GoalEnabled}, {settings.WeekSummaryEnabled},
                            {settings.MonthSummaryEnabled}, {settings.LimitEnabled})
                    on conflict (user_id) do update set enabled = excluded.enabled, remind_at = excluded.remind_at,
                      month_enabled = excluded.month_enabled, market_enabled = excluded.market_enabled,
                      spending_enabled = excluded.spending_enabled, goal_enabled = excluded.goal_enabled,
                      week_summary_enabled = excluded.week_summary_enabled,
                      month_summary_enabled = excluded.month_summary_enabled,
                      limit_enabled = excluded.limit_enabled
                    """, ct),
                cancellationToken);
            return Unit.Value;
        });

    public Task<Result<Unit>> SaveDeviceAsync(Guid userId, PushDevice device, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "salvar aparelho", async () =>
        {
            ArgumentNullException.ThrowIfNull(device);
            await session.AsUserAsync(async (db, ct) =>
            {
                await db.Database.ExecuteSqlAsync(
                    $"select public.save_push_subscription({device.Endpoint}, {device.P256dh}, {device.Auth})", ct);
                // Primeiro aparelho: as preferências padrão (ligado, 21:00). Se já existiam, ficam como estão.
                return await db.Database.ExecuteSqlAsync($"""
                    insert into public.reminder_settings (user_id) values ({userId}) on conflict (user_id) do nothing
                    """, ct);
            }, cancellationToken);
            return Unit.Value;
        });

    public Task<Result<bool>> RemoveDeviceAsync(Guid userId, string endpoint, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "remover aparelho", async () =>
        {
            var deleted = await session.AsUserAsync(
                (db, ct) => db.Database.ExecuteSqlAsync($"""
                    delete from public.push_subscriptions where user_id = {userId} and endpoint = {endpoint}
                    """, ct),
                cancellationToken);
            return deleted > 0;
        });

    public Task<Result<IReadOnlyList<PushTarget>>> ListDevicesAsync(Guid userId, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync<IReadOnlyList<PushTarget>>(logger, "listar aparelhos", async () =>
        {
            var rows = await session.AsUserAsync(
                (db, ct) => db.Database.SqlQuery<TargetRow>($"""
                    select user_id as "UserId", endpoint as "Endpoint", p256dh as "P256dh", auth as "Auth"
                    from public.push_subscriptions where user_id = {userId}
                    order by created_at
                    limit {MaxDevices}
                    """).ToListAsync(ct),
                cancellationToken);
            return rows.Select(row => row.ToTarget()).ToList();
        });

    private sealed class SettingsRow
    {
        public bool Enabled { get; init; }

        public TimeOnly RemindAt { get; init; }

        public bool MonthEnabled { get; init; }

        public bool MarketEnabled { get; init; }

        public bool SpendingEnabled { get; init; }

        public bool GoalEnabled { get; init; }

        public bool WeekSummaryEnabled { get; init; }

        public bool MonthSummaryEnabled { get; init; }

        public bool LimitEnabled { get; init; }

        public ReminderSettings ToSettings() => new(
            Enabled, RemindAt, MonthEnabled, MarketEnabled, SpendingEnabled, GoalEnabled, WeekSummaryEnabled, MonthSummaryEnabled,
            LimitEnabled);
    }
}

/// <summary>Linha de <c>push_subscriptions</c>, também usada pelo agendador.</summary>
internal sealed class TargetRow
{
    public Guid UserId { get; init; }

    public required string Endpoint { get; init; }

    public required string P256dh { get; init; }

    public required string Auth { get; init; }

    public PushTarget ToTarget() => new(UserId, Endpoint, P256dh, Auth);
}
