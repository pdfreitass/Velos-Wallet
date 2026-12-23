using System.Globalization;
using Npgsql;
using Velos.Domain.Categories;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// A 0030 (spec 029) no banco real: as regras do limite (RN1) e quem recebe o aviso (RN3, RN6). Tudo
/// numa transação DESFEITA no fim (<see cref="DbRules"/>), em março de 2031, onde não há outros dados.
/// </summary>
public class LimitAlertSqlTests
{
    private const string P256dh = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private static readonly string[] RefusedLimits = ["0", "-1", "100000000000"];

    private const string Auth = "BTBZMqHH6r4Tts7J_aSIgg";

    /// <summary>A RN3 está escrita em C# e em SQL: as duas têm de concordar em cada borda.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_database_and_the_domain_agree_on_every_edge()
    {
        foreach (var spent in new long[] { 1, 7_999, 8_000, 8_001, 9_999, 10_000, 10_001, 50_000 })
        {
            await DbRules.InUserTransactionAsync(async sql =>
            {
                var account = await ArrangeAsync(sql);
                await SpendAsync(sql, account, await CategoryAsync(sql, 10_000), spent);
                var expected = LimitRules.StatusOf(spent, 10_000) switch
                {
                    LimitStatus.Over => "over",
                    LimitStatus.Near => "near",
                    _ => "",
                };
                Assert.Equal(expected, await ClaimAsync(sql, "2031-03-10"));
            });
        }
    }

    /// <summary>CA6: um "perto", depois um "passou" noutro dia, e nada mais no mês; no mês seguinte recomeça.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Ca6_near_then_over_once_each_and_again_next_month()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var account = await ArrangeAsync(sql);
            var market = await CategoryAsync(sql, 10_000);
            await SpendAsync(sql, account, market, 8_000);
            Assert.Equal("near", await ClaimAsync(sql, "2031-03-10"));
            Assert.Equal("", await ClaimAsync(sql, "2031-03-11"));

            await SpendAsync(sql, account, market, 2_001);
            Assert.Equal("over", await ClaimAsync(sql, "2031-03-12"));
            Assert.Equal("", await ClaimAsync(sql, "2031-03-13"));

            await SpendAsync(sql, account, market, 9_000, "2031-04-02");
            Assert.Equal("near", await ClaimAsync(sql, "2031-04-02"));
            Assert.Equal("2031-04-01", await sql.ScalarAsync<string>(
                "select string_agg(month::text, ',') from public.category_limit_notices"));   // sem histórico
        });
    }

    /// <summary>RN6: já passou sem ter saído o "perto": só o "passou"; e baixar o gasto não traz o "perto".</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task After_over_a_near_never_goes()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var account = await ArrangeAsync(sql);
            var market = await CategoryAsync(sql, 10_000);
            await SpendAsync(sql, account, market, 12_000);
            Assert.Equal("over", await ClaimAsync(sql, "2031-03-10"));

            await AsUserAsync(sql);
            await sql.SucceedsAsync($"update public.categories set monthly_limit_cents = 14000 where id = '{market}'");
            Assert.Equal("", await ClaimAsync(sql, "2031-03-11"));
        });
    }

    /// <summary>RN6: duas categorias no mesmo dia dão uma notificação, com o caso mais grave, e as duas ficam marcadas.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Two_categories_on_the_same_day_make_one_notice()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var account = await ArrangeAsync(sql);
            await SpendAsync(sql, account, await CategoryAsync(sql, 10_000), 9_000);
            await SpendAsync(sql, account, await CategoryAsync(sql, 10_000), 11_000);

            Assert.Equal("over", await ClaimAsync(sql, "2031-03-10"));
            Assert.Equal("", await ClaimAsync(sql, "2031-03-11"));
            await AsUserAsync(sql);
            Assert.Equal("near,over", await sql.ScalarAsync<string>(
                "select string_agg(kind, ',' order by kind) from public.category_limit_notices where month = '2031-03-01'"));
        });
    }

    /// <summary>No máximo um por dia: o que cruza depois do aviso de hoje fica para amanhã.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task One_notice_a_day_at_most()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var account = await ArrangeAsync(sql);
            await SpendAsync(sql, account, await CategoryAsync(sql, 10_000), 9_000);
            Assert.Equal("near", await ClaimAsync(sql, "2031-03-10"));

            await SpendAsync(sql, account, await CategoryAsync(sql, 10_000), 20_000);
            Assert.Equal("", await ClaimAsync(sql, "2031-03-10", "19:59"));
            Assert.Equal("over", await ClaimAsync(sql, "2031-03-11"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Only_inside_the_window_and_never_turned_off_or_without_device()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var account = await ArrangeAsync(sql);
            await SpendAsync(sql, account, await CategoryAsync(sql, 10_000), 9_000);
            Assert.Equal("", await ClaimAsync(sql, "2031-03-10", "17:59"));
            Assert.Equal("", await ClaimAsync(sql, "2031-03-10", "20:00"));

            await AsUserAsync(sql);
            await sql.SucceedsAsync("update public.reminder_settings set limit_enabled = false where user_id = @u");
            Assert.Equal("", await ClaimAsync(sql, "2031-03-10"));   // CA7

            await AsUserAsync(sql);
            await sql.SucceedsAsync("update public.reminder_settings set limit_enabled = true where user_id = @u");
            await sql.SucceedsAsync("delete from public.push_subscriptions where user_id = @u");
            Assert.Equal("", await ClaimAsync(sql, "2031-03-10"));

            await DeviceAsync(sql);
            Assert.Equal("near", await ClaimAsync(sql, "2031-03-10", "19:59"));
        });
    }

    /// <summary>Receita não abate (RN2), categoria sem limite não avisa, e outro mês não conta.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Other_months_and_categories_without_limit_do_not_count()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var account = await ArrangeAsync(sql);
            var market = await CategoryAsync(sql, 10_000);
            await SpendAsync(sql, account, market, 90_000, "2031-02-28");
            await SpendAsync(sql, account, market, 90_000, "2031-04-01");
            await SpendAsync(sql, account, await CategoryAsync(sql, null), 90_000);
            Assert.Equal("", await ClaimAsync(sql, "2031-03-10"));

            // Data futura dentro do mês conta, como no Início.
            await SpendAsync(sql, account, market, 8_000, "2031-03-31");
            Assert.Equal("near", await ClaimAsync(sql, "2031-03-10"));
        });
    }

    /// <summary>RN1 no próprio banco, para qualquer caminho que não passe pela API (CA8).</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Ca8_the_database_refuses_impossible_limits()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var market = await CategoryAsync(sql, 1);
            foreach (var cents in RefusedLimits)
            {
                Assert.Equal("23514", await sql.FailsWithAsync(
                    $"update public.categories set monthly_limit_cents = {cents} where id = '{market}'"));
            }

            Assert.True(await sql.SucceedsAsync($"update public.categories set monthly_limit_cents = 99999999999 where id = '{market}'"));
            Assert.Equal("23514", await sql.FailsWithAsync(
                $"insert into public.categories (user_id, name, type, monthly_limit_cents) values (@u, 'R {Guid.NewGuid().ToString("N")[..8]}', 'income', 100)"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_person_cannot_run_the_claim_nor_write_what_was_sent()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);
            Assert.Equal("42501", await sql.FailsWithAsync("select * from public.claim_due_limit_alerts(now(), @u)"));
            Assert.Equal("42501", await sql.FailsWithAsync("""
                insert into public.category_limit_notices (category_id, user_id, month, kind, sent_on)
                values (gen_random_uuid(), @u, '2031-03-01', 'near', '2031-03-01')
                """));
            Assert.Equal("42501", await sql.FailsWithAsync("update public.category_limit_notices set sent_on = current_date"));
            Assert.Equal("42501", await sql.FailsWithAsync("delete from public.category_limit_notices"));
            Assert.Equal("42501", await sql.FailsWithAsync("update public.reminder_settings set limit_last_sent_on = null where user_id = @u"));
            Assert.False(await sql.ScalarAsync<bool>("""
                select has_table_privilege('anon', 'public.category_limit_notices', 'SELECT')
                    or has_function_privilege('anon', 'public.claim_due_limit_alerts(timestamptz, uuid)', 'EXECUTE')
                """));
        });
    }

    /// <summary>CA-seg: com duas pessoas, cada aviso usa só os gastos do dono, e cada uma só lê o que é seu.</summary>
    [DatabaseFact(RequiresTestUser = true, RequiresFreshUser = true)]
    public async Task Another_persons_spending_never_enters_my_notice()
    {
        var other = TestDatabase.FreshUserId!.Value;
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var account = await ArrangeAsync(sql);
            var mine = await CategoryAsync(sql, 10_000);
            await SpendAsync(sql, account, mine, 5_000);

            await BecomeAsync(sql, other);
            await sql.SucceedsAsync($"""
                insert into public.reminder_settings (user_id, enabled, remind_at) values ('{other}', true, '21:00')
                on conflict (user_id) do update set limit_enabled = true
                """);
            await DeviceAsync(sql);
            var hers = await CategoryAsync(sql, 10_000, other);
            await SpendAsync(sql, await AccountAsync(sql, other), hers, 11_000, owner: other);

            await AsSchedulerAsync(sql);
            Assert.Equal($"{other}:over", await sql.ScalarAsync<string>($"""
                select coalesce(string_agg(user_id::text || ':' || notice, ','), '')
                from public.claim_due_limit_alerts(timestamp '2031-03-10 18:00' at time zone 'America/Sao_Paulo')
                where user_id in (@u, '{other}')
                """));

            await AsUserAsync(sql);
            Assert.Equal(1L, await sql.ScalarAsync<long>("select count(*) from public.category_limit_notices"));
            await BecomeAsync(sql, TestDatabase.TestUserId!.Value);
            Assert.Equal(0L, await sql.ScalarAsync<long>("select count(*) from public.category_limit_notices where month = '2031-03-01'"));
        });
    }

    /// <summary>CA-lgpd: excluir a categoria apaga o registro dos avisos dela.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Deleting_the_category_deletes_its_notices()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var account = await ArrangeAsync(sql);
            var market = await CategoryAsync(sql, 10_000);
            await SpendAsync(sql, account, market, 9_000);
            Assert.Equal("near", await ClaimAsync(sql, "2031-03-10"));

            await AsUserAsync(sql);
            await sql.SucceedsAsync($"delete from public.categories where id = '{market}'");
            Assert.Equal(0L, await sql.ScalarAsync<long>("select count(*) from public.category_limit_notices where month = '2031-03-01'"));
        });
    }

    /// <summary>
    /// Dois agendadores ao mesmo tempo (um deploy com o contentor antigo ainda de pé): o segundo salta a
    /// pessoa enquanto o primeiro não confirma, e depois já a encontra marcada. Precisa de dados gravados
    /// de verdade, por isso fica em 2001 (antes de qualquer outra data) e limpa tudo no fim.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Two_schedulers_or_a_deletion_at_the_same_time_do_no_harm()
    {
        var category = Guid.Empty;
        var account = Guid.Empty;
        await CommittedAsync(async sql =>
        {
            account = await ArrangeAsync(sql);
            category = await CategoryAsync(sql, 10_000);
            await SpendAsync(sql, account, category, 9_000, "2001-03-05");
        });
        try
        {
            await using var first = await SchedulerAsync();
            await using var second = await SchedulerAsync();
            await using var running = await first.BeginTransactionAsync();
            Assert.Equal(1L, await ClaimCountAsync(first));
            Assert.Equal(0L, await ClaimCountAsync(second));
            await running.CommitAsync();
            Assert.Equal(0L, await ClaimCountAsync(second));

            // No dia seguinte a categoria passa do limite e está a ser excluída no instante do ciclo: o
            // agendador não espera por ela nem falha (a FK do registro cancelaria o aviso de todos).
            await CommittedAsync(sql => SpendAsync(sql, account, category, 9_000, "2001-03-05"));
            await using (var timeout = new NpgsqlCommand("set statement_timeout = '5s'", second)) await timeout.ExecuteNonQueryAsync();
            await DbRules.InUserTransactionAsync(async sql =>
            {
                await sql.SucceedsAsync($"delete from public.categories where id = '{category}'");
                Assert.Equal(1L, await ClaimCountAsync(second, 11));
            });
        }
        finally
        {
            await CommittedAsync(async sql =>
            {
                await sql.SucceedsAsync($"delete from public.accounts where id = '{account}'");
                await sql.SucceedsAsync($"delete from public.categories where id = '{category}'");
                await sql.SucceedsAsync("delete from public.push_subscriptions where user_id = @u");
            });
        }
    }

    private static async Task<NpgsqlConnection> SchedulerAsync()
    {
        var connection = new NpgsqlConnection(TestDatabase.ConnectionString);
        await connection.OpenAsync();
        await using var role = new NpgsqlCommand("set role velos_jobs", connection);
        await role.ExecuteNonQueryAsync();
        return connection;
    }

    private static async Task<long> ClaimCountAsync(NpgsqlConnection connection, int day = 10)
    {
        await using var command = new NpgsqlCommand(
            $"select count(*) from public.claim_due_limit_alerts(timestamp '2001-03-{day} 18:00' at time zone 'America/Sao_Paulo', @u)",
            connection);
        command.Parameters.AddWithValue("u", TestDatabase.TestUserId!.Value);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static Task CommittedAsync(Func<DbRules.Sql, Task> body) => DbRules.InUserTransactionAsync(body, commit: true);

    /// <summary>O aviso ligado, um aparelho e uma conta; devolve a conta.</summary>
    private static async Task<Guid> ArrangeAsync(DbRules.Sql sql)
    {
        await sql.SucceedsAsync("""
            insert into public.reminder_settings (user_id, enabled, remind_at, limit_enabled)
            values (@u, true, '21:00', true)
            on conflict (user_id) do update set limit_enabled = true
            """);
        await DeviceAsync(sql);
        return await AccountAsync(sql);
    }

    private static Task<bool> DeviceAsync(DbRules.Sql sql) =>
        sql.SucceedsAsync($"select public.save_push_subscription('https://web.push.apple.com/limite-{Guid.NewGuid():N}', '{P256dh}', '{Auth}')");

    private static Task<Guid> AccountAsync(DbRules.Sql sql, Guid? owner = null) =>
        sql.ScalarAsync<Guid>($"""
            insert into public.accounts (user_id, name, type) values ({Owner(owner)}, 'L {Guid.NewGuid().ToString("N")[..8]}', 'checking')
            returning id
            """);

    private static Task<Guid> CategoryAsync(DbRules.Sql sql, long? limitCents, Guid? owner = null) =>
        sql.ScalarAsync<Guid>($"""
            insert into public.categories (user_id, name, type, monthly_limit_cents)
            values ({Owner(owner)}, 'L {Guid.NewGuid().ToString("N")[..8]}', 'expense', {limitCents?.ToString(CultureInfo.InvariantCulture) ?? "null"})
            returning id
            """);

    /// <summary>Volta ao papel da pessoa antes: os testes alternam entre lançar e correr o agendador.</summary>
    private static async Task SpendAsync(
        DbRules.Sql sql, Guid account, Guid category, long cents, string date = "2031-03-05", Guid? owner = null)
    {
        await AsUserAsync(sql);
        await sql.SucceedsAsync($"""
            insert into public.transactions (user_id, account_id, category_id, type, amount_cents, date)
            values ({Owner(owner)}, '{account}', '{category}', 'expense', {cents}, '{date}')
            """);
    }

    private static string Owner(Guid? owner) => owner is { } id ? $"'{id}'" : "@u";

    private static Task<bool> BecomeAsync(DbRules.Sql sql, Guid user) =>
        sql.SucceedsAsync($$"""select set_config('request.jwt.claims', '{"sub":"{{user}}","role":"authenticated"}', true)""");

    private static Task<bool> AsSchedulerAsync(DbRules.Sql sql) => sql.SucceedsAsync("select set_config('role', 'velos_jobs', true)");

    private static Task<bool> AsUserAsync(DbRules.Sql sql) => sql.SucceedsAsync("select set_config('role', 'authenticated', true)");

    private static async Task<string> ClaimAsync(DbRules.Sql sql, string day, string at = "18:00")
    {
        await AsSchedulerAsync(sql);
        var notice = await sql.ScalarAsync<string>($"""
            select coalesce(string_agg(notice, ','), '')
            from public.claim_due_limit_alerts(timestamp '{day} {at}' at time zone 'America/Sao_Paulo', @u)
            """);
        await AsUserAsync(sql);
        return notice;
    }
}
