using System.Globalization;
using Npgsql;
using Velos.Application.Reminders;
using Velos.Domain.Categories;
using Velos.Domain.Reminders;
using Velos.Infrastructure.Persistence;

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
    /// pessoa enquanto o primeiro não confirma, e depois já a encontra marcada.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public Task Two_schedulers_or_a_deletion_at_the_same_time_do_no_harm() =>
        WithSavedSpendingAsync(9_000, async saved =>
        {
            await using var first = await DbRules.OpenSchedulerAsync();
            await using var second = await DbRules.OpenSchedulerAsync();
            await using var running = await first.BeginTransactionAsync();
            Assert.Equal(1L, await ClaimCountAsync(first, saved.Day(10)));
            Assert.Equal(0L, await ClaimCountAsync(second, saved.Day(10)));
            await running.CommitAsync();
            Assert.Equal(0L, await ClaimCountAsync(second, saved.Day(10)));

            // No dia seguinte a categoria passa do limite e está a ser excluída no instante do ciclo: o
            // agendador não espera por ela nem falha (a FK do registro cancelaria o aviso de todos), e a pessoa
            // não gasta o aviso do dia com uma categoria que está a sumir.
            await CommittedAsync(sql => SpendAsync(sql, saved.Account, saved.Category, 9_000, saved.Day(5)));
            await DbRules.InUserTransactionAsync(async sql =>
            {
                await sql.SucceedsAsync($"delete from public.categories where id = '{saved.Category}'");
                Assert.Equal("", await ClaimNoticesAsync(second, saved.Day(11)));
            });

            // A exclusão foi desfeita: a pessoa não ficou marcada, e o aviso ainda sai no mesmo dia.
            Assert.Equal("over", await ClaimNoticesAsync(second, saved.Day(11)));
        });

    /// <summary>
    /// A categoria está a ser renomeada no instante do ciclo (o nome é chave de um índice único, e a linha fica
    /// presa). Marcar a pessoa sem registrar o aviso repetia-o no dia seguinte, contra a RN6: o aviso espera
    /// pelo minuto seguinte e sai uma vez só.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public Task A_category_being_renamed_is_noticed_a_minute_later_and_only_once() =>
        WithSavedSpendingAsync(9_000, async saved =>
        {
            await using var scheduler = await DbRules.OpenSchedulerAsync();
            await DbRules.InUserTransactionAsync(async sql =>
            {
                await sql.SucceedsAsync($"update public.categories set name = 'L renomeada' where id = '{saved.Category}'");
                Assert.Equal("", await ClaimNoticesAsync(scheduler, saved.Day(10)));
            });

            Assert.Equal("near", await ClaimNoticesAsync(scheduler, saved.Day(10)));
            Assert.Equal("", await ClaimNoticesAsync(scheduler, saved.Day(11)));
        });

    /// <summary>
    /// Duas categorias no mesmo dia, e a mais grave está a ser excluída: o aviso fala só da que fica. Dizer
    /// "passou" por uma categoria que já não existe mandaria a pessoa procurar o que não vai achar.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public Task The_notice_does_not_count_a_category_that_is_being_deleted() =>
        WithSavedSpendingAsync(9_000, async saved =>
        {
            var leaving = Guid.Empty;
            await CommittedAsync(async sql =>
            {
                leaving = await CategoryAsync(sql, 10_000);
                await SpendAsync(sql, saved.Account, leaving, 15_000, saved.Day(5));
            });
            try
            {
                await using var scheduler = await DbRules.OpenSchedulerAsync();
                await DbRules.InUserTransactionAsync(async sql =>
                {
                    await sql.SucceedsAsync($"delete from public.categories where id = '{leaving}'");
                    Assert.Equal("near", await ClaimNoticesAsync(scheduler, saved.Day(10)));
                });
            }
            finally
            {
                await CommittedAsync(sql => sql.SucceedsAsync($"delete from public.categories where id = '{leaving}'"));
            }
        });

    /// <summary>
    /// O caminho do agendador até o texto: o <see cref="ReminderJobStore"/> lê "near" e "over" como avisos de
    /// limite. Lido como aviso de meta, o "near" sairia com o texto das metas, e o "over" daria erro depois de
    /// a pessoa já estar marcada.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public Task The_scheduler_reads_near_and_over_as_limit_notices() =>
        WithSavedSpendingAsync(9_000, async saved =>
        {
            await using var db = TestDatabase.CreateContext();
            var store = new ReminderJobStore(new JobDbSession(db));
            var me = TestDatabase.TestUserId!.Value;

            Assert.Equal(
                [new DueReminder(me, new DateOnly(saved.Month.Year, saved.Month.Month, 10), 0, Limit: LimitNotice.Near)],
                await store.ClaimDueAsync(ReminderKind.Limit, await SixPmAsync(saved.Day(10)), default));

            await CommittedAsync(sql => SpendAsync(sql, saved.Account, saved.Category, 2_000, saved.Day(5)));
            Assert.Equal(
                [new DueReminder(me, new DateOnly(saved.Month.Year, saved.Month.Month, 11), 0, Limit: LimitNotice.Over)],
                await store.ClaimDueAsync(ReminderKind.Limit, await SixPmAsync(saved.Day(11)), default));
        });

    private sealed record Saved(DateOnly Month, Guid Account, Guid Category)
    {
        public string Day(int day) => $"{Month:yyyy-MM}-{day:00}";
    }

    /// <summary>
    /// Dados gravados de verdade, para os testes com mais de uma conexão: uma categoria com limite de R$ 100 e
    /// um gasto, num mês só deste teste (o seguinte ao do último aviso, a partir de 2001: a data de envio não
    /// se apaga). Limpa tudo no fim.
    /// </summary>
    private static async Task WithSavedSpendingAsync(long spentCents, Func<Saved, Task> body)
    {
        var saved = new Saved(default, Guid.Empty, Guid.Empty);
        await CommittedAsync(async sql =>
        {
            var account = await ArrangeAsync(sql);
            var month = await sql.ScalarAsync<string>("""
                select (date_trunc('month', coalesce(limit_last_sent_on, date '2001-01-01')) + interval '1 month')::date::text
                from public.reminder_settings where user_id = @u
                """);
            saved = new Saved(DateOnly.Parse(month, CultureInfo.InvariantCulture), account, await CategoryAsync(sql, 10_000));
            await SpendAsync(sql, account, saved.Category, spentCents, saved.Day(5));
        });
        try
        {
            await body(saved);
        }
        finally
        {
            await CommittedAsync(async sql =>
            {
                await sql.SucceedsAsync($"delete from public.accounts where id = '{saved.Account}'");
                await sql.SucceedsAsync($"delete from public.categories where id = '{saved.Category}'");
                await sql.SucceedsAsync("delete from public.push_subscriptions where user_id = @u");
            });
        }
    }

    private static async Task<long> ClaimCountAsync(NpgsqlConnection scheduler, string day)
    {
        await using var command = new NpgsqlCommand(
            $"select count(*) from public.claim_due_limit_alerts(timestamp '{day} 18:00' at time zone 'America/Sao_Paulo', @u)",
            scheduler);
        command.Parameters.AddWithValue("u", TestDatabase.TestUserId!.Value);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>O que o agendador avisaria à conta de teste: "near", "over" ou vazio.</summary>
    private static async Task<string> ClaimNoticesAsync(NpgsqlConnection scheduler, string day)
    {
        await using var command = new NpgsqlCommand(
            $"select coalesce(string_agg(notice, ','), '') from public.claim_due_limit_alerts(timestamp '{day} 18:00' at time zone 'America/Sao_Paulo', @u)",
            scheduler);
        command.Parameters.AddWithValue("u", TestDatabase.TestUserId!.Value);
        return (string)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>18h de Brasília nesse dia, contadas pelo banco: o Windows não conhece o horário de verão de 2001.</summary>
    private static async Task<DateTimeOffset> SixPmAsync(string day)
    {
        var at = default(DateTime);
        await DbRules.InUserTransactionAsync(async sql =>
            at = await sql.ScalarAsync<DateTime>($"select timestamp '{day} 18:00' at time zone 'America/Sao_Paulo'"));
        return new DateTimeOffset(at);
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
