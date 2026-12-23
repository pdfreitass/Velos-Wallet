using Velos.Application.Accounts;
using Velos.Application.Categories;
using Velos.Application.Transactions;
using Velos.Domain.Accounts;
using Velos.Domain.Categories;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// Os limites por categoria (spec 029) contra o banco real: o gasto é o do Início (RN2, CA3), a ordem
/// (RN4) e a RLS (CA-seg). Usa março de 2002 para não misturar com outros dados.
/// </summary>
public class CategoryLimitStoreTests
{
    private static readonly DateOnly March = new(2002, 3, 1);

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Ca3_the_spending_is_the_one_of_the_home_page()
    {
        await using var me = StoreTestContext.Me();
        var checking = await AccountAsync(me);
        var market = await CategoryAsync(me, "Mercado");
        try
        {
            await SpendAsync(me, 10_000, new DateOnly(2002, 3, 1), checking, market);
            await SpendAsync(me, 5_000, new DateOnly(2002, 3, 31), checking, market);
            await SpendAsync(me, 99_900, new DateOnly(2002, 2, 28), checking, market);
            await SpendAsync(me, 99_900, new DateOnly(2002, 4, 1), checking, market);
            Assert.True((await me.Limits.SetAsync(me.UserId, market, 50_000, default)).Value);

            var row = Assert.Single(await RowsAsync(me), r => r.CategoryId == market);
            var home = (await me.Dashboard.GetCategorySpendingAsync(me.UserId, March, default)).Value!;

            Assert.Equal(15_000, row.SpentCents);
            Assert.Equal(50_000, row.LimitCents);
            Assert.Equal(row.SpentCents, Assert.Single(home, c => c.CategoryId == market).AmountCents);
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, checking, default);
            await me.Categories.DeleteAsync(me.UserId, market, default);
        }
    }

    /// <summary>RN4: a mais usada primeiro, as sem gasto no fim das com limite, e as sem limite depois.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_most_used_comes_first_and_the_ones_without_limit_last()
    {
        await using var me = StoreTestContext.Me();
        var account = await AccountAsync(me);
        var half = await CategoryAsync(me, "Metade");
        var over = await CategoryAsync(me, "Passou");
        var unused = await CategoryAsync(me, "Parada");
        var free = await CategoryAsync(me, "AAA livre");
        var salary = (await me.Categories.CreateAsync(
            me.UserId, new NewCategory(StoreTestContext.UniqueName("Salario"), CategoryType.Income, "#2ED38C", "wallet"), default)).Value;
        try
        {
            await SpendAsync(me, 50_000, March, account, half);
            await SpendAsync(me, 1_100, March, account, over);
            await SpendAsync(me, 900_000, March, account, free);
            await me.Limits.SetAsync(me.UserId, half, 100_000, default);
            await me.Limits.SetAsync(me.UserId, over, 1_000, default);
            await me.Limits.SetAsync(me.UserId, unused, 1_000, default);

            var ids = (await RowsAsync(me)).Select(r => r.CategoryId).ToList();

            Assert.Equal([over, half, unused, free], ids.Where(id => id == half || id == over || id == unused || id == free));
            Assert.DoesNotContain(salary, ids);
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, account, default);
            foreach (var id in new[] { half, over, unused, free, salary }) await me.Categories.DeleteAsync(me.UserId, id, default);
        }
    }

    /// <summary>CA9: mudar o nome não apaga o limite; tirar o limite, sim.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Ca9_editing_the_category_keeps_the_limit()
    {
        await using var me = StoreTestContext.Me();
        var market = await CategoryAsync(me, "Mercado");
        try
        {
            await me.Limits.SetAsync(me.UserId, market, 50_000, default);
            await me.Categories.UpdateAsync(
                me.UserId, market, new CategoryChanges(StoreTestContext.UniqueName("Feira"), "#4F8DF7", "house"), default);
            Assert.Equal(50_000, Assert.Single(await RowsAsync(me), r => r.CategoryId == market).LimitCents);

            Assert.True((await me.Limits.SetAsync(me.UserId, market, null, default)).Value);
            Assert.Null(Assert.Single(await RowsAsync(me), r => r.CategoryId == market).LimitCents);
        }
        finally
        {
            await me.Categories.DeleteAsync(me.UserId, market, default);
        }
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Another_user_neither_sees_nor_changes_my_limit()
    {
        await using var me = StoreTestContext.Me();
        await using var stranger = StoreTestContext.Stranger();
        var market = await CategoryAsync(me, "Mercado");
        try
        {
            await me.Limits.SetAsync(me.UserId, market, 50_000, default);

            Assert.Empty(await RowsAsync(stranger));
            Assert.False((await stranger.Limits.SetAsync(stranger.UserId, market, 1, default)).Value);
            // Mesmo com o id do dono no filtro, a RLS barra: a sessão é a do estranho.
            Assert.False((await stranger.Limits.SetAsync(me.UserId, market, 1, default)).Value);
            Assert.Equal(50_000, Assert.Single(await RowsAsync(me), r => r.CategoryId == market).LimitCents);
        }
        finally
        {
            await me.Categories.DeleteAsync(me.UserId, market, default);
        }
    }

    private static async Task<IReadOnlyList<Application.Limits.CategoryLimitRow>> RowsAsync(StoreTestContext context)
    {
        var result = await context.Limits.ListAsync(context.UserId, March, default);
        Assert.True(result.IsSuccess, result.Error?.Code);
        return result.Value!;
    }

    private static async Task<Guid> AccountAsync(StoreTestContext me) =>
        (await me.Accounts.CreateAsync(
            me.UserId, new NewAccount(StoreTestContext.UniqueName("Teste"), AccountType.Checking, 0), default)).Value;

    private static async Task<Guid> CategoryAsync(StoreTestContext me, string prefix) =>
        (await me.Categories.CreateAsync(
            me.UserId, new NewCategory(StoreTestContext.UniqueName(prefix), CategoryType.Expense, "#E8833A", "tag"), default)).Value;

    private static async Task SpendAsync(StoreTestContext me, long cents, DateOnly date, Guid account, Guid category)
    {
        var result = await me.Transactions.CreateAsync(
            me.UserId, new TransactionData(TransactionType.Expense, cents, date, null, account, null, category), default);
        Assert.True(result.IsSuccess, result.Error?.Code);
    }
}
