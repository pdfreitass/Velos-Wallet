namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// Os resumos da semana e do mês da 0028 (spec 024, parte c: RN4, RN5, RN6, CA3, CA4, CA5, CA-seg), no
/// banco real. Tudo numa transação DESFEITA no fim (<see cref="DbRules"/>). As datas são de 2002, que
/// nenhum outro teste grava: 2002-04-01 é uma segunda e dia 1; 2002-04-08 e 2002-04-15, segundas.
/// </summary>
public class SummarySqlTests
{
    private const string P256dh = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private const string Auth = "BTBZMqHH6r4Tts7J_aSIgg";

    /// <summary>CA3 e RN6: na segunda, das 08:00 às 09:59, uma vez, se a semana passada teve lançamento.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_week_summary_goes_once_on_monday_morning()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var (checking, _) = await ArrangeAsync(sql);
            await EntryAsync(sql, checking, "expense", "2002-04-03");
            await EntryAsync(sql, checking, "expense", "2002-04-10");
            await AsSchedulerAsync(sql);

            Assert.Equal("", await ClaimAsync(sql, Week, "2002-04-08 07:59"));
            Assert.Equal("2002-04-08", await ClaimAsync(sql, Week, "2002-04-08 08:00"));
            Assert.Equal("", await ClaimAsync(sql, Week, "2002-04-08 08:01"));   // uma vez por semana

            Assert.Equal("", await ClaimAsync(sql, Week, "2002-04-16 08:00"));   // terça
            Assert.Equal("", await ClaimAsync(sql, Week, "2002-04-15 10:00"));
            Assert.Equal("2002-04-15", await ClaimAsync(sql, Week, "2002-04-15 09:59"));
        });
    }

    /// <summary>
    /// RN4: só receita ou despesa da semana de segunda a domingo anterior conta. Transferência, o próprio
    /// dia e a semana de antes não fazem sair.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Without_income_or_expense_last_week_the_week_summary_does_not_go()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var (checking, savings) = await ArrangeAsync(sql);
            await sql.SucceedsAsync($"""
                insert into public.transactions (user_id, account_id, transfer_account_id, type, amount_cents, date) values
                  (@u, '{checking}', '{savings}', 'transfer', 500000, date '2002-04-03')
                """);
            await EntryAsync(sql, checking, "expense", "2002-03-31");   // domingo da semana anterior
            await EntryAsync(sql, checking, "expense", "2002-04-08");   // a própria segunda
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, Week, "2002-04-08 08:00"));

            await AsUserAsync(sql);
            await EntryAsync(sql, checking, "income", "2002-04-07");    // domingo: ainda é a semana passada
            await AsSchedulerAsync(sql);
            Assert.Equal("2002-04-08", await ClaimAsync(sql, Week, "2002-04-08 08:00"));
        });
    }

    /// <summary>CA4, RN5 e RN6: no dia 1, das 08:00 às 09:59, uma vez, se o mês que fechou teve lançamento.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_month_summary_goes_once_on_day_one_about_the_closed_month()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var (checking, savings) = await ArrangeAsync(sql);
            await EntryAsync(sql, checking, "income", "2002-04-30");
            await EntryAsync(sql, checking, "expense", "2002-06-01");   // o próprio dia 1 não conta
            await sql.SucceedsAsync($"""
                insert into public.transactions (user_id, account_id, transfer_account_id, type, amount_cents, date) values
                  (@u, '{checking}', '{savings}', 'transfer', 500000, date '2002-05-15')
                """);
            await AsSchedulerAsync(sql);

            Assert.Equal("", await ClaimAsync(sql, Month, "2002-05-01 07:59"));
            Assert.Equal("", await ClaimAsync(sql, Month, "2002-05-02 08:00"));   // não é dia 1
            Assert.Equal("2002-05-01", await ClaimAsync(sql, Month, "2002-05-01 09:59"));
            Assert.Equal("", await ClaimAsync(sql, Month, "2002-05-01 09:59"));   // uma vez
            Assert.Equal("", await ClaimAsync(sql, Month, "2002-06-01 08:00"));   // maio só com transferência
        });
    }

    /// <summary>Decisão 4 do plano: a segunda que cai no dia 1 manda os dois resumos.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task On_a_monday_that_is_day_one_both_summaries_go()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var (checking, _) = await ArrangeAsync(sql);
            await EntryAsync(sql, checking, "expense", "2002-03-28");
            await AsSchedulerAsync(sql);

            Assert.Equal("2002-04-01", await ClaimAsync(sql, Week, "2002-04-01 08:00"));
            Assert.Equal("2002-04-01", await ClaimAsync(sql, Month, "2002-04-01 08:00"));
        });
    }

    /// <summary>CA5: cada interruptor corta só o seu resumo; sem aparelho, nenhum sai.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Each_switch_turns_off_only_its_summary_and_without_device_none_goes()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var (checking, _) = await ArrangeAsync(sql);
            await EntryAsync(sql, checking, "expense", "2002-03-28");
            await sql.SucceedsAsync("update public.reminder_settings set week_summary_enabled = false where user_id = @u");
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, Week, "2002-04-01 08:00"));
            Assert.Equal("2002-04-01", await ClaimAsync(sql, Month, "2002-04-01 08:00"));

            await AsUserAsync(sql);
            await EntryAsync(sql, checking, "expense", "2002-04-03");
            await sql.SucceedsAsync("""
                update public.reminder_settings set week_summary_enabled = true, month_summary_enabled = false where user_id = @u
                """);
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, Month, "2002-05-01 08:00"));
            Assert.Equal("2002-04-08", await ClaimAsync(sql, Week, "2002-04-08 08:00"));

            await AsUserAsync(sql);
            await sql.SucceedsAsync("update public.reminder_settings set month_summary_enabled = true where user_id = @u");
            await sql.SucceedsAsync("delete from public.push_subscriptions where user_id = @u");
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, Week, "2002-04-15 08:00"));
            Assert.Equal("", await ClaimAsync(sql, Month, "2002-05-01 08:00"));
        });
    }

    /// <summary>
    /// CA-seg com duas pessoas candidatas e o claim de todos (como o agendador chama): os lançamentos dela
    /// não fazem sair o meu resumo. Só ela, que lançou, recebe os dois.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true, RequiresFreshUser = true)]
    public async Task Another_persons_entries_never_make_my_summary_go()
    {
        var other = TestDatabase.FreshUserId!.Value;
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);

            await AsOtherAsync(sql, other);
            await sql.SucceedsAsync($"""
                insert into public.reminder_settings (user_id, enabled, remind_at) values ('{other}', true, '21:00')
                on conflict (user_id) do update set week_summary_enabled = true, month_summary_enabled = true
                """);
            await sql.SucceedsAsync($"select public.save_push_subscription('https://web.push.apple.com/dela-{Guid.NewGuid():N}', '{P256dh}', '{Auth}')");
            var hers = await sql.ScalarAsync<Guid>(
                $"insert into public.accounts (user_id, name, type) values ('{other}', 'Dela', 'checking') returning id");
            await sql.SucceedsAsync($"""
                insert into public.transactions (user_id, account_id, type, amount_cents, date)
                values ('{other}', '{hers}', 'expense', 1000, date '2002-03-28')
                """);
            await AsMeAgainAsync(sql);

            await AsSchedulerAsync(sql);
            Assert.Equal($"{other}", await ClaimEveryoneAsync(sql, Week, "2002-04-01 08:00", other));
            Assert.Equal($"{other}", await ClaimEveryoneAsync(sql, Month, "2002-04-01 08:00", other));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_person_switches_the_summaries_but_cannot_run_the_claims_nor_write_the_dates()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);

            Assert.True(await sql.SucceedsAsync(
                "update public.reminder_settings set week_summary_enabled = false, month_summary_enabled = false where user_id = @u"));
            Assert.Equal("42501", await sql.FailsWithAsync("select * from public.claim_due_week_summaries(now(), @u)"));
            Assert.Equal("42501", await sql.FailsWithAsync("select * from public.claim_due_month_summaries(now(), @u)"));
            Assert.Equal("42501", await sql.FailsWithAsync(
                "update public.reminder_settings set week_summary_last_sent_on = null where user_id = @u"));
            Assert.Equal("42501", await sql.FailsWithAsync(
                "update public.reminder_settings set month_summary_last_sent_on = null where user_id = @u"));
            // Nem pelo insert: uma data futura calaria os próprios resumos.
            Assert.Equal("42501", await sql.FailsWithAsync("""
                insert into public.reminder_settings (user_id, week_summary_last_sent_on, month_summary_last_sent_on)
                values (@u, date '2100-01-01', date '2100-01-01') on conflict (user_id) do nothing
                """));
            Assert.Equal("velos_jobs", await sql.ScalarAsync<string>("""
                select coalesce(string_agg(distinct r.role, ','), '')
                from (values ('anon'), ('authenticated'), ('service_role'), ('velos_api'), ('velos_jobs')) as r(role)
                where has_function_privilege(r.role, 'public.claim_due_week_summaries(timestamptz, uuid)', 'EXECUTE')
                   or has_function_privilege(r.role, 'public.claim_due_month_summaries(timestamptz, uuid)', 'EXECUTE')
                """));
        });
    }

    private const string Week = "claim_due_week_summaries";
    private const string Month = "claim_due_month_summaries";

    /// <summary>Preferências com tudo ligado, um aparelho, uma conta corrente e uma poupança.</summary>
    private static async Task<(Guid Checking, Guid Savings)> ArrangeAsync(DbRules.Sql sql)
    {
        await sql.SucceedsAsync("""
            insert into public.reminder_settings (user_id, enabled, remind_at, week_summary_enabled, month_summary_enabled)
            values (@u, true, '21:00', true, true)
            on conflict (user_id) do update set week_summary_enabled = true, month_summary_enabled = true;
            """);
        await sql.SucceedsAsync($"select public.save_push_subscription('https://web.push.apple.com/resumo-{Guid.NewGuid():N}', '{P256dh}', '{Auth}')");
        var checking = await sql.ScalarAsync<Guid>(
            "insert into public.accounts (user_id, name, type) values (@u, 'Resumo corrente', 'checking') returning id");
        var savings = await sql.ScalarAsync<Guid>(
            "insert into public.accounts (user_id, name, type) values (@u, 'Resumo poupança', 'savings') returning id");
        return (checking, savings);
    }

    private static Task<bool> EntryAsync(DbRules.Sql sql, Guid account, string type, string date) =>
        sql.SucceedsAsync($"""
            insert into public.transactions (user_id, account_id, type, amount_cents, date)
            values (@u, '{account}', '{type}', 1000, date '{date}')
            """);

    private static Task<bool> AsSchedulerAsync(DbRules.Sql sql) => sql.SucceedsAsync("select set_config('role', 'velos_jobs', true)");

    private static Task<bool> AsUserAsync(DbRules.Sql sql) => sql.SucceedsAsync("select set_config('role', 'authenticated', true)");

    private static Task<bool> AsOtherAsync(DbRules.Sql sql, Guid other) =>
        sql.SucceedsAsync($$"""select set_config('request.jwt.claims', '{"sub":"{{other}}","role":"authenticated"}', true)""");

    private static Task<bool> AsMeAgainAsync(DbRules.Sql sql) =>
        sql.SucceedsAsync("select set_config('request.jwt.claims', json_build_object('sub', @u, 'role', 'authenticated')::text, true)");

    /// <summary>Datas marcadas pelo resumo, ou vazio. <paramref name="at"/> em Brasília.</summary>
    private static Task<string> ClaimAsync(DbRules.Sql sql, string function, string at) =>
        sql.ScalarAsync<string>($"""
            select coalesce(string_agg(local_date::text, ','), '')
            from public.{function}('{at} America/Sao_Paulo'::timestamptz, @u)
            """);

    /// <summary>Quem foi marcado, entre mim e a outra pessoa, com o claim de todos.</summary>
    private static Task<string> ClaimEveryoneAsync(DbRules.Sql sql, string function, string at, Guid other) =>
        sql.ScalarAsync<string>($"""
            select coalesce(string_agg(user_id::text, ',' order by user_id), '')
            from public.{function}('{at} America/Sao_Paulo'::timestamptz)
            where user_id in (@u, '{other}')
            """);
}
