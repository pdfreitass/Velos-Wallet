using Velos.Application.Accounts;
using Velos.Application.Categories;
using Velos.Application.Dashboard;
using Velos.Application.Transactions;
using Velos.Domain.Accounts;
using Velos.Domain.Categories;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// <see cref="Persistence.DashboardStore"/> contra o banco real (spec 005). Precisa da migration 0012
/// (view category_spending). Usa fev/2001 para não misturar com dados de verdade; compara os saldos
/// pela diferença antes/depois, porque a conta de teste pode ter outras contas.
/// </summary>
public class DashboardStoreTests
{
    private static readonly DateOnly Month = new(2001, 2, 1);

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Totals_leave_the_card_out_and_ignore_transfers()
    {
        await using var me = StoreTestContext.Me();
        var before = (await me.Dashboard.GetBalancesAsync(me.UserId, default)).Value;
        var nubank = await NewAccountAsync(me, AccountType.Checking, 250_000);
        var reserva = await NewAccountAsync(me, AccountType.Savings, 1_000_000);
        var card = await NewAccountAsync(me, AccountType.CreditCard, -64_090);
        var food = (await me.Categories.CreateAsync(
            me.UserId, new NewCategory(StoreTestContext.UniqueName("Comida"), CategoryType.Expense, "#E5484D", "utensils"), default)).Value;
        try
        {
            await CreateAsync(me, new TransactionData(TransactionType.Expense, 10_000, Month, null, nubank, null, food));
            await CreateAsync(me, new TransactionData(TransactionType.Expense, 2_500, Month, null, card, null, null));
            await CreateAsync(me, new TransactionData(TransactionType.Income, 300_000, Month, null, nubank, null, null));
            await CreateAsync(me, new TransactionData(TransactionType.Transfer, 50_000, Month, null, nubank, reserva, null));

            var after = (await me.Dashboard.GetBalancesAsync(me.UserId, default)).Value;
            Assert.Equal(2, after.AccountCount - before.AccountCount);
            Assert.Equal(1, after.CreditCardCount - before.CreditCardCount);
            // CA1: saldo sem o cartão (a transferência só move entre contas somadas).
            Assert.Equal(250_000 + 1_000_000 - 10_000 + 300_000, after.TotalBalanceCents - before.TotalBalanceCents);
            Assert.Equal(64_090 + 2_500, after.CreditCardDebtCents - before.CreditCardDebtCents);

            // CA3: transferência fora; resultado calculado no SQL.
            Assert.Equal(new MonthResult(300_000, 12_500, 287_500), (await me.Dashboard.GetMonthResultAsync(me.UserId, Month, default)).Value);

            // CA4: maior primeiro, "Sem categoria" com id nulo.
            var spending = (await me.Dashboard.GetCategorySpendingAsync(me.UserId, Month, default)).Value;
            Assert.Equal([(food as Guid?, 10_000L), (null, 2_500L)], spending.Select(s => (s.CategoryId, s.AmountCents)));
        }
        finally
        {
            foreach (var id in new[] { nubank, reserva, card })
            {
                await me.Accounts.DeleteAsync(me.UserId, id, default);
            }

            await me.Categories.DeleteAsync(me.UserId, food, default);
        }
    }

    /// <summary>
    /// Spec 024 (c), RN4 e RN7: a semana de segunda a domingo, a anterior só pelas despesas, as 3 maiores
    /// categorias e o mês anterior. Março de 2003: 10/03 é segunda.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_week_compares_with_the_week_before_and_ranks_the_top_three()
    {
        await using var me = StoreTestContext.Me();
        await using var stranger = StoreTestContext.Stranger();
        var nubank = await NewAccountAsync(me, AccountType.Checking, 0);
        var reserva = await NewAccountAsync(me, AccountType.Savings, 0);
        var card = await NewAccountAsync(me, AccountType.CreditCard, 0);
        var food = await NewCategoryAsync(me, "Comida");
        var transport = await NewCategoryAsync(me, "Transporte");
        var fun = await NewCategoryAsync(me, "Lazer");
        var home = await NewCategoryAsync(me, "Casa");
        var monday = new DateOnly(2003, 3, 10);
        try
        {
            await CreateAsync(me, new TransactionData(TransactionType.Expense, 10_000, monday, null, nubank, null, food));
            await CreateAsync(me, new TransactionData(TransactionType.Expense, 7_000, monday.AddDays(2), null, nubank, null, fun));
            await CreateAsync(me, new TransactionData(TransactionType.Expense, 5_000, monday.AddDays(6), null, nubank, null, transport));
            await CreateAsync(me, new TransactionData(TransactionType.Expense, 1_000, monday.AddDays(3), null, nubank, null, home));
            await CreateAsync(me, new TransactionData(TransactionType.Expense, 2_500, monday.AddDays(1), null, card, null, null));
            await CreateAsync(me, new TransactionData(TransactionType.Income, 300_000, monday.AddDays(1), null, nubank, null, null));
            await CreateAsync(me, new TransactionData(TransactionType.Transfer, 50_000, monday.AddDays(1), null, nubank, reserva, null));
            await CreateAsync(me, new TransactionData(TransactionType.Expense, 8_000, monday.AddDays(-1), null, nubank, null, food));
            await CreateAsync(me, new TransactionData(TransactionType.Expense, 99_999, monday.AddDays(7), null, nubank, null, food));

            // Transferência fora; o domingo entra; a segunda seguinte não; a anterior só pelas despesas.
            Assert.Equal(
                new WeekTotals(300_000, 25_500, 274_500, HasEntries: true, PreviousExpenseCents: 8_000),
                (await me.Dashboard.GetWeekTotalsAsync(me.UserId, monday, monday.AddDays(6), default)).Value);
            var top = (await me.Dashboard.GetWeekTopCategoriesAsync(me.UserId, monday, monday.AddDays(6), 3, default)).Value;
            Assert.Equal([(food as Guid?, 10_000L), (fun, 7_000L), (transport, 5_000L)], top.Select(c => (c.CategoryId, c.AmountCents)));
            Assert.Equal("Comida", top[0].Name![..6]);

            // A semana atual vai só até hoje: no sábado, os 5 000 de domingo ainda não entram.
            Assert.Equal(
                new WeekTotals(300_000, 20_500, 279_500, HasEntries: true, PreviousExpenseCents: 8_000),
                (await me.Dashboard.GetWeekTotalsAsync(me.UserId, monday, monday.AddDays(5), default)).Value);
            Assert.Equal(
                [(food as Guid?, 10_000L), (fun, 7_000L), (null, 2_500L)],
                (await me.Dashboard.GetWeekTopCategoriesAsync(me.UserId, monday, monday.AddDays(5), 3, default)).Value
                    .Select(c => (c.CategoryId, c.AmountCents)));

            // Semana vazia com a anterior cheia; e semana cheia com a anterior vazia (RN7: sem comparação).
            Assert.Equal(
                new WeekTotals(0, 0, 0, HasEntries: false, PreviousExpenseCents: 99_999),
                (await me.Dashboard.GetWeekTotalsAsync(me.UserId, monday.AddDays(14), monday.AddDays(20), default)).Value);
            Assert.Equal(
                new WeekTotals(0, 8_000, -8_000, HasEntries: true, PreviousExpenseCents: null),
                (await me.Dashboard.GetWeekTotalsAsync(me.UserId, monday.AddDays(-7), monday.AddDays(-1), default)).Value);

            // O mês anterior da comparação: só despesas; sem lançamento, nulo.
            Assert.Equal(25_500 + 8_000 + 99_999, (await me.Dashboard.GetMonthExpenseAsync(me.UserId, new DateOnly(2003, 3, 1), default)).Value);
            Assert.Null((await me.Dashboard.GetMonthExpenseAsync(me.UserId, new DateOnly(2003, 2, 1), default)).Value);

            // CA-seg: outra pessoa, mesmo pedindo o meu id, não vê nada (RLS).
            Assert.Equal(
                new WeekTotals(0, 0, 0, HasEntries: false, PreviousExpenseCents: null),
                (await stranger.Dashboard.GetWeekTotalsAsync(me.UserId, monday, monday.AddDays(6), default)).Value);
            Assert.Empty((await stranger.Dashboard.GetWeekTopCategoriesAsync(me.UserId, monday, monday.AddDays(6), 3, default)).Value);
            Assert.Null((await stranger.Dashboard.GetMonthExpenseAsync(me.UserId, new DateOnly(2003, 3, 1), default)).Value);
        }
        finally
        {
            foreach (var id in new[] { nubank, reserva, card })
            {
                await me.Accounts.DeleteAsync(me.UserId, id, default);
            }

            foreach (var id in new[] { food, transport, fun, home })
            {
                await me.Categories.DeleteAsync(me.UserId, id, default);
            }
        }
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_week_counts_the_installment_of_its_date_and_ranks_no_category_too()
    {
        await using var me = StoreTestContext.Me();
        var card = await NewAccountAsync(me, AccountType.CreditCard, 0);
        var food = await NewCategoryAsync(me, "Comida");
        var monday = new DateOnly(2003, 4, 7);
        try
        {
            // R$ 650 em 2x na segunda, sem categoria: 325 nesta semana e 325 em 07/05 (a semana de 05/05).
            await CreateAsync(me, new TransactionData(TransactionType.Expense, 65_000, monday, null, card, null, null, 2));
            await CreateAsync(me, new TransactionData(TransactionType.Expense, 1_000, monday.AddDays(1), null, card, null, food));

            Assert.Equal(
                new WeekTotals(0, 33_500, -33_500, HasEntries: true, PreviousExpenseCents: null),
                (await me.Dashboard.GetWeekTotalsAsync(me.UserId, monday, monday.AddDays(6), default)).Value);
            var top = (await me.Dashboard.GetWeekTopCategoriesAsync(me.UserId, monday, monday.AddDays(6), 3, default)).Value;
            Assert.Equal([(null as Guid?, 32_500L), (food, 1_000L)], top.Select(c => (c.CategoryId, c.AmountCents)));
            Assert.Null(top[0].Name);

            Assert.Equal(
                new WeekTotals(0, 32_500, -32_500, HasEntries: true, PreviousExpenseCents: null),
                (await me.Dashboard.GetWeekTotalsAsync(me.UserId, new DateOnly(2003, 5, 5), new DateOnly(2003, 5, 11), default)).Value);
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, card, default);
            await me.Categories.DeleteAsync(me.UserId, food, default);
        }
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Another_user_sees_nothing()
    {
        await using var stranger = StoreTestContext.Stranger();

        Assert.Equal(new BalanceTotals(0, 0, 0, 0), (await stranger.Dashboard.GetBalancesAsync(stranger.UserId, default)).Value);
        Assert.Empty((await stranger.Dashboard.GetCategorySpendingAsync(stranger.UserId, Month, default)).Value);
    }

    private static async Task<Guid> NewAccountAsync(StoreTestContext context, AccountType type, long cents) =>
        (await context.Accounts.CreateAsync(context.UserId, new NewAccount(StoreTestContext.UniqueName("Teste"), type, cents), default)).Value;

    private static async Task<Guid> NewCategoryAsync(StoreTestContext context, string name) =>
        (await context.Categories.CreateAsync(
            context.UserId, new NewCategory(StoreTestContext.UniqueName(name), CategoryType.Expense, "#E5484D", "utensils"), default)).Value;

    private static async Task CreateAsync(StoreTestContext context, TransactionData data)
    {
        var result = await context.Transactions.CreateAsync(context.UserId, data, default);
        Assert.True(result.IsSuccess, result.Error?.Code);
    }
}
