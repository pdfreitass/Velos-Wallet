using Velos.Application.Accounts;
using Velos.Application.Categories;
using Velos.Application.Transactions;
using Velos.Domain.Accounts;
using Velos.Domain.Categories;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// Compras parceladas no <see cref="Persistence.TransactionStore"/>, contra o banco real (spec 016,
/// T7 e T8). Meses antigos (2001) para não misturar com dados de verdade; as contas são apagadas no
/// <c>finally</c> e as transações vão junto.
/// </summary>
public class InstallmentStoreTests
{
    private static readonly DateOnly Purchase = new(2001, 12, 10);

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Parcels_fall_in_their_months_count_as_debt_and_are_edited_and_deleted_together()
    {
        await using var me = StoreTestContext.Me();
        var card = (await me.Accounts.CreateAsync(me.UserId,
            new NewAccount(StoreTestContext.UniqueName("Teste"), AccountType.CreditCard, 0, 250_000, 27, 7), default)).Value;
        var health = (await me.Categories.CreateAsync(me.UserId,
            new NewCategory(StoreTestContext.UniqueName("Saúde"), CategoryType.Expense, "#E5484D", "heart"), default)).Value;
        try
        {
            // CA1: R$ 650 em 2x a 10/12 → 325 em dezembro e 325 em janeiro.
            var id = (await me.Transactions.CreateAsync(me.UserId,
                new TransactionData(TransactionType.Expense, 65_000, Purchase, "Notebook", card, null, health, 2), default)).Value;

            var december = (await me.Transactions.ListMonthAsync(me.UserId, new DateOnly(2001, 12, 1), health, default)).Value;
            var january = (await me.Transactions.ListMonthAsync(me.UserId, new DateOnly(2002, 1, 1), health, default)).Value;
            Assert.Equal((32_500L, Purchase, 1, 2), Single(december));
            Assert.Equal((32_500L, new DateOnly(2002, 1, 10), 2, 2), Single(january));
            Assert.Equal(id, december[0].Id);

            // CA9: o gasto de dezembro conta só a parcela dele.
            Assert.Equal(32_500, (await me.Transactions.GetMonthTotalsAsync(me.UserId, new DateOnly(2001, 12, 1), default)).Value.ExpenseCents);

            // CA5 / RN9: o usado conta as parcelas futuras; disponível = limite − usado.
            var account = (await me.Accounts.GetAsync(me.UserId, card, default)).Value!;
            Assert.Equal((65_000L, 185_000L), (account.UsedCents!.Value, account.AvailableCents!.Value));

            // RN8: abrir qualquer parcela mostra a compra inteira.
            var expected = new TransactionDetail(id, TransactionType.Expense, 65_000, Purchase, "Notebook", card, null, health, 2);
            Assert.Equal(expected, (await me.Transactions.GetAsync(me.UserId, id, default)).Value);
            Assert.Equal(expected with { Id = january[0].Id }, (await me.Transactions.GetAsync(me.UserId, january[0].Id, default)).Value);

            // CA7: editar a 2ª parcela para 3x refaz a compra; a linha editada vira a parcela 1.
            Assert.True((await me.Transactions.UpdateAsync(me.UserId, january[0].Id,
                new TransactionData(TransactionType.Expense, 10_000, Purchase, "Notebook", card, null, health, 3), default)).Value);
            Assert.Equal(
                [(3_334L, Purchase, 1, 3), (3_333L, new DateOnly(2002, 1, 10), 2, 3), (3_333L, new DateOnly(2002, 2, 10), 3, 3)],
                await ParcelsAsync(me, health));
            Assert.Equal(10_000, (await me.Accounts.GetAsync(me.UserId, card, default)).Value!.UsedCents);

            // De volta à vista: fica uma linha só, sem parcela.
            Assert.True((await me.Transactions.UpdateAsync(me.UserId, january[0].Id,
                new TransactionData(TransactionType.Expense, 65_000, Purchase, "Notebook", card, null, health), default)).Value);
            var single = (await me.Transactions.ListMonthAsync(me.UserId, new DateOnly(2001, 12, 1), health, default)).Value;
            Assert.Equal(january[0].Id, Assert.Single(single).Id);
            Assert.Null(single[0].InstallmentCount);
            Assert.Empty((await me.Transactions.ListMonthAsync(me.UserId, new DateOnly(2002, 1, 1), health, default)).Value);

            // CA7: excluir uma parcela exclui a compra inteira.
            var again = (await me.Transactions.CreateAsync(me.UserId,
                new TransactionData(TransactionType.Expense, 65_000, Purchase, null, card, null, health, 2), default)).Value;
            var secondParcel = (await me.Transactions.ListMonthAsync(me.UserId, new DateOnly(2002, 1, 1), health, default)).Value[0].Id;
            Assert.True((await me.Transactions.DeleteAsync(me.UserId, secondParcel, default)).Value);
            Assert.Null((await me.Transactions.GetAsync(me.UserId, again, default)).Value);
            Assert.Equal(65_000, (await me.Accounts.GetAsync(me.UserId, card, default)).Value!.UsedCents);
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, card, default);
            await me.Categories.DeleteAsync(me.UserId, health, default);
        }
    }

    /// <summary>CA-seg: outra pessoa não edita nem exclui parcelas alheias.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Someone_else_cannot_touch_the_parcels()
    {
        await using var me = StoreTestContext.Me();
        await using var stranger = StoreTestContext.Stranger();
        var card = (await me.Accounts.CreateAsync(me.UserId,
            new NewAccount(StoreTestContext.UniqueName("Teste"), AccountType.CreditCard, 0), default)).Value;
        try
        {
            var id = (await me.Transactions.CreateAsync(me.UserId,
                new TransactionData(TransactionType.Expense, 65_000, Purchase, null, card, null, null, 2), default)).Value;

            Assert.Null((await stranger.Transactions.GetAsync(stranger.UserId, id, default)).Value);
            Assert.False((await stranger.Transactions.DeleteAsync(stranger.UserId, id, default)).Value);
            Assert.False((await stranger.Transactions.UpdateAsync(stranger.UserId, id,
                new TransactionData(TransactionType.Expense, 1_000, Purchase, null, card, null, null, 2), default)).Value);
            Assert.Equal(65_000, (await me.Transactions.GetAsync(me.UserId, id, default)).Value!.AmountCents);
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, card, default);
        }
    }

    private static (long, DateOnly, int, int) Single(IReadOnlyList<TransactionListItem> items)
    {
        var item = Assert.Single(items);
        return (item.AmountCents, item.Date, item.InstallmentNumber!.Value, item.InstallmentCount!.Value);
    }

    private static async Task<List<(long, DateOnly, int, int)>> ParcelsAsync(StoreTestContext me, Guid category)
    {
        var parcels = new List<(long, DateOnly, int, int)>();
        foreach (var month in new[] { new DateOnly(2001, 12, 1), new DateOnly(2002, 1, 1), new DateOnly(2002, 2, 1) })
        {
            parcels.AddRange((await me.Transactions.ListMonthAsync(me.UserId, month, category, default)).Value
                .Select(i => (i.AmountCents, i.Date, i.InstallmentNumber!.Value, i.InstallmentCount!.Value)));
        }

        return parcels;
    }
}
