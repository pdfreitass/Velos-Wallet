using System.Text;
using Velos.Application.Accounts;
using Velos.Application.Categories;
using Velos.Application.Statements;
using Velos.Application.Transactions;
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
            Assert.Null(hints.Suggest(TransactionType.Income, "padaria centro"));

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

    /// <summary>CA8, CA9 e CA-seg pela importação de verdade: um mês importado ensina a categoria do seguinte.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Ca8_e_ca9_o_mes_importado_ensina_o_seguinte_e_loja_nova_vem_sem_categoria()
    {
        await using var me = StoreTestContext.Me();
        var user = new FakeUserContext(me.UserId);
        var account = (await me.Accounts.CreateAsync(me.UserId, new NewAccount(StoreTestContext.UniqueName("Import"), AccountType.Checking, 0), default)).Value;
        var categories = new List<Guid>();
        try
        {
            foreach (var name in new[] { "Saúde", "Casa", "Transporte" })
            {
                categories.Add((await me.Categories.CreateAsync(
                    me.UserId, new NewCategory(StoreTestContext.UniqueName(name), CategoryType.Expense, "#E5484D", "utensils"), default)).Value);
            }

            var (health, home, transport) = (categories[0], categories[1], categories[2]);
            var first = await PreviewAsync("2001-10-03;-99,90;COMPRA CARTAO 03/10 14:22 ACADEMIA X1Y", "2001-10-04;-50,00;LOJA V1Y PARC 01/10", "2001-10-30;-15,00;CORRIDA X1Y");
            Guid[] chosen = [health, home, transport];
            await new ConfirmImportHandler(new TransactionInputValidator(TimeProvider.System), user, me.Imports).HandleAsync(
                new(account, [.. first.Lines.Select((l, i) => new ImportLineInput(l.ImportId, l.Date, l.AmountCents, l.Type, l.Description, chosen[i]))]), default);

            var next = await PreviewAsync("2001-11-03;-99,90;COMPRA CARTAO 03/11 09:10 ACADEMIA X1Y", "2001-11-04;-50,00;LOJA V1Y PARC 02/10", "2001-11-06;-30,00;LOJA NUNCA VISTA X1Y");
            Assert.Equal([health, home, null], next.Lines.Select(l => l.SuggestedCategoryId));

            // CA-seg, cruzado: nem a RLS nem o filtro, sozinhos, deixam passar as categorias de outra pessoa.
            await using var stranger = StoreTestContext.Stranger();
            foreach (var (session, userId) in new[] { (me, stranger.UserId), (stranger, me.UserId) })
            {
                Assert.Null((await session.Imports.GetCategoryHintsAsync(userId, default)).Value.Suggest(TransactionType.Expense, "corrida x1y"));
            }
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, account, default);
            foreach (var id in categories) await me.Categories.DeleteAsync(me.UserId, id, default);
        }

        async Task<ImportPreview> PreviewAsync(params string[] rows) =>
            (await new PreviewImportHandler(user, me.Imports, TimeProvider.System).HandleAsync(
                new(account, Convert.ToBase64String(Encoding.UTF8.GetBytes("Data;Valor;Descrição\n" + string.Join('\n', rows))), false), default)).Value;
    }
}
