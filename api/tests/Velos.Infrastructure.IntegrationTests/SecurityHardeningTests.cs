using Npgsql;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// Endurecimento da spec 021 (migrations 0020–0023), no banco de teste, como a conta de teste.
/// Tudo numa transação DESFEITA no fim (<see cref="DbRules"/>).
/// </summary>
public class SecurityHardeningTests
{
    private const string Denied = "42501";
    private const string LimitReached = "54000";
    private const string InvalidParameter = "22023";
    private const long MaxCents = 99_999_999_999;

    private const string P256dh = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private const string OtherP256dh = "BDVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private const string Auth = "BTBZMqHH6r4Tts7J_aSIgg";

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Login_lockout_runs_only_in_the_lockout_role()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var email = $"bloqueio-{Guid.NewGuid():N}@example.com";
            var reserve = $"select allowed from public.reserve_login_attempt('{email}')";

            var release = $"select public.release_login_attempt('{email}')";

            // VW-03: quem tem a chave publicável (anon) ou uma sessão (authenticated) não bloqueia ninguém,
            // nem devolve tentativa. A API (velos_api) nem consegue mais virar anon.
            Assert.Equal(Denied, await sql.FailsWithAsync(reserve));
            Assert.Equal(Denied, await sql.FailsWithAsync(release));
            Assert.Equal(Denied, await sql.FailsWithAsync("select set_config('role', 'anon', true)"));
            Assert.False(await sql.ScalarAsync<bool>("""
                select has_function_privilege('anon', 'public.reserve_login_attempt(text)', 'EXECUTE')
                    or has_function_privilege('anon', 'public.release_login_attempt(text)', 'EXECUTE')
                """));

            await sql.SucceedsAsync("select set_config('role', 'velos_lockout', true)");
            for (var attempt = 1; attempt <= 5; attempt++)
            {
                Assert.True(await sql.ScalarAsync<bool>(reserve));
            }

            // CAPTCHA recusado não testou senha: a tentativa volta e o bloqueio da 5ª sai.
            await sql.SucceedsAsync(release);
            Assert.True(await sql.ScalarAsync<bool>(reserve));
            Assert.False(await sql.ScalarAsync<bool>(reserve));
            Assert.Equal(InvalidParameter, await sql.FailsWithAsync($"select * from public.reserve_login_attempt('{new string('a', 321)}')"));
            Assert.Equal(Denied, await sql.FailsWithAsync("select count(*) from public.login_attempts"));
            Assert.Equal(Denied, await sql.FailsWithAsync("select count(*) from public.accounts"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Catalog_has_no_open_doors()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            Assert.Equal(0L, await sql.ScalarAsync<long>("""
                select count(*) from pg_class c
                where c.relnamespace = 'public'::regnamespace and c.relkind in ('r', 'p') and not c.relrowsecurity
                """));
            Assert.Equal(0L, await sql.ScalarAsync<long>("""
                select count(*) from pg_proc p
                where p.pronamespace = 'public'::regnamespace and has_function_privilege('anon', p.oid, 'EXECUTE')
                """));
            Assert.Equal(0L, await sql.ScalarAsync<long>("""
                select count(*) from pg_class c
                where c.relnamespace = 'public'::regnamespace and c.relkind in ('r', 'p', 'v', 'm', 'S')
                  and has_table_privilege('anon', c.oid, 'SELECT, INSERT, UPDATE, DELETE, TRUNCATE, REFERENCES, TRIGGER')
                """));
            Assert.Equal(0L, await sql.ScalarAsync<long>("""
                select count(*) from pg_class c
                where c.relnamespace = 'public'::regnamespace and c.relkind in ('r', 'p')
                  and has_table_privilege('authenticated', c.oid, 'TRUNCATE, REFERENCES, TRIGGER')
                """));
            // authenticated executa só o que a API chama como usuário.
            Assert.Equal("clear_my_login_failures,save_push_subscription", await sql.ScalarAsync<string>("""
                select string_agg(p.proname, ',' order by p.proname) from pg_proc p
                where p.pronamespace = 'public'::regnamespace and has_function_privilege('authenticated', p.oid, 'EXECUTE')
                """));
            // Encerrar a conta (0024): só o papel próprio, que a API assume depois de reconferir a senha.
            // Nem authenticated (o papel do Data API), nem service_role, nem os outros velos_*.
            Assert.Equal("velos_account_closer", await sql.ScalarAsync<string>("""
                select string_agg(r.rolname, ',' order by r.rolname) from pg_roles r
                where has_function_privilege(r.oid, 'public.delete_my_account()', 'EXECUTE')
                  and not r.rolsuper and r.rolname not like 'pg\_%'
                """));
            // Nada novo nasce aberto: os privilégios padrão do postgres no public não citam anon nem authenticated.
            Assert.Equal(0L, await sql.ScalarAsync<long>("""
                select count(*) from pg_default_acl d, unnest(d.defaclacl) as item
                where d.defaclnamespace = 'public'::regnamespace and d.defaclrole = 'postgres'::regrole
                  and (item::text like 'anon=%' or item::text like 'authenticated=%' or item::text like '=%')
                """));
            // O EXECUTE de PUBLIC em função nova é um padrão GLOBAL (namespace 0): a linha por schema
            // acima não o desfaz. Sem a linha global, ela nem existiria e o padrão embutido valeria.
            Assert.True(await sql.ScalarAsync<bool>("""
                select exists (
                  select 1 from pg_default_acl d
                  where d.defaclrole = 'postgres'::regrole and d.defaclnamespace = 0 and d.defaclobjtype = 'f'
                    and not exists (select 1 from unnest(d.defaclacl) as item where item::text like '=%'))
                """));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Values_dates_and_texts_have_the_same_limits_as_the_api()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            const string check = PostgresErrorCodes.CheckViolation;
            var account = await sql.ScalarAsync<Guid>("insert into public.accounts (user_id, name, type) values (@u, 'Limites', 'checking') returning id");
            string Expense(long cents, string date) =>
                $"insert into public.transactions (user_id, account_id, type, amount_cents, date) values (@u, '{account}', 'expense', {cents}, date '{date}')";

            Assert.True(await sql.SucceedsAsync(Expense(MaxCents, "2000-01-01")));
            Assert.Equal(check, await sql.FailsWithAsync(Expense(MaxCents + 1, "2020-01-01")));
            Assert.Equal(check, await sql.FailsWithAsync(Expense(100, "1999-12-31")));
            Assert.Equal(check, await sql.FailsWithAsync(Expense(100, "2101-01-01")));

            Assert.Equal(check, await sql.FailsWithAsync($"insert into public.accounts (user_id, name, type, initial_balance_cents) values (@u, 'Grande', 'checking', {MaxCents + 1})"));
            Assert.Equal(check, await sql.FailsWithAsync($"insert into public.accounts (user_id, name, type, initial_balance_cents) values (@u, 'Grande', 'checking', {-MaxCents - 1})"));

            Assert.Equal(check, await sql.FailsWithAsync($"insert into public.goals (user_id, name, target_cents) values (@u, 'Meta', {MaxCents + 1})"));
            Assert.Equal(check, await sql.FailsWithAsync("insert into public.goals (user_id, name, target_cents, deadline) values (@u, 'Meta', 100, date '2101-01-01')"));
            var goal = await sql.ScalarAsync<Guid>("insert into public.goals (user_id, name, target_cents) values (@u, 'Meta', 100) returning id");
            Assert.Equal(check, await sql.FailsWithAsync($"insert into public.goal_contributions (user_id, goal_id, amount_cents) values (@u, '{goal}', {MaxCents + 1})"));
            Assert.Equal(check, await sql.FailsWithAsync($"insert into public.goal_contributions (user_id, goal_id, amount_cents, date) values (@u, '{goal}', 100, date '1999-12-31')"));

            Assert.Equal(check, await sql.FailsWithAsync("insert into public.categories (user_id, name, type, icon) values (@u, 'Ícone', 'expense', '<svg onload=x>')"));
            Assert.Equal(check, await sql.FailsWithAsync($"update public.profiles set name = '{new string('a', 81)}' where id = @u"));

            // Os nomes medem o texto bruto: 'Conta' seguido de espaços sem fim não passa mais pelo trim().
            var spaces = new string(' ', 100);
            Assert.Equal(check, await sql.FailsWithAsync($"insert into public.accounts (user_id, name, type) values (@u, 'Conta{spaces}', 'cash')"));
            Assert.Equal(check, await sql.FailsWithAsync($"insert into public.categories (user_id, name, type, icon) values (@u, 'Cat{spaces}', 'expense', 'tag')"));
            Assert.Equal(check, await sql.FailsWithAsync($"insert into public.goals (user_id, name, target_cents) values (@u, 'Meta{spaces}', 100)"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Account_type_never_changes_and_installments_need_a_card()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            const string check = PostgresErrorCodes.CheckViolation;
            var checking = await sql.ScalarAsync<Guid>("insert into public.accounts (user_id, name, type) values (@u, 'Corrente', 'checking') returning id");
            var card = await sql.ScalarAsync<Guid>("insert into public.accounts (user_id, name, type) values (@u, 'Cartão', 'credit_card') returning id");

            Assert.Equal(check, await sql.FailsWithAsync($"update public.accounts set type = 'cash' where id = '{checking}'"));
            Assert.True(await sql.SucceedsAsync($"update public.accounts set name = 'Corrente 2' where id = '{checking}'"));

            string Installment(Guid account) =>
                $"insert into public.transactions (user_id, account_id, type, amount_cents, date, installment_group_id, installment_number, installment_count) " +
                $"values (@u, '{account}', 'expense', 1000, current_date, '{Guid.NewGuid()}', 1, 2) returning id";

            var onCard = await sql.ScalarAsync<Guid>(Installment(card));
            Assert.Equal(check, await sql.FailsWithAsync(Installment(checking)));
            Assert.Equal(check, await sql.FailsWithAsync($"update public.transactions set account_id = '{checking}' where id = '{onCard}'"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Reminder_settings_cannot_be_deleted_to_reset_the_sent_day()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await sql.SucceedsAsync("""
                insert into public.reminder_settings (user_id, enabled, remind_at) values (@u, true, '21:00')
                on conflict (user_id) do update set enabled = excluded.enabled
                """);

            Assert.Equal(Denied, await sql.FailsWithAsync("delete from public.reminder_settings where user_id = @u"));
            Assert.True(await sql.SucceedsAsync("update public.reminder_settings set enabled = false where user_id = @u"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Push_devices_only_at_browser_services_and_never_taken_over()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var endpoint = $"https://web.push.apple.com/teste-{Guid.NewGuid():N}";
            Assert.Equal(PostgresErrorCodes.CheckViolation,
                await sql.FailsWithAsync($"select public.save_push_subscription('https://intranet.example.com/{Guid.NewGuid():N}', '{P256dh}', '{Auth}')"));
            Assert.Equal(PostgresErrorCodes.CheckViolation,
                await sql.FailsWithAsync($"select public.save_push_subscription('https://web.push.apple.com.evil.example/{Guid.NewGuid():N}', '{P256dh}', '{Auth}')"));
            Assert.True(await sql.SucceedsAsync($"select public.save_push_subscription('{endpoint}', '{P256dh}', '{Auth}')"));

            // Outra conta que só conhece o endereço (chaves diferentes) não adota o aparelho.
            await AsAnotherUserAsync(sql, Guid.NewGuid());
            Assert.True(await sql.SucceedsAsync($"select public.save_push_subscription('{endpoint}', '{OtherP256dh}', '{Auth}')"));

            await AsTestUserAsync(sql);
            Assert.Equal(1L, await sql.ScalarAsync<long>($"select count(*) from public.push_subscriptions where endpoint = '{endpoint}' and user_id = @u and p256dh = '{P256dh}'"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Each_person_has_a_ceiling_of_accounts()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var existing = await sql.ScalarAsync<long>("select count(*) from public.accounts");
            Assert.True(await sql.SucceedsAsync($"""
                insert into public.accounts (user_id, name, type)
                select @u, 'Cota ' || n, 'cash' from generate_series(1, {50 - existing}) as n
                """));

            Assert.Equal(LimitReached, await sql.FailsWithAsync("insert into public.accounts (user_id, name, type) values (@u, 'A 51ª', 'cash')"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Daily_ceilings_count_by_the_real_creation_time()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var account = await sql.ScalarAsync<Guid>("insert into public.accounts (user_id, name, type) values (@u, 'Janela', 'cash') returning id");

            // Quem grava não escolhe a hora de criação: senão escaparia da janela de 24 horas.
            var created = await sql.ScalarAsync<DateTime>($"""
                insert into public.transactions (user_id, account_id, type, amount_cents, date, created_at)
                values (@u, '{account}', 'expense', 100, current_date, timestamptz '2001-01-01')
                returning created_at
                """);
            Assert.True(created > DateTime.UtcNow.AddHours(-1));

            // Nem depois: um UPDATE que tentasse jogar a linha para o passado mantém a hora original.
            var moved = await sql.ScalarAsync<DateTime>($"""
                update public.transactions set created_at = timestamptz '2001-01-01', amount_cents = 200
                where account_id = '{account}' returning created_at
                """);
            Assert.True(moved > DateTime.UtcNow.AddHours(-1));

            // 5.000 lançamentos num teste seriam lentos: confere que o teto está ligado, com os números certos.
            Assert.Equal("transactions_quota:5000,24 hours|goal_contributions_quota:1000,24 hours", await sql.ScalarAsync<string>("""
                select string_agg(t.tgname || ':' || rtrim(replace(encode(t.tgargs, 'escape'), '\000', ','), ','),
                                  '|' order by t.tgrelid::regclass::text desc)
                from pg_trigger t
                where t.tgname in ('transactions_quota', 'goal_contributions_quota')
                """));
        });
    }

    [DatabaseFact(RequiresTestUser = true, RequiresFreshUser = true)]
    public async Task Closing_the_account_erases_only_the_caller()
    {
        // Spec 014 (VW-40). Apaga o segundo usuário de teste, que nenhum outro teste toca, numa
        // transação que é DESFEITA no fim: o usuário volta inteiro para o próximo teste.
        var fresh = TestDatabase.FreshUserId!.Value;
        var session = TestDatabase.FreshSessionId!.Value;
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await AsAnotherUserAsync(sql, fresh);
            var account = await sql.ScalarAsync<Guid>($"insert into public.accounts (user_id, name, type) values ('{fresh}', 'Encerrar', 'cash') returning id");
            await sql.SucceedsAsync($"insert into public.transactions (user_id, account_id, type, amount_cents, date) values ('{fresh}', '{account}', 'expense', 100, current_date)");

            // O registro de tentativas desse email (sem FK, só o hash) também tem de sair. O teste usa
            // o caminho real do bloqueio: o velos_api não lê o schema auth nem a tabela.
            const string Reserve = "select failed_count from public.reserve_login_attempt('nova@example.com')";
            await sql.SucceedsAsync("select set_config('role', 'velos_lockout', true)");
            await sql.SucceedsAsync(Reserve);
            Assert.Equal(2, await sql.ScalarAsync<int>(Reserve));

            // Como sessão de usuário (o papel do Data API) não executa, nem com a sessão certa.
            await AsCloserAsync(sql, fresh, session, role: "authenticated");
            Assert.Equal(Denied, await sql.FailsWithAsync("select public.delete_my_account()"));
            // Forjar o "sub" sem uma sessão viva dele não basta: sem session_id, ou com uma sessão inventada.
            await AsCloserAsync(sql, fresh, sessionId: null);
            Assert.Equal(Denied, await sql.FailsWithAsync("select public.delete_my_account()"));
            await AsCloserAsync(sql, fresh, Guid.NewGuid());
            Assert.Equal(Denied, await sql.FailsWithAsync("select public.delete_my_account()"));
            // A sessão do fresh não serve para apagar o usuário de teste.
            await AsCloserAsync(sql, TestDatabase.TestUserId!.Value, session);
            Assert.Equal(Denied, await sql.FailsWithAsync("select public.delete_my_account()"));

            await AsCloserAsync(sql, fresh, session);
            await sql.SucceedsAsync("select public.delete_my_account()");

            // O flow_state do PKCE (sem FK) saiu: o velos_api não lê o auth, mas a estatística da
            // transação conta a linha apagada (a fixture do test-db.ps1 pôs uma).
            Assert.True(await sql.ScalarAsync<long>("""
                select coalesce(sum(n_tup_del), 0)::bigint from pg_stat_xact_all_tables
                where schemaname = 'auth' and relname = 'flow_state'
                """) >= 1);

            await sql.SucceedsAsync("select set_config('role', 'authenticated', true)");
            await AsAnotherUserAsync(sql, fresh);
            Assert.Equal(0L, await sql.ScalarAsync<long>($"""
                select (select count(*) from public.profiles where id = '{fresh}')
                     + (select count(*) from public.accounts where user_id = '{fresh}')
                     + (select count(*) from public.transactions where user_id = '{fresh}')
                     + (select count(*) from public.categories where user_id = '{fresh}')
                     + (select count(*) from public.reminder_settings where user_id = '{fresh}')
                """));

            // Sem o registro antigo, a próxima tentativa recomeça do 1 (e não do 3).
            await sql.SucceedsAsync("select set_config('role', 'velos_lockout', true)");
            Assert.Equal(1, await sql.ScalarAsync<int>(Reserve));

            // Quem chamou foi só o fresh: o usuário de teste continua com o perfil.
            await sql.SucceedsAsync("select set_config('role', 'authenticated', true)");
            await AsTestUserAsync(sql);
            Assert.Equal(1L, await sql.ScalarAsync<long>("select count(*) from public.profiles where id = @u"));
            Assert.False(await sql.ScalarAsync<bool>("select has_function_privilege('anon', 'public.delete_my_account()', 'EXECUTE')"));
        });
    }

    /// <summary>
    /// O que sai na exportação é a tabela inteira (<c>to_jsonb(linha) - 'user_id'</c>). Uma coluna
    /// nova sairia sem ninguém decidir: este teste obriga a decidir (revisão de segurança da spec 014).
    /// Se a coluna nova não é para o titular ver, tire-a no MyAccountStore.ExportJsonAsync.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_exported_columns_are_a_decision_not_an_accident()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            Assert.Equal(ExportedColumns, await sql.ScalarAsync<string>("""
                select string_agg(c.relname || '.' || a.attname, ',' order by c.relname, a.attnum)
                from pg_attribute a join pg_class c on c.oid = a.attrelid
                where c.relnamespace = 'public'::regnamespace and a.attnum > 0 and not a.attisdropped
                  and c.relname in ('profiles', 'accounts', 'categories', 'category_limit_notices', 'fixed_items', 'fixed_item_months', 'transactions', 'goals', 'goal_contributions', 'goal_notices', 'reminder_settings')
                """));
        });
    }

    /// <summary>
    /// Toda tabela com <c>user_id</c> é dado da pessoa (L68): entra na exportação ou fica de fora por
    /// decisão escrita. Uma tabela nova faz este teste falhar até alguém decidir.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Every_table_with_user_id_is_a_decision_in_the_export()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            Assert.Equal(TablesWithUserId, await sql.ScalarAsync<string>("""
                select string_agg(c.relname, ',' order by c.relname)
                from pg_class c join pg_attribute a on a.attrelid = c.oid
                where c.relnamespace = 'public'::regnamespace and c.relkind in ('r', 'p')
                  and a.attname = 'user_id' and not a.attisdropped
                """));
        });
    }

    /// <summary>Todas na exportação (MyAccountStore.ExportJsonAsync); dos aparelhos e das chaves, sem os segredos.</summary>
    private const string TablesWithUserId =
        "accounts,categories,category_limit_notices,fixed_item_months,fixed_items,goal_contributions,goal_notices,goals,personal_access_tokens,push_subscriptions,reminder_settings,transactions";

    private const string ExportedColumns =
        "accounts.id,accounts.user_id,accounts.name,accounts.type,accounts.initial_balance_cents,accounts.created_at,accounts.updated_at,accounts.credit_limit_cents,accounts.closing_day,accounts.due_day,accounts.closing_days_before_due,"
        + "categories.id,categories.user_id,categories.name,categories.type,categories.color,categories.icon,categories.created_at,categories.updated_at,categories.monthly_limit_cents,"
        + "category_limit_notices.category_id,category_limit_notices.user_id,category_limit_notices.month,category_limit_notices.kind,category_limit_notices.sent_on,"
        + "fixed_item_months.item_id,fixed_item_months.user_id,fixed_item_months.month,fixed_item_months.transaction_id,fixed_item_months.created_at,"
        + "fixed_items.id,fixed_items.user_id,fixed_items.type,fixed_items.name,fixed_items.amount_cents,fixed_items.due_day,fixed_items.account_id,fixed_items.category_id,fixed_items.starts_on,fixed_items.paused_at,fixed_items.created_at,fixed_items.updated_at,"
        + "goal_contributions.id,goal_contributions.user_id,goal_contributions.goal_id,goal_contributions.amount_cents,goal_contributions.date,goal_contributions.created_at,goal_contributions.updated_at,"
        + "goal_notices.goal_id,goal_notices.user_id,goal_notices.kind,goal_notices.sent_on,"
        + "goals.id,goals.user_id,goals.name,goals.target_cents,goals.deadline,goals.created_at,goals.updated_at,"
        + "profiles.id,profiles.name,profiles.currency,profiles.created_at,profiles.updated_at,"
        + "reminder_settings.user_id,reminder_settings.enabled,reminder_settings.remind_at,reminder_settings.last_sent_on,reminder_settings.created_at,reminder_settings.updated_at,reminder_settings.market_enabled,reminder_settings.market_last_sent_on,reminder_settings.month_enabled,reminder_settings.month_last_sent_on,reminder_settings.spending_enabled,reminder_settings.spending_last_sent_on,reminder_settings.goal_enabled,reminder_settings.goal_last_sent_on,reminder_settings.goal_stalled_sent_on,"
        + "reminder_settings.week_summary_enabled,reminder_settings.week_summary_last_sent_on,reminder_settings.month_summary_enabled,reminder_settings.month_summary_last_sent_on,reminder_settings.limit_enabled,reminder_settings.limit_last_sent_on,"
        + "transactions.id,transactions.user_id,transactions.account_id,transactions.category_id,transactions.type,transactions.amount_cents,transactions.description,transactions.date,transactions.transfer_account_id,transactions.created_at,transactions.updated_at,transactions.import_id,transactions.installment_group_id,transactions.installment_number,transactions.installment_count";

    private static Task<bool> AsCloserAsync(DbRules.Sql sql, Guid userId, Guid? sessionId, string role = "velos_account_closer")
    {
        var claims = sessionId is null
            ? $$"""{"sub":"{{userId}}","role":"authenticated"}"""
            : $$"""{"sub":"{{userId}}","role":"authenticated","session_id":"{{sessionId}}"}""";
        return sql.SucceedsAsync($"select set_config('role', '{role}', true), set_config('request.jwt.claims', '{claims}', true)");
    }

    private static Task<bool> AsAnotherUserAsync(DbRules.Sql sql, Guid userId) =>
        sql.SucceedsAsync($$"""select set_config('request.jwt.claims', '{"sub":"{{userId}}","role":"authenticated"}', true)""");

    private static Task<bool> AsTestUserAsync(DbRules.Sql sql) =>
        sql.SucceedsAsync("""select set_config('request.jwt.claims', json_build_object('sub', @u, 'role', 'authenticated')::text, true)""");
}
