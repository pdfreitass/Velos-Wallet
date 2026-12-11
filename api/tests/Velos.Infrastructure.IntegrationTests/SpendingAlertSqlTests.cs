namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// O alerta de gasto acima do normal da 0026 (spec 024, parte a: RN2, RN6, CA1, CA5, CA-seg), no
/// banco real. Tudo numa transação DESFEITA no fim (<see cref="DbRules"/>). As datas são do ano 2000,
/// que nenhum outro teste grava: assim o "mês do primeiro lançamento" é sempre o deste teste.
/// </summary>
public class SpendingAlertSqlTests
{
    private const string P256dh = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private const string Auth = "BTBZMqHH6r4Tts7J_aSIgg";

    /// <summary>
    /// CA1. Janeiro é o mês do primeiro lançamento e não conta; fevereiro R$ 1.000, março nada (mês sem
    /// despesa não conta), abril R$ 2.000: média R$ 1.500. Receita e transferência não são gasto.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Goes_once_a_month_when_the_month_passes_the_average_and_replaces_the_three_pm_notice()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var (checking, savings) = await ArrangeAsync(sql);
            await ExpenseAsync(sql, checking, 900_000, "2000-01-20");
            await ExpenseAsync(sql, checking, 100_000, "2000-02-10");
            await ExpenseAsync(sql, checking, 200_000, "2000-04-10");
            await ExpenseAsync(sql, checking, 150_000, "2000-05-02");
            await sql.SucceedsAsync($"""
                insert into public.transactions (user_id, account_id, type, amount_cents, date) values
                  (@u, '{checking}', 'income', 999999, date '2000-05-03');
                insert into public.transactions (user_id, account_id, transfer_account_id, type, amount_cents, date) values
                  (@u, '{checking}', '{savings}', 'transfer', 500000, date '2000-05-03');
                """);
            await AsSchedulerAsync(sql);

            Assert.Equal("", await ClaimAsync(sql, "2000-05-10 15:00"));   // igual à média: não passou

            await AsUserAsync(sql);
            await ExpenseAsync(sql, checking, 1, "2000-05-10");
            await AsSchedulerAsync(sql);

            Assert.Equal("2000-05-10", await ClaimAsync(sql, "2000-05-10 15:00"));
            Assert.Equal("", await ClaimMonthNoticeAsync(sql, "2000-05-10 15:01"));   // RN2: o das 15h não sai
            Assert.Equal("", await ClaimAsync(sql, "2000-05-11 15:00"));              // uma vez por mês
            Assert.Equal("2000-05-11", await ClaimMonthNoticeAsync(sql, "2000-05-11 15:00"));
            // Junho: a média passa a ser a de abril e maio (março sem despesa); junho ainda sem gasto.
            Assert.Equal("", await ClaimAsync(sql, "2000-06-12 15:00"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Only_inside_the_window_and_never_after_the_three_pm_notice_of_the_same_day()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var (checking, _) = await ArrangeAsync(sql);
            await ExpenseAsync(sql, checking, 1_000, "2000-01-05");
            await ExpenseAsync(sql, checking, 1_000, "2000-02-05");
            await ExpenseAsync(sql, checking, 5_000, "2000-03-05");
            await AsSchedulerAsync(sql);

            Assert.Equal("", await ClaimAsync(sql, "2000-03-10 14:59"));
            Assert.Equal("", await ClaimAsync(sql, "2000-03-10 18:00"));
            // O aviso das 15h já saiu hoje: o alerta espera o dia seguinte (nunca dois na janela).
            Assert.Equal("2000-03-10", await ClaimMonthNoticeAsync(sql, "2000-03-10 15:00"));
            Assert.Equal("", await ClaimAsync(sql, "2000-03-10 15:01"));
            Assert.Equal("2000-03-11", await ClaimAsync(sql, "2000-03-11 17:59"));
        });
    }

    /// <summary>
    /// Decisão do Pedro (2026-12-11): o mês do primeiro lançamento está incompleto e não entra na
    /// média. Sem nenhum outro mês, não há média e o alerta não sai.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_month_of_the_first_entry_does_not_count_and_without_history_nothing_goes()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var (checking, _) = await ArrangeAsync(sql);
            await ExpenseAsync(sql, checking, 1_000, "2000-01-25");
            await ExpenseAsync(sql, checking, 5_000, "2000-02-05");
            await AsSchedulerAsync(sql);

            Assert.Equal("", await ClaimAsync(sql, "2000-02-10 15:00"));

            await AsUserAsync(sql);
            await ExpenseAsync(sql, checking, 5_001, "2000-03-05");
            await AsSchedulerAsync(sql);

            Assert.Equal("2000-03-10", await ClaimAsync(sql, "2000-03-10 15:00"));
        });
    }

    /// <summary>A média é a de 3 meses completos: um mês caro de antes da janela não conta.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Only_the_three_complete_months_before_count()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var (checking, _) = await ArrangeAsync(sql);
            await ExpenseAsync(sql, checking, 1_000, "2000-01-05");
            await ExpenseAsync(sql, checking, 900_000, "2000-02-05");   // fora da janela de junho
            await ExpenseAsync(sql, checking, 1_000, "2000-03-05");
            await ExpenseAsync(sql, checking, 1_000, "2000-04-05");
            await ExpenseAsync(sql, checking, 1_000, "2000-05-05");
            await ExpenseAsync(sql, checking, 1_001, "2000-06-05");
            await AsSchedulerAsync(sql);

            Assert.Equal("2000-06-10", await ClaimAsync(sql, "2000-06-10 15:00"));
        });
    }

    /// <summary>Virada de ano: em janeiro de 2001, a média é a de outubro a dezembro de 2000.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task In_january_the_average_comes_from_the_last_quarter_of_the_year_before()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var (checking, _) = await ArrangeAsync(sql);
            await ExpenseAsync(sql, checking, 900_000, "2000-09-05");   // 1.º lançamento, fora da média
            await ExpenseAsync(sql, checking, 1_000, "2000-10-05");
            await ExpenseAsync(sql, checking, 3_000, "2000-12-05");     // novembro sem despesa: média R$ 20
            await ExpenseAsync(sql, checking, 2_000, "2001-01-05");
            await AsSchedulerAsync(sql);

            Assert.Equal("", await ClaimAsync(sql, "2001-01-10 15:00"));

            await AsUserAsync(sql);
            await ExpenseAsync(sql, checking, 1, "2001-01-10");
            await AsSchedulerAsync(sql);

            Assert.Equal("2001-01-10", await ClaimAsync(sql, "2001-01-10 15:00"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Turned_off_or_without_device_never_goes()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var (checking, _) = await ArrangeAsync(sql);
            await ExpenseAsync(sql, checking, 1_000, "2000-01-05");
            await ExpenseAsync(sql, checking, 1_000, "2000-02-05");
            await ExpenseAsync(sql, checking, 5_000, "2000-03-05");
            Assert.True(await sql.SucceedsAsync("update public.reminder_settings set spending_enabled = false where user_id = @u"));
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, "2000-03-10 15:00"));               // CA5

            await AsUserAsync(sql);
            await sql.SucceedsAsync("update public.reminder_settings set spending_enabled = true where user_id = @u");
            await sql.SucceedsAsync("delete from public.push_subscriptions where user_id = @u");
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, "2000-03-10 15:00"));
        });
    }

    /// <summary>CA-seg: as somas são só do dono. O mês caro de outra pessoa não dispara o meu alerta.</summary>
    [DatabaseFact(RequiresTestUser = true, RequiresFreshUser = true)]
    public async Task Another_persons_expenses_never_enter_my_sums()
    {
        var other = TestDatabase.FreshUserId!.Value;
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var (checking, _) = await ArrangeAsync(sql);
            await ExpenseAsync(sql, checking, 1_000, "2000-01-05");
            await ExpenseAsync(sql, checking, 1_000, "2000-02-05");
            await ExpenseAsync(sql, checking, 500, "2000-03-05");   // março abaixo da minha média (R$ 10)

            await sql.SucceedsAsync($$"""select set_config('request.jwt.claims', '{"sub":"{{other}}","role":"authenticated"}', true)""");
            var hers = await sql.ScalarAsync<Guid>(
                $"insert into public.accounts (user_id, name, type) values ('{other}', 'Outra', 'checking') returning id");
            await sql.SucceedsAsync($"""
                insert into public.transactions (user_id, account_id, type, amount_cents, date)
                values ('{other}', '{hers}', 'expense', 900000, date '2000-03-06')
                """);
            await sql.SucceedsAsync("select set_config('request.jwt.claims', json_build_object('sub', @u, 'role', 'authenticated')::text, true)");

            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, "2000-03-10 15:00"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_person_cannot_run_the_claim_nor_write_the_sent_date()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);

            Assert.Equal("42501", await sql.FailsWithAsync("select * from public.claim_due_spending_alerts(now(), @u)"));
            Assert.Equal("42501", await sql.FailsWithAsync("update public.reminder_settings set spending_last_sent_on = null where user_id = @u"));
            Assert.Equal("42501", await sql.FailsWithAsync(
                "insert into public.reminder_settings (user_id, spending_last_sent_on) values (@u, null) on conflict (user_id) do nothing"));
            Assert.Equal(0L, await sql.ScalarAsync<long>("""
                select count(*) from (values ('anon'), ('authenticated')) as r(role)
                where has_function_privilege(r.role, 'public.claim_due_spending_alerts(timestamptz, uuid)', 'EXECUTE')
                """));
        });
    }

    /// <summary>Preferências com tudo ligado, um aparelho, uma conta corrente e uma poupança.</summary>
    private static async Task<(Guid Checking, Guid Savings)> ArrangeAsync(DbRules.Sql sql)
    {
        await sql.SucceedsAsync("""
            insert into public.reminder_settings (user_id, enabled, remind_at, market_enabled, month_enabled, spending_enabled)
            values (@u, true, '21:00', true, true, true)
            on conflict (user_id) do update set enabled = true, market_enabled = true, month_enabled = true,
              spending_enabled = true;
            """);
        await sql.SucceedsAsync($"select public.save_push_subscription('https://web.push.apple.com/gasto-{Guid.NewGuid():N}', '{P256dh}', '{Auth}')");
        var checking = await sql.ScalarAsync<Guid>(
            "insert into public.accounts (user_id, name, type) values (@u, 'Alerta corrente', 'checking') returning id");
        var savings = await sql.ScalarAsync<Guid>(
            "insert into public.accounts (user_id, name, type) values (@u, 'Alerta poupança', 'savings') returning id");
        return (checking, savings);
    }

    private static Task<bool> ExpenseAsync(DbRules.Sql sql, Guid account, long cents, string date) =>
        sql.SucceedsAsync($"""
            insert into public.transactions (user_id, account_id, type, amount_cents, date)
            values (@u, '{account}', 'expense', {cents}, date '{date}')
            """);

    private static Task<bool> AsSchedulerAsync(DbRules.Sql sql) => sql.SucceedsAsync("select set_config('role', 'velos_jobs', true)");

    private static Task<bool> AsUserAsync(DbRules.Sql sql) => sql.SucceedsAsync("select set_config('role', 'authenticated', true)");

    /// <summary>Datas marcadas pelo alerta de gasto, ou vazio. <paramref name="at"/> em Brasília.</summary>
    private static Task<string> ClaimAsync(DbRules.Sql sql, string at) =>
        sql.ScalarAsync<string>($"""
            select coalesce(string_agg(local_date::text, ','), '')
            from public.claim_due_spending_alerts('{at} America/Sao_Paulo'::timestamptz, @u)
            """);

    /// <summary>O aviso das 15h (spec 020), para ver que o alerta o substitui.</summary>
    private static Task<string> ClaimMonthNoticeAsync(DbRules.Sql sql, string at) =>
        sql.ScalarAsync<string>($"""
            select coalesce(string_agg(local_date::text, ','), '')
            from public.claim_due_month_reminders('{at} America/Sao_Paulo'::timestamptz, @u)
            """);
}
