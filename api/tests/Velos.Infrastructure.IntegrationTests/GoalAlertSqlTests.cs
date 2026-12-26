using Npgsql;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// Os avisos de meta da 0027 (spec 024, parte b: RN3, RN6, CA2, CA5, CA-seg), no banco real. Tudo numa
/// transação DESFEITA no fim (<see cref="DbRules"/>). As metas e os aportes nascem "agora" (o
/// <c>created_at</c> é sempre <c>now()</c>), então os dias são contados a partir de hoje: o claim
/// recebe "hoje + N dias, às HH:MM" de Brasília e devolve "N:tipo".
/// </summary>
public class GoalAlertSqlTests
{
    private const string P256dh = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private const string Auth = "BTBZMqHH6r4Tts7J_aSIgg";
    private const string Today = "(now() at time zone 'America/Sao_Paulo')::date";

    /// <summary>CA2: 90% exatos disparam, 89,99% não; uma vez por meta; meta atingida não conta.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Nearly_there_goes_at_ninety_percent_once_per_goal()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);
            var trip = await GoalAsync(sql, 10_000);
            await ContributeAsync(sql, trip, 8_999);
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, 0));

            await AsUserAsync(sql);
            await ContributeAsync(sql, trip, 1);
            await AsSchedulerAsync(sql);
            Assert.Equal("0:near", await ClaimAsync(sql, 0, "12:01"));
            Assert.Equal("", await ClaimAsync(sql, 7));   // a mesma meta não repete

            await AsUserAsync(sql);
            var reached = await GoalAsync(sql, 10_000);
            await ContributeAsync(sql, reached, 10_000);
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, 14));   // atingida não está "quase lá"

            await AsUserAsync(sql);
            var car = await GoalAsync(sql, 10_000);
            await ContributeAsync(sql, car, 9_500);
            await AsSchedulerAsync(sql);
            Assert.Equal("14:near", await ClaimAsync(sql, 14, "12:01"));
        });
    }

    /// <summary>RN3: no máximo um por semana, e "quase lá" antes de "prazo chegando".</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task One_notice_a_week_nearly_there_before_the_deadline()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);
            var trip = await GoalAsync(sql, 10_000, deadlineInDays: 20);
            await ContributeAsync(sql, trip, 9_000);
            await AsSchedulerAsync(sql);

            Assert.Equal("0:near", await ClaimAsync(sql, 0));
            Assert.Equal("", await ClaimAsync(sql, 6));
            Assert.Equal("7:deadline", await ClaimAsync(sql, 7));
            Assert.Equal("", await ClaimAsync(sql, 14));
        });
    }

    /// <summary>Faltam 30 dias ou menos; prazo vencido não conta; o prazo mais próximo primeiro.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Deadline_within_thirty_days_and_never_after_it_passed()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);
            await GoalAsync(sql, 10_000, deadlineInDays: 31);
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, 0));
            Assert.Equal("1:deadline", await ClaimAsync(sql, 1));

            await AsUserAsync(sql);
            await GoalAsync(sql, 10_000, deadlineInDays: 3);
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, 10));   // venceu no dia 3
        });
    }

    /// <summary>
    /// Parada: 30 dias sem movimento nas metas não atingidas, no máximo uma vez por mês. O último
    /// movimento conta a data do aporte, o dia em que foi lançado e a criação da meta.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Stalled_after_thirty_days_without_movement_once_a_month()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);
            // m: o dia 1 de um mês, a pelo menos 40 dias de hoje; next: o dia 1 do mês seguinte.
            var m = await sql.ScalarAsync<int>($"select date_trunc('month', {Today} + 70)::date - {Today}");
            var next = await sql.ScalarAsync<int>($"select (date_trunc('month', {Today} + 70) + interval '1 month')::date - {Today}");
            var trip = await GoalAsync(sql, 10_000);
            await ContributeAsync(sql, trip, 1_000, inDays: m - 30);
            await AsSchedulerAsync(sql);

            Assert.Equal("", await ClaimAsync(sql, m - 1));
            Assert.Equal($"{m}:stalled", await ClaimAsync(sql, m));
            Assert.Equal("", await ClaimAsync(sql, m + 7));   // o mesmo mês
            Assert.Equal($"{next}:stalled", await ClaimAsync(sql, next));
        });
    }

    /// <summary>Entre duas "quase lá", a de maior percentual sai primeiro.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_highest_percentage_goes_first()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);
            var ninety = await GoalAsync(sql, 10_000);
            var ninetyFive = await GoalAsync(sql, 10_000);
            await ContributeAsync(sql, ninety, 9_000);
            await ContributeAsync(sql, ninetyFive, 9_500);
            await AsSchedulerAsync(sql);
            Assert.Equal("0:near", await ClaimAsync(sql, 0));

            // Sem a de 90%, não sobra "quase lá": o aviso do dia 0 foi o da de 95%.
            await AsUserAsync(sql);
            await sql.SucceedsAsync($"delete from public.goals where id = '{ninety}'");
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, 7));
        });
    }

    /// <summary>O prazo mais próximo sai primeiro, e prazo hoje (0 dias) ainda conta.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_closest_deadline_goes_first_and_today_still_counts()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);
            var dueToday = await GoalAsync(sql, 10_000, deadlineInDays: 0);
            await GoalAsync(sql, 10_000, deadlineInDays: 20);
            await AsSchedulerAsync(sql);
            Assert.Equal("0:deadline", await ClaimAsync(sql, 0));

            // Sem a de hoje, a de 20 dias ainda não recebeu: o aviso do dia 0 foi o da de hoje.
            await AsUserAsync(sql);
            await sql.SucceedsAsync($"delete from public.goals where id = '{dueToday}'");
            await AsSchedulerAsync(sql);
            Assert.Equal("7:deadline", await ClaimAsync(sql, 7));
        });
    }

    /// <summary>
    /// Parada é sobre todas as metas em andamento: um aporte recente em qualquer uma basta, e uma meta
    /// atingida não conta nem como parada nem como movimento. O aporte retroativo conta pelo dia em que foi
    /// lançado.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Stalled_looks_at_every_open_goal_and_ignores_reached_ones()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);
            var old = await GoalAsync(sql, 10_000);
            var reached = await GoalAsync(sql, 1_000);
            await ContributeAsync(sql, old, 1_000, inDays: -400);   // retroativo: lançado hoje
            await ContributeAsync(sql, reached, 1_000, inDays: 20);
            await AsSchedulerAsync(sql);

            Assert.Equal("", await ClaimAsync(sql, 29));
            Assert.Equal("30:stalled", await ClaimAsync(sql, 30));   // o aporte do dia 20 era da meta atingida

            await AsUserAsync(sql);
            var other = await GoalAsync(sql, 10_000);
            await ContributeAsync(sql, other, 1_000, inDays: 50);
            await AsSchedulerAsync(sql);
            // Num mês seguinte ao do "parada" e passada a semana, só não sai porque a outra meta teve movimento
            // (aporte do dia 50) há menos de 30 dias.
            var nextMonth = await sql.ScalarAsync<int>($"select (date_trunc('month', {Today} + 30) + interval '1 month')::date - {Today}");
            Assert.Equal("", await ClaimAsync(sql, Math.Max(nextMonth, 37)));
        });
    }

    /// <summary>Meta nova, sem aporte, só fica parada 30 dias depois de criada.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task A_new_goal_is_not_stalled()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);
            await GoalAsync(sql, 10_000);
            await AsSchedulerAsync(sql);

            Assert.Equal("", await ClaimAsync(sql, 29));
            Assert.Equal("30:stalled", await ClaimAsync(sql, 30));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Only_inside_the_window_and_never_turned_off_or_without_device()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);
            var trip = await GoalAsync(sql, 10_000);
            await ContributeAsync(sql, trip, 9_000);
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, 0, "11:59"));
            Assert.Equal("", await ClaimAsync(sql, 0, "14:00"));

            await AsUserAsync(sql);
            Assert.True(await sql.SucceedsAsync("update public.reminder_settings set goal_enabled = false where user_id = @u"));
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, 0));   // CA5

            await AsUserAsync(sql);
            await sql.SucceedsAsync("update public.reminder_settings set goal_enabled = true where user_id = @u");
            await sql.SucceedsAsync("delete from public.push_subscriptions where user_id = @u");
            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, 0));

            await AsUserAsync(sql);
            await sql.SucceedsAsync($"select public.save_push_subscription('https://web.push.apple.com/meta-{Guid.NewGuid():N}', '{P256dh}', '{Auth}')");
            await AsSchedulerAsync(sql);
            Assert.Equal("0:near", await ClaimAsync(sql, 0, "13:59"));
        });
    }

    /// <summary>CA-seg: a meta quase pronta de outra pessoa nunca vira aviso meu.</summary>
    [DatabaseFact(RequiresTestUser = true, RequiresFreshUser = true)]
    public async Task Another_persons_goals_never_enter_my_notices()
    {
        var other = TestDatabase.FreshUserId!.Value;
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);
            var mine = await GoalAsync(sql, 10_000);
            await ContributeAsync(sql, mine, 5_000);

            await sql.SucceedsAsync($$"""select set_config('request.jwt.claims', '{"sub":"{{other}}","role":"authenticated"}', true)""");
            var hers = await sql.ScalarAsync<Guid>(
                $"insert into public.goals (user_id, name, target_cents) values ('{other}', 'Dela', 10000) returning id");
            await sql.SucceedsAsync($"""
                insert into public.goal_contributions (user_id, goal_id, amount_cents)
                values ('{other}', '{hers}', 9500)
                """);
            await sql.SucceedsAsync("select set_config('request.jwt.claims', json_build_object('sub', @u, 'role', 'authenticated')::text, true)");

            await AsSchedulerAsync(sql);
            Assert.Equal("", await ClaimAsync(sql, 0));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_person_cannot_run_the_claim_nor_see_or_write_what_was_sent()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);

            Assert.Equal("42501", await sql.FailsWithAsync("select * from public.claim_due_goal_alerts(now(), @u)"));
            Assert.Equal("42501", await sql.FailsWithAsync(
                "insert into public.goal_notices (goal_id, user_id, kind, sent_on) values (gen_random_uuid(), @u, 'near', current_date)"));
            Assert.Equal("42501", await sql.FailsWithAsync("update public.goal_notices set sent_on = current_date"));
            Assert.Equal("42501", await sql.FailsWithAsync("delete from public.goal_notices"));
            Assert.Equal("42501", await sql.FailsWithAsync("update public.reminder_settings set goal_last_sent_on = null where user_id = @u"));
            Assert.Equal("42501", await sql.FailsWithAsync("update public.reminder_settings set goal_stalled_sent_on = null where user_id = @u"));
            Assert.Equal(0L, await sql.ScalarAsync<long>("""
                select count(*) from (values ('anon'), ('authenticated')) as r(role)
                where has_function_privilege(r.role, 'public.claim_due_goal_alerts(timestamptz, uuid)', 'EXECUTE')
                   or has_table_privilege(r.role, 'public.goal_notices', 'INSERT, UPDATE, DELETE')
                """));
            Assert.False(await sql.ScalarAsync<bool>("select has_table_privilege('anon', 'public.goal_notices', 'SELECT')"));
            // Apagar a meta (ou a conta) apaga o registro do aviso.
            Assert.Equal("c", await sql.ScalarAsync<string>("""
                select confdeltype::text from pg_constraint
                where conrelid = 'public.goal_notices'::regclass and confrelid = 'public.goals'::regclass
                """));
        });
    }

    /// <summary>
    /// CA-seg com duas pessoas candidatas e o claim de todos (como o agendador chama): o "parada" de cada uma
    /// usa só as metas dela. O meu aporte do dia 25 não salva a meta dela, criada hoje e sem aporte.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true, RequiresFreshUser = true)]
    public async Task With_two_candidates_each_notice_uses_only_its_owner_data()
    {
        var other = TestDatabase.FreshUserId!.Value;
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);
            var mine = await GoalAsync(sql, 10_000);
            await ContributeAsync(sql, mine, 100, inDays: 25);

            await AsOtherAsync(sql, other);
            await sql.SucceedsAsync($"delete from public.goals where user_id = '{other}'");
            await sql.SucceedsAsync($"""
                insert into public.reminder_settings (user_id, enabled, remind_at, goal_enabled) values ('{other}', true, '21:00', true)
                on conflict (user_id) do update set goal_enabled = true
                """);
            await sql.SucceedsAsync($"select public.save_push_subscription('https://web.push.apple.com/dela-{Guid.NewGuid():N}', '{P256dh}', '{Auth}')");
            await sql.SucceedsAsync($"insert into public.goals (user_id, name, target_cents) values ('{other}', 'Dela', 10000)");
            await AsMeAgainAsync(sql);

            await AsSchedulerAsync(sql);
            Assert.Equal($"{other}:stalled", await sql.ScalarAsync<string>($"""
                select coalesce(string_agg(user_id::text || ':' || notice, ','), '')
                from public.claim_due_goal_alerts((({Today} + 30) + time '12:00') at time zone 'America/Sao_Paulo')
                where user_id in (@u, '{other}')
                """));
        });
    }

    /// <summary>A pessoa lê o que saiu das próprias metas (vai na exportação), e só isso.</summary>
    [DatabaseFact(RequiresTestUser = true, RequiresFreshUser = true)]
    public async Task The_person_reads_only_the_notices_of_her_own_goals()
    {
        var other = TestDatabase.FreshUserId!.Value;
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);
            var trip = await GoalAsync(sql, 10_000);
            await ContributeAsync(sql, trip, 9_000);
            await AsSchedulerAsync(sql);
            Assert.Equal("0:near", await ClaimAsync(sql, 0));

            await AsUserAsync(sql);
            Assert.Equal(1L, await sql.ScalarAsync<long>($"select count(*) from public.goal_notices where goal_id = '{trip}'"));
            await AsOtherAsync(sql, other);
            Assert.Equal(0L, await sql.ScalarAsync<long>("select count(*) from public.goal_notices"));
            await AsMeAgainAsync(sql);
        });
    }

    /// <summary>
    /// 0031 (L81): a meta do aviso está a ser excluída no instante do ciclo. O agendador não espera por ela nem
    /// falha (a FK do registro cancelaria o aviso de todas as pessoas), e a pessoa não gasta o aviso da semana
    /// com uma meta que está a sumir. Precisa de dados gravados de verdade: corre uma semana depois do último
    /// aviso da conta de teste, a partir de 2001, e limpa tudo no fim.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task A_goal_being_deleted_neither_blocks_the_cycle_nor_spends_the_notice()
    {
        var goal = Guid.Empty;
        var day = "";
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await ArrangeAsync(sql);
            goal = await GoalAsync(sql, 10_000);
            await ContributeAsync(sql, goal, 9_000);
            day = await sql.ScalarAsync<string>(
                "select (coalesce(goal_last_sent_on, date '2001-01-01') + 7)::text from public.reminder_settings where user_id = @u");
        }, commit: true);
        try
        {
            await using var scheduler = await DbRules.OpenSchedulerAsync();
            await DbRules.InUserTransactionAsync(async sql =>
            {
                await sql.SucceedsAsync($"delete from public.goals where id = '{goal}'");
                Assert.Equal(0L, await ClaimCountAsync(scheduler, day));
            });

            // A exclusão foi desfeita: a pessoa não ficou marcada, e o aviso ainda sai no mesmo dia.
            Assert.Equal(1L, await ClaimCountAsync(scheduler, day));
        }
        finally
        {
            await DbRules.InUserTransactionAsync(async sql =>
            {
                await sql.SucceedsAsync($"delete from public.goals where id = '{goal}'");
                await sql.SucceedsAsync("delete from public.push_subscriptions where user_id = @u");
            }, commit: true);
        }
    }

    private static async Task<long> ClaimCountAsync(NpgsqlConnection scheduler, string day)
    {
        await using var command = new NpgsqlCommand(
            $"select count(*) from public.claim_due_goal_alerts(timestamp '{day} 12:00' at time zone 'America/Sao_Paulo', @u)",
            scheduler);
        command.Parameters.AddWithValue("u", TestDatabase.TestUserId!.Value);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static Task<bool> AsOtherAsync(DbRules.Sql sql, Guid other) =>
        sql.SucceedsAsync($$"""select set_config('request.jwt.claims', '{"sub":"{{other}}","role":"authenticated"}', true)""");

    private static Task<bool> AsMeAgainAsync(DbRules.Sql sql) =>
        sql.SucceedsAsync("select set_config('request.jwt.claims', json_build_object('sub', @u, 'role', 'authenticated')::text, true)");

    /// <summary>Sem metas antigas, com o aviso ligado e um aparelho.</summary>
    private static async Task ArrangeAsync(DbRules.Sql sql)
    {
        await sql.SucceedsAsync("delete from public.goals where user_id = @u");
        await sql.SucceedsAsync("""
            insert into public.reminder_settings (user_id, enabled, remind_at, goal_enabled)
            values (@u, true, '21:00', true)
            on conflict (user_id) do update set goal_enabled = true;
            """);
        await sql.SucceedsAsync($"select public.save_push_subscription('https://web.push.apple.com/meta-{Guid.NewGuid():N}', '{P256dh}', '{Auth}')");
    }

    private static Task<Guid> GoalAsync(DbRules.Sql sql, long targetCents, int? deadlineInDays = null) =>
        sql.ScalarAsync<Guid>($"""
            insert into public.goals (user_id, name, target_cents, deadline)
            values (@u, 'Meta de teste', {targetCents}, {(deadlineInDays is { } days ? $"{Today} + {days}" : "null")})
            returning id
            """);

    private static Task<bool> ContributeAsync(DbRules.Sql sql, Guid goal, long cents, int inDays = 0) =>
        sql.SucceedsAsync($"""
            insert into public.goal_contributions (user_id, goal_id, amount_cents, date)
            values (@u, '{goal}', {cents}, {Today} + {inDays})
            """);

    private static Task<bool> AsSchedulerAsync(DbRules.Sql sql) => sql.SucceedsAsync("select set_config('role', 'velos_jobs', true)");

    private static Task<bool> AsUserAsync(DbRules.Sql sql) => sql.SucceedsAsync("select set_config('role', 'authenticated', true)");

    /// <summary>"N:tipo" do que saiu em hoje + <paramref name="inDays"/>, às <paramref name="at"/> de Brasília.</summary>
    private static Task<string> ClaimAsync(DbRules.Sql sql, int inDays, string at = "12:00") =>
        sql.ScalarAsync<string>($"""
            select coalesce(string_agg((local_date - {Today})::text || ':' || notice, ','), '')
            from public.claim_due_goal_alerts((({Today} + {inDays}) + time '{at}') at time zone 'America/Sao_Paulo', @u)
            """);
}
