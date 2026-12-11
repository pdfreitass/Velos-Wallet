using Velos.Domain.Transactions;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// As funções do agendador da 0017 (spec 018: RN1, RN2, RN5, RN8, CA1, CA3–CA5, CA-seg), no banco real.
/// Tudo numa transação DESFEITA no fim (<see cref="DbRules"/>): o agendador de produção, que corre a
/// cada minuto, nunca vê estas linhas.
/// </summary>
public class ReminderSqlTests
{
    private const string P256dh = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private const string Auth = "BTBZMqHH6r4Tts7J_aSIgg";

    private static readonly DateOnly Today =
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TransactionRules.SaoPaulo).DateTime);

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Claims_once_a_day_after_the_chosen_time_and_never_in_quiet_hours()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql, enabled: true);
            await AsSchedulerAsync(sql);

            Assert.Equal("", await ClaimAsync(sql, Today, "20:30"));
            Assert.Equal($"{Today:yyyy-MM-dd}:0", await ClaimAsync(sql, Today, "21:00"));
            Assert.Equal("", await ClaimAsync(sql, Today, "21:30"));                      // RN1, CA3
            Assert.Equal("", await ClaimAsync(sql, Today.AddDays(1), "22:00"));           // RN2, CA4
            Assert.Equal("", await ClaimAsync(sql, Today.AddDays(1), "07:59"));
            Assert.Equal($"{Today.AddDays(1):yyyy-MM-dd}:0", await ClaimAsync(sql, Today.AddDays(1), "21:30"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Counts_entries_created_today_with_an_installment_purchase_once()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql, enabled: true);
            var account = await sql.ScalarAsync<Guid>(
                "insert into public.accounts (user_id, name, type) values (@u, 'Cartão teste', 'credit_card') returning id");
            var group = Guid.NewGuid();
            await sql.SucceedsAsync($"""
                insert into public.transactions (user_id, account_id, type, amount_cents, date) values
                  (@u, '{account}', 'expense', 1000, date '2001-01-01');
                insert into public.transactions (user_id, account_id, type, amount_cents, date,
                                                 installment_group_id, installment_number, installment_count) values
                  (@u, '{account}', 'expense', 3000, current_date, '{group}', 1, 2),
                  (@u, '{account}', 'expense', 3000, current_date + 30, '{group}', 2, 2);
                """);
            await AsSchedulerAsync(sql);

            // RN5: criados hoje (mesmo com data antiga), e a compra em 2x conta uma vez.
            Assert.Equal($"{Today:yyyy-MM-dd}:2", await ClaimAsync(sql, Today, "21:00"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Disabled_or_without_device_is_never_claimed()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql, enabled: false);
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, Today, "21:00"));                      // CA5

            await AsUserAsync(sql);
            await sql.SucceedsAsync("update public.reminder_settings set enabled = true where user_id = @u");
            await sql.SucceedsAsync("delete from public.push_subscriptions where user_id = @u");
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, Today, "21:00"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Lists_the_devices_and_forgets_an_expired_one()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var endpoint = await ArrangeAsync(sql, enabled: true);
            await AsSchedulerAsync(sql);

            Assert.Equal(1L, await sql.ScalarAsync<long>(
                $"select count(*) from public.reminder_push_targets(array[@u]) where endpoint = '{endpoint}'"));

            await sql.SucceedsAsync($"select public.forget_push_subscription('{endpoint}')");    // RN8

            Assert.Equal(0L, await sql.ScalarAsync<long>("select count(*) from public.reminder_push_targets(array[@u])"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_browser_roles_cannot_run_the_scheduler_functions()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            const string denied = "42501";
            Assert.Equal(denied, await sql.FailsWithAsync("select * from public.claim_due_reminders(now())"));
            Assert.Equal(denied, await sql.FailsWithAsync("select * from public.reminder_push_targets(array[@u])"));
            Assert.Equal(denied, await sql.FailsWithAsync("select public.forget_push_subscription('https://web.push.apple.com/x')"));

            // anon (a chave publicável): a API não vira mais anon (0021), então o catálogo responde.
            Assert.Equal(0L, await sql.ScalarAsync<long>("""
                select count(*) from unnest(array[
                  'public.claim_due_reminders(timestamptz, uuid)', 'public.claim_due_market_reminders(timestamptz, uuid)',
                  'public.claim_due_month_reminders(timestamptz, uuid)', 'public.save_push_subscription(text, text, text)'
                ]::regprocedure[]) as f
                where has_function_privilege('anon', f, 'EXECUTE')
                """));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Devices_are_written_only_by_the_function_and_read_only_by_the_owner()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var endpoint = await ArrangeAsync(sql, enabled: false);

            // Sem policy de insert: gravar direto é recusado (RN7 passa pela função).
            Assert.Equal("42501", await sql.FailsWithAsync(
                $"insert into public.push_subscriptions (user_id, endpoint, p256dh, auth) values (@u, 'https://web.push.apple.com/y', '{P256dh}', '{Auth}')"));
            // A mesma inscrição de novo só atualiza.
            await sql.SucceedsAsync($"select public.save_push_subscription('{endpoint}', '{P256dh}', '{Auth}')");
            Assert.Equal(1L, await sql.ScalarAsync<long>($"select count(*) from public.push_subscriptions where endpoint = '{endpoint}'"));

            // Outra pessoa não vê nada (CA-seg).
            await sql.SucceedsAsync($"select set_config('request.jwt.claims', '{{\"sub\":\"{Guid.NewGuid()}\",\"role\":\"authenticated\"}}', true)");
            Assert.Equal(0L, await sql.ScalarAsync<long>("select count(*) from public.push_subscriptions"));
            Assert.Equal(0L, await sql.ScalarAsync<long>("select count(*) from public.reminder_settings"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_reminder_time_is_checked_by_the_database_too()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            const string check = "23514";
            Assert.Equal(check, await sql.FailsWithAsync("insert into public.reminder_settings (user_id, remind_at) values (@u, '22:00') on conflict (user_id) do update set remind_at = excluded.remind_at"));
            Assert.Equal(check, await sql.FailsWithAsync("insert into public.reminder_settings (user_id, remind_at) values (@u, '21:15') on conflict (user_id) do update set remind_at = excluded.remind_at"));
            Assert.Equal(check, await sql.FailsWithAsync("insert into public.reminder_settings (user_id, remind_at) values (@u, '07:30') on conflict (user_id) do update set remind_at = excluded.remind_at"));
            Assert.Equal(check, await sql.FailsWithAsync("select public.save_push_subscription('http://web.push.apple.com/x', 'a', 'b')"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_person_cannot_write_the_day_already_sent()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql, enabled: true);

            // Revisão da spec 018 (0018): limpar last_sent_on daria um push por minuto.
            Assert.Equal("42501", await sql.FailsWithAsync("update public.reminder_settings set last_sent_on = null where user_id = @u"));
            Assert.Equal("42501", await sql.FailsWithAsync("""
                delete from public.reminder_settings where user_id = @u;
                insert into public.reminder_settings (user_id, last_sent_on) values (@u, date '2001-01-01')
                """));
            Assert.True(await sql.SucceedsAsync("update public.reminder_settings set enabled = false, remind_at = '19:30' where user_id = @u"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Keeps_at_most_ten_devices_and_always_the_newest()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql, enabled: true);
            for (var index = 0; index < 11; index++)
            {
                await sql.SucceedsAsync($"select public.save_push_subscription('https://web.push.apple.com/teto-{index}-{Guid.NewGuid():N}', '{P256dh}', '{Auth}')");
            }
            var newest = $"https://web.push.apple.com/teto-ultimo-{Guid.NewGuid():N}";
            await sql.SucceedsAsync($"select public.save_push_subscription('{newest}', '{P256dh}', '{Auth}')");

            Assert.Equal(10, await sql.ScalarAsync<long>("select count(*) from public.push_subscriptions where user_id = @u"));
            Assert.Equal(1, await sql.ScalarAsync<long>($"select count(*) from public.push_subscriptions where endpoint = '{newest}'"));
        });
    }

    // Spec 020 (0019). 14/12/2026 é segunda-feira; 19/12/2026, sábado.
    private static readonly DateOnly Monday = new(2026, 12, 14);
    private static readonly DateOnly Saturday = new(2026, 12, 19);

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Market_notice_goes_once_on_weekdays_between_ten_and_noon()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql, enabled: true);
            await AsSchedulerAsync(sql);

            Assert.Equal("", await ClaimKindAsync(sql, "market", Monday, "09:59"));
            Assert.Equal("2026-12-14", await ClaimKindAsync(sql, "market", Monday, "10:00"));
            Assert.Equal("", await ClaimKindAsync(sql, "market", Monday, "10:30"));                 // RN1
            Assert.Equal("", await ClaimKindAsync(sql, "market", Monday.AddDays(1), "12:00"));      // RN2
            Assert.Equal("2026-12-15", await ClaimKindAsync(sql, "market", Monday.AddDays(1), "11:59"));
            Assert.Equal("", await ClaimKindAsync(sql, "market", Saturday, "10:00"));               // CA3
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Month_notice_goes_once_a_day_between_three_and_six()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql, enabled: true);
            await AsSchedulerAsync(sql);

            Assert.Equal("", await ClaimKindAsync(sql, "month", Saturday, "14:59"));
            Assert.Equal("2026-12-19", await ClaimKindAsync(sql, "month", Saturday, "15:00"));
            Assert.Equal("", await ClaimKindAsync(sql, "month", Saturday, "16:00"));
            Assert.Equal("", await ClaimKindAsync(sql, "month", Saturday.AddDays(1), "18:00"));
            Assert.Equal("2026-12-20", await ClaimKindAsync(sql, "month", Saturday.AddDays(1), "17:59"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Each_notice_turns_off_on_its_own_and_the_person_never_writes_the_sent_dates()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql, enabled: true);
            Assert.True(await sql.SucceedsAsync("update public.reminder_settings set market_enabled = false where user_id = @u"));
            Assert.Equal("42501", await sql.FailsWithAsync("update public.reminder_settings set market_last_sent_on = null where user_id = @u"));
            Assert.Equal("42501", await sql.FailsWithAsync("update public.reminder_settings set month_last_sent_on = null where user_id = @u"));
            Assert.Equal("42501", await sql.FailsWithAsync("select * from public.claim_due_market_reminders(now(), @u)"));
            Assert.Equal("42501", await sql.FailsWithAsync("select * from public.claim_due_month_reminders(now(), @u)"));

            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimKindAsync(sql, "market", Monday, "10:00"));                 // CA5
            Assert.Equal("2026-12-14", await ClaimKindAsync(sql, "month", Monday, "15:00"));
        });
    }

    /// <summary>Lembrete às 21:00, nunca enviado, e um aparelho de teste (endereço único). Devolve o endereço.</summary>
    private static async Task<string> ArrangeAsync(DbRules.Sql sql, bool enabled)
    {
        var endpoint = $"https://web.push.apple.com/teste-{Guid.NewGuid():N}";
        // A pessoa não escreve last_sent_on (0018) nem apaga a linha (0022): o banco de teste é
        // descartável e começa sem lembrete, então o upsert parte do zero.
        await sql.SucceedsAsync($"""
            insert into public.reminder_settings (user_id, enabled, remind_at, market_enabled, month_enabled)
            values (@u, {enabled}, '21:00', true, true)
            on conflict (user_id) do update set enabled = excluded.enabled, remind_at = excluded.remind_at,
              market_enabled = true, month_enabled = true;
            """);
        await sql.SucceedsAsync($"select public.save_push_subscription('{endpoint}', '{P256dh}', '{Auth}')");
        return endpoint;
    }

    private static Task<bool> AsSchedulerAsync(DbRules.Sql sql) => sql.SucceedsAsync("select set_config('role', 'velos_jobs', true)");

    private static Task<bool> AsUserAsync(DbRules.Sql sql) => sql.SucceedsAsync("select set_config('role', 'authenticated', true)");

    /// <summary>"dia:lançamentos" de cada linha marcada, ou vazio.</summary>
    private static Task<string> ClaimAsync(DbRules.Sql sql, DateOnly day, string time) =>
        sql.ScalarAsync<string>($"""
            select coalesce(string_agg(local_date::text || ':' || entries_today, ','), '')
            from public.claim_due_reminders('{day:yyyy-MM-dd} {time} America/Sao_Paulo'::timestamptz, @u)
            """);

    /// <summary>Datas marcadas por <c>claim_due_{kind}_reminders</c> (spec 020), ou vazio.</summary>
    private static Task<string> ClaimKindAsync(DbRules.Sql sql, string kind, DateOnly day, string time) =>
        sql.ScalarAsync<string>($"""
            select coalesce(string_agg(local_date::text, ','), '')
            from public.claim_due_{kind}_reminders('{day:yyyy-MM-dd} {time} America/Sao_Paulo'::timestamptz, @u)
            """);
}
