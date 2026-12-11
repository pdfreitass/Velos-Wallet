using Velos.Application.Accounts;
using Velos.Application.Categories;
using Velos.Application.Statements;
using Velos.Domain.Accounts;
using Velos.Domain.Categories;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// <see cref="Persistence.StatementImportStore"/> contra o banco real (spec 015). Datas de 2001 para não
/// misturar com dados de verdade; a conta é apagada no <c>finally</c> (as transações vão junto).
/// </summary>
public class StatementImportStoreTests
{
    private static readonly DateOnly Day = new(2001, 2, 10);

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Importa_uma_vez_so_sugere_categoria_e_isola_outros_usuarios()
    {
        await using var me = StoreTestContext.Me();
        var account = (await me.Accounts.CreateAsync(
            me.UserId, new NewAccount(StoreTestContext.UniqueName("Import"), AccountType.Checking, 0), default)).Value;
        var food = (await me.Categories.CreateAsync(
            me.UserId, new NewCategory(StoreTestContext.UniqueName("Comida"), CategoryType.Expense, "#E5484D", "utensils"), default)).Value;
        var importId = "csv:" + Guid.NewGuid().ToString("N");
        try
        {
            ImportRow[] rows =
            [
                new(TransactionType.Expense, 4_590, Day, "PADARIA  Centro", food, importId),
                new(TransactionType.Expense, 1_000, Day.AddDays(1), null, food, importId + "b"),
            ];

            // RN7 e RN4: entram as duas; de novo, nenhuma.
            Assert.Equal(2, (await me.Imports.ImportAsync(me.UserId, account, rows, default)).Value);
            Assert.Equal(0, (await me.Imports.ImportAsync(me.UserId, account, rows, default)).Value);

            var found = (await me.Imports.FindImportedAsync(me.UserId, account, [importId, "csv:outro"], default)).Value;
            Assert.Equal([importId], found);

            // RN5: data, valor e tipo das transações da conta no período.
            var existing = (await me.Imports.FindExistingAsync(me.UserId, account, Day, Day, default)).Value;
            Assert.Equal([new ExistingMovement(Day, 4_590, TransactionType.Expense)], existing);

            // RN6: a descrição normalizada lembra a categoria.
            var hints = (await me.Imports.GetCategoryHintsAsync(me.UserId, default)).Value;
            Assert.Equal(food, hints.Suggest(TransactionType.Expense, "padaria centro"));

            var refs = (await me.Imports.GetReferencesAsync(me.UserId, account, [food], default)).Value;
            Assert.True(refs.AccountFound);
            Assert.Equal(CategoryType.Expense, refs.Categories[food]);

            // CA-seg: outro usuário não enxerga a conta nem a categoria.
            await using var stranger = StoreTestContext.Stranger();
            var foreign = (await stranger.Imports.GetReferencesAsync(stranger.UserId, account, [food], default)).Value;
            Assert.False(foreign.AccountFound);
            Assert.Empty(foreign.Categories);
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, account, default);
            await me.Categories.DeleteAsync(me.UserId, food, default);
        }
    }
}
