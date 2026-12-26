using Velos.Application.Accounts;
using Velos.Application.Categories;
using Velos.Application.FixedItems;
using Velos.Application.Transactions;
using Velos.Domain.Accounts;
using Velos.Domain.Categories;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// As contas fixas (spec 030) contra o banco real: a soma do que falta (RN8), um lançamento só por mês (RN7),
/// o que volta a faltar, e a RLS (CA-seg). Usa março de 2003 para não misturar com outros dados.
/// </summary>
public class FixedItemStoreTests
{
    private static readonly DateOnly March = new(2003, 3, 1);
    private static readonly DateOnly Paid = new(2003, 3, 10);

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Ca1_ca2_settling_creates_the_launch_and_lowers_what_is_missing()
    {
        await using var me = StoreTestContext.Me();
        await using var scene = await Scene.StartAsync(me);
        var before = await MonthAsync(me);
        var balance = await BalanceAsync(me, scene.Account);
        var gym = await scene.AddAsync("Academia", 9_990);
        var salary = await scene.AddAsync("Salário", 300_000, TransactionType.Income);

        var pending = await MonthAsync(me);
        Assert.Equal((9_990, 300_000), (pending.ToPayCents - before.ToPayCents, pending.ToReceiveCents - before.ToReceiveCents));
        Assert.Equal(balance, await BalanceAsync(me, scene.Account));

        // CA3: o valor pago é outro; o cadastrado continua.
        Assert.Equal(FixedMonthChange.Done, await SettleAsync(me, gym, 11_000));

        var month = await MonthAsync(me);
        var row = Assert.Single(month.Rows, r => r.Id == gym);
        Assert.Equal((0, 300_000), (month.ToPayCents - before.ToPayCents, month.ToReceiveCents - before.ToReceiveCents));
        Assert.Equal((9_990, 11_000, Paid), (row.AmountCents, row.Current!.Payment!.AmountCents, row.Current.Payment.Date));
        Assert.Equal(balance - 11_000, await BalanceAsync(me, scene.Account));

        var launch = (await me.Transactions.GetAsync(me.UserId, row.Current.Payment.TransactionId, default)).Value!;
        Assert.Equal(
            (TransactionType.Expense, 11_000, Paid, "Academia", scene.Account, (Guid?)scene.Category),
            (launch.Type, launch.AmountCents, launch.Date, launch.Description, launch.AccountId, launch.CategoryId));
        Assert.Null(Assert.Single(month.Rows, r => r.Id == salary).Current);
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Ca5_two_taps_create_one_launch()
    {
        await using var me = StoreTestContext.Me();
        await using var other = StoreTestContext.Me();
        await using var scene = await Scene.StartAsync(me);
        var gym = await scene.AddAsync("Academia", 9_990);
        var balance = await BalanceAsync(me, scene.Account);

        var changes = await Task.WhenAll(SettleAsync(me, gym, 9_990), SettleAsync(other, gym, 9_990));

        Assert.Equal([FixedMonthChange.Done, FixedMonthChange.Done], changes);
        Assert.Equal(balance - 9_990, await BalanceAsync(me, scene.Account));
        // Com outro valor não é a repetição do mesmo toque.
        Assert.Equal(FixedMonthChange.AlreadySettled, await SettleAsync(other, gym, 5_000));
        Assert.Equal(FixedMonthChange.AlreadySettled, (await me.FixedItems.SkipAsync(me.UserId, gym, March, default)).Value);
        Assert.Equal(balance - 9_990, await BalanceAsync(me, scene.Account));
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Ca4_an_existing_launch_is_linked_without_a_new_one_and_only_once()
    {
        await using var me = StoreTestContext.Me();
        await using var scene = await Scene.StartAsync(me);
        var gym = await scene.AddAsync("Academia", 9_990);
        var other = await scene.AddAsync("Outra academia", 9_990);
        var launch = await scene.SpendAsync(9_990, "ACADEMIA X");
        var balance = await BalanceAsync(me, scene.Account);
        Assert.Contains(await UnlinkedAsync(me), t => t.Id == launch && t.Description == "ACADEMIA X" && t.Type == TransactionType.Expense);

        Assert.Equal(FixedMonthChange.Done, await LinkAsync(me, gym, launch));
        Assert.Equal(FixedMonthChange.Done, await LinkAsync(me, gym, launch));

        Assert.Equal(FixedMonthChange.TransactionUnavailable, await LinkAsync(me, other, launch));
        Assert.DoesNotContain(await UnlinkedAsync(me), t => t.Id == launch);
        Assert.Equal(balance, await BalanceAsync(me, scene.Account));
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Rn6_an_income_a_transfer_and_a_parcel_cannot_be_linked_to_an_expense()
    {
        await using var me = StoreTestContext.Me();
        await using var scene = await Scene.StartAsync(me);
        var gym = await scene.AddAsync("Academia", 9_990);
        var income = await scene.SpendAsync(9_990, "Estorno", TransactionType.Income);
        var card = (await me.Accounts.CreateAsync(me.UserId,
            new NewAccount(StoreTestContext.UniqueName("Cartao"), AccountType.CreditCard, 0, 100_000, 3, 10), default)).Value;
        try
        {
            var parcel = (await me.Transactions.CreateAsync(me.UserId,
                new TransactionData(TransactionType.Expense, 9_990, Paid, "Academia", card, null, scene.Category, 2), default)).Value;

            Assert.Equal(FixedMonthChange.TransactionUnavailable, await LinkAsync(me, gym, income));
            Assert.Equal(FixedMonthChange.TransactionUnavailable, await LinkAsync(me, gym, parcel));
            Assert.Equal(FixedMonthChange.TransactionUnavailable, await LinkAsync(me, gym, Guid.NewGuid()));
            Assert.DoesNotContain(await UnlinkedAsync(me), t => t.Id == parcel);
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, card, default);
        }
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Ca6_deleting_undoing_or_changing_the_type_makes_it_missing_again()
    {
        await using var me = StoreTestContext.Me();
        await using var scene = await Scene.StartAsync(me);
        var gym = await scene.AddAsync("Academia", 9_990);

        await SettleAsync(me, gym, 9_990);
        await me.Transactions.DeleteAsync(me.UserId, (await PaymentAsync(me, gym))!.TransactionId, default);
        Assert.Null(await PaymentAsync(me, gym));

        await SettleAsync(me, gym, 9_990);
        var second = (await PaymentAsync(me, gym))!.TransactionId;
        Assert.Equal(FixedMonthChange.Done, (await me.FixedItems.UndoAsync(me.UserId, gym, March, default)).Value);
        Assert.Null(await PaymentAsync(me, gym));
        Assert.NotNull((await me.Transactions.GetAsync(me.UserId, second, default)).Value);

        Assert.Equal(FixedMonthChange.Done, await LinkAsync(me, gym, second));
        var changed = await me.Transactions.UpdateAsync(me.UserId, second,
            new TransactionData(TransactionType.Income, 9_990, Paid, "Estorno", scene.Account, null, null), default);
        Assert.True(changed.Value);
        Assert.Null(await PaymentAsync(me, gym));
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Ca8_skipping_and_pausing_leave_the_total_and_keep_the_launches()
    {
        await using var me = StoreTestContext.Me();
        await using var scene = await Scene.StartAsync(me);
        var before = (await MonthAsync(me)).ToPayCents;
        var gym = await scene.AddAsync("Academia", 9_990);
        var club = await scene.AddAsync("Clube", 5_000);

        Assert.Equal(FixedMonthChange.Done, (await me.FixedItems.SkipAsync(me.UserId, gym, March, default)).Value);
        Assert.Equal(before + 5_000, (await MonthAsync(me)).ToPayCents);
        // Só naquele mês.
        Assert.Null(Assert.Single((await MonthAsync(me, March.AddMonths(1))).Rows, r => r.Id == gym).Current);
        Assert.True(Assert.Single((await MonthAsync(me, March.AddMonths(1))).Rows, r => r.Id == gym).PreviousIsSettled);

        Assert.True((await me.FixedItems.PauseAsync(me.UserId, club, default)).Value);
        Assert.Equal(before, (await MonthAsync(me)).ToPayCents);
        Assert.Equal(FixedMonthChange.NotDue, await SettleAsync(me, club, 5_000));

        // Voltar em abril: março não vira atraso.
        Assert.True((await me.FixedItems.ResumeAsync(me.UserId, club, March.AddMonths(1), default)).Value);
        Assert.Equal(March.AddMonths(1), (await me.FixedItems.GetAsync(me.UserId, club, default)).Value!.StartsOn);
        Assert.Equal(before, (await MonthAsync(me)).ToPayCents);

        // Retomar o que não está pausado não adia nada.
        await me.FixedItems.ResumeAsync(me.UserId, gym, March.AddMonths(5), default);
        Assert.Equal(March, (await me.FixedItems.GetAsync(me.UserId, gym, default)).Value!.StartsOn);
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Rn10_deleting_the_item_keeps_the_launch_and_deleting_the_account_takes_the_item()
    {
        await using var me = StoreTestContext.Me();
        await using var scene = await Scene.StartAsync(me);
        var gym = await scene.AddAsync("Academia", 9_990);
        var club = await scene.AddAsync("Clube", 5_000);
        await SettleAsync(me, gym, 9_990);
        var launch = (await PaymentAsync(me, gym))!.TransactionId;

        Assert.True((await me.FixedItems.DeleteAsync(me.UserId, gym, default)).Value);
        Assert.NotNull((await me.Transactions.GetAsync(me.UserId, launch, default)).Value);

        Assert.True((await me.Categories.DeleteAsync(me.UserId, scene.Category, default)).Value);
        Assert.Null((await me.FixedItems.GetAsync(me.UserId, club, default)).Value!.CategoryId);

        Assert.Equal(1, (await me.Accounts.GetDeletionImpactAsync(me.UserId, scene.Account, default)).Value!.FixedItemCount);
        Assert.True((await me.Accounts.DeleteAsync(me.UserId, scene.Account, default)).Value);
        Assert.Null((await me.FixedItems.GetAsync(me.UserId, club, default)).Value);
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Another_user_neither_sees_nor_changes_my_item()
    {
        await using var me = StoreTestContext.Me();
        await using var stranger = StoreTestContext.Stranger();
        await using var scene = await Scene.StartAsync(me);
        var gym = await scene.AddAsync("Academia", 9_990);
        var launch = await scene.SpendAsync(9_990, "Academia");
        var data = new FixedItemData("Roubada", 1, 1, scene.Account, null);

        // Com o id do dono no filtro também: a sessão é a do estranho, e a RLS barra.
        foreach (var userId in new[] { stranger.UserId, me.UserId })
        {
            Assert.Empty((await stranger.FixedItems.GetMonthAsync(userId, March, default)).Value.Rows);
            Assert.Empty((await stranger.FixedItems.ListUnlinkedAsync(userId, March, Paid, default)).Value);
            Assert.Null((await stranger.FixedItems.GetAsync(userId, gym, default)).Value);
            Assert.False((await stranger.FixedItems.UpdateAsync(userId, gym, data, default)).Value);
            Assert.False((await stranger.FixedItems.PauseAsync(userId, gym, default)).Value);
            Assert.False((await stranger.FixedItems.DeleteAsync(userId, gym, default)).Value);
            Assert.Equal(FixedMonthChange.NotFound, (await stranger.FixedItems.SettleAsync(userId, gym, March, 1, Paid, default)).Value);
            Assert.Equal(FixedMonthChange.NotFound, (await stranger.FixedItems.LinkAsync(userId, gym, March, launch, default)).Value);
            Assert.Equal(FixedMonthChange.NotFound, (await stranger.FixedItems.SkipAsync(userId, gym, March, default)).Value);
            Assert.Equal(FixedMonthChange.NotFound, (await stranger.FixedItems.UndoAsync(userId, gym, March, default)).Value);
        }

        Assert.False((await stranger.FixedItems.CreateAsync(stranger.UserId, TransactionType.Expense, data, March, default)).IsSuccess);
        Assert.Equal("Academia", (await me.FixedItems.GetAsync(me.UserId, gym, default)).Value!.Name);
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Rn12_the_database_repeats_the_limits()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var account = await sql.ScalarAsync<Guid>("insert into public.accounts (user_id, name, type) values (@u, 'Fixas', 'checking') returning id");
            string Insert(string type = "expense", string cents = "1", string day = "1", string starts = "2003-03-01", string name = "Luz") =>
                $"insert into public.fixed_items (user_id, type, name, amount_cents, due_day, account_id, starts_on) values (@u, '{type}', '{name}', {cents}, {day}, '{account}', '{starts}')";

            foreach (var bad in new[]
                     {
                         Insert(type: "transfer"), Insert(cents: "0"), Insert(cents: "100000000000"), Insert(day: "0"), Insert(day: "32"),
                         Insert(starts: "2003-03-02"), Insert(name: " "), Insert(name: new string('a', 101)),
                         // L55: o limite mede o texto como foi gravado, e não o aparado.
                         Insert(name: "Luz" + new string(' ', 200)),
                     })
            {
                Assert.Equal("23514", await sql.FailsWithAsync(bad));
            }

            var existing = await sql.ScalarAsync<long>("select count(*) from public.fixed_items where user_id = @u");
            Assert.True(await sql.SucceedsAsync(Insert() + $" , {string.Join(", ", Enumerable.Range(0, 99 - (int)existing).Select(_ => $"(@u, 'expense', 'Luz', 1, 1, '{account}', date '2003-03-01')"))}"));
            Assert.Equal("54000", await sql.FailsWithAsync(Insert()));
            // A cota de 24 horas conta pelo created_at: quem pudesse alterar a linha voltaria a contagem a zero.
            Assert.False(await sql.ScalarAsync<bool>("select has_any_column_privilege('authenticated', 'public.fixed_item_months', 'UPDATE')"));
            Assert.False(await sql.ScalarAsync<bool>("select has_table_privilege('anon', 'public.fixed_items', 'SELECT') or has_table_privilege('anon', 'public.fixed_item_months', 'SELECT')"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Ca_seg_the_database_itself_refuses_to_mix_people()
    {
        await using var me = StoreTestContext.Me();
        await using var stranger = StoreTestContext.Stranger();
        await using var scene = await Scene.StartAsync(me);
        var gym = await scene.AddAsync("Academia", 9_990);
        await SettleAsync(me, gym, 9_990);

        // Direto no banco, como a outra pessoa: o mês que marquei e o que não marquei dão o mesmo erro.
        await DbRules.InUserTransactionAsync(async sql =>
        {
            for (var month = 3; month <= 4; month++)
            {
                Assert.Equal("23503", await sql.FailsWithAsync(
                    $"insert into public.fixed_item_months (item_id, user_id, month) values ('{gym}', @u, '2003-0{month}-01')"));
            }

            // A conta fixa e o lançamento têm de ser de quem marca, mesmo sem a RLS.
            Assert.Equal(2, await sql.ScalarAsync<long>("""
                select count(*) from pg_constraint where conrelid = 'public.fixed_item_months'::regclass and contype = 'f'
                  and pg_get_constraintdef(oid) ~ '^FOREIGN KEY \((item_id|transaction_id), user_id\) REFERENCES .*\(id, user_id\)'
                """));
        }, userId: stranger.UserId);
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Rn6_linking_waits_for_a_change_of_type_already_in_progress()
    {
        await using var me = StoreTestContext.Me();
        await using var scene = await Scene.StartAsync(me);
        var gym = await scene.AddAsync("Academia", 9_990);
        var launch = await scene.SpendAsync(9_990, "Academia");

        Task<FixedMonthChange>? linking = null;
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await sql.SucceedsAsync($"update public.transactions set type = 'income' where id = '{launch}'");
            linking = LinkAsync(me, gym, launch);
            // Fica à espera de quem está mudando o tipo, em vez de ligar com o que leu antes.
            await Assert.ThrowsAsync<TimeoutException>(() => linking.WaitAsync(TimeSpan.FromSeconds(1)));
        }, commit: true);

        Assert.Equal(FixedMonthChange.TransactionUnavailable, await linking!);
        Assert.Null(await PaymentAsync(me, gym));
    }

    private static async Task<FixedItemsOfMonth> MonthAsync(StoreTestContext context, DateOnly? month = null)
    {
        var result = await context.FixedItems.GetMonthAsync(context.UserId, month ?? March, default);
        Assert.True(result.IsSuccess, result.Error?.Code);
        return result.Value;
    }

    private static async Task<FixedItemPayment?> PaymentAsync(StoreTestContext me, Guid item) =>
        Assert.Single((await MonthAsync(me)).Rows, r => r.Id == item).Current?.Payment;

    private static async Task<IReadOnlyList<UnlinkedTransaction>> UnlinkedAsync(StoreTestContext me) =>
        (await me.FixedItems.ListUnlinkedAsync(me.UserId, March, March.AddMonths(1), default)).Value;

    private static async Task<long> BalanceAsync(StoreTestContext me, Guid account) =>
        (await me.Accounts.GetAsync(me.UserId, account, default)).Value!.BalanceCents;

    private static async Task<FixedMonthChange> SettleAsync(StoreTestContext me, Guid item, long cents)
    {
        var result = await me.FixedItems.SettleAsync(me.UserId, item, March, cents, Paid, default);
        Assert.True(result.IsSuccess, result.Error?.Code);
        return result.Value;
    }

    private static async Task<FixedMonthChange> LinkAsync(StoreTestContext me, Guid item, Guid transaction)
    {
        var result = await me.FixedItems.LinkAsync(me.UserId, item, March, transaction, default);
        Assert.True(result.IsSuccess, result.Error?.Code);
        return result.Value;
    }

    /// <summary>Uma conta e uma categoria do teste; no fim, excluir a conta leva tudo o que é dela.</summary>
    private sealed class Scene(StoreTestContext me, Guid account, Guid category) : IAsyncDisposable
    {
        public Guid Account => account;

        public Guid Category => category;

        public static async Task<Scene> StartAsync(StoreTestContext me)
        {
            var account = await me.Accounts.CreateAsync(
                me.UserId, new NewAccount(StoreTestContext.UniqueName("Fixas"), AccountType.Checking, 0), default);
            var category = await me.Categories.CreateAsync(
                me.UserId, new NewCategory(StoreTestContext.UniqueName("Esporte"), CategoryType.Expense, "#E8833A", "tag"), default);
            return new Scene(me, account.Value, category.Value);
        }

        public async Task<Guid> AddAsync(string name, long cents, TransactionType type = TransactionType.Expense)
        {
            var data = new FixedItemData(name, cents, 10, account, type == TransactionType.Expense ? category : null);
            var result = await me.FixedItems.CreateAsync(me.UserId, type, data, March, default);
            Assert.True(result.IsSuccess, result.Error?.Code);
            return result.Value;
        }

        public async Task<Guid> SpendAsync(long cents, string description, TransactionType type = TransactionType.Expense) =>
            (await me.Transactions.CreateAsync(me.UserId, new TransactionData(type, cents, Paid, description, account, null, null), default)).Value;

        public async ValueTask DisposeAsync()
        {
            await me.Accounts.DeleteAsync(me.UserId, account, default);
            await me.Categories.DeleteAsync(me.UserId, category, default);
        }
    }
}
