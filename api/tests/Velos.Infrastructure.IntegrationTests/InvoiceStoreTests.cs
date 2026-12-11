using Velos.Application.Accounts;
using Velos.Application.Transactions;
using Velos.Domain.Accounts;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// <see cref="Persistence.InvoiceStore"/> contra o banco real (spec 016, T10). Período antigo (2001),
/// contas apagadas no <c>finally</c>.
/// </summary>
public class InvoiceStoreTests
{
    // Fatura que fecha a 27/12/2001: compras de 28/11 a 27/12.
    private static readonly DateOnly Start = new(2001, 11, 28);
    private static readonly DateOnly Closing = new(2001, 12, 27);

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Period_sums_purchases_minus_refunds_and_lists_payments_apart()
    {
        await using var me = StoreTestContext.Me();
        var card = await AccountAsync(me, AccountType.CreditCard);
        var checking = await AccountAsync(me, AccountType.Checking);
        try
        {
            await AddAsync(me, new(TransactionType.Expense, 10_000, Start, "Primeiro dia", card, null, null));
            await AddAsync(me, new(TransactionType.Expense, 20_000, Closing, "Dia do fechamento", card, null, null));
            await AddAsync(me, new(TransactionType.Income, 3_000, Closing.AddDays(-1), "Estorno", card, null, null));
            await AddAsync(me, new(TransactionType.Transfer, 50_000, Closing.AddDays(-2), "Pagamento", checking, card, null));
            // CA4: fora do período (o dia anterior ao início e o dia seguinte ao fechamento).
            await AddAsync(me, new(TransactionType.Expense, 99_000, Start.AddDays(-1), null, card, null, null));
            await AddAsync(me, new(TransactionType.Expense, 99_000, Closing.AddDays(1), null, card, null, null));
            // Outra conta não entra.
            await AddAsync(me, new(TransactionType.Expense, 77_000, Closing, null, checking, null, null));
            // Parcelada: só a parcela do período.
            await AddAsync(me, new(TransactionType.Expense, 65_000, new DateOnly(2001, 12, 10), "Notebook", card, null, null, 2));

            var period = (await me.Invoices.GetPeriodAsync(me.UserId, card, Start, Closing, default)).Value;

            Assert.Equal(10_000 + 20_000 - 3_000 + 32_500, period.TotalCents);
            Assert.Equal(50_000, period.PaymentsCents);
            Assert.Equal(["Dia do fechamento", "Estorno", "Notebook", "Primeiro dia"], period.Items.Select(i => i.Description));
            Assert.Equal((1, 2), (period.Items[2].InstallmentNumber!.Value, period.Items[2].InstallmentCount!.Value));
            Assert.Equal("Pagamento", Assert.Single(period.Payments).Description);
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, card, default);
            await me.Accounts.DeleteAsync(me.UserId, checking, default);
        }
    }

    /// <summary>CA-seg: o cartão de outra pessoa vem vazio, mesmo sabendo o id.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Someone_elses_card_comes_back_empty()
    {
        await using var me = StoreTestContext.Me();
        await using var stranger = StoreTestContext.Stranger();
        var card = await AccountAsync(me, AccountType.CreditCard);
        try
        {
            await AddAsync(me, new(TransactionType.Expense, 10_000, Closing, null, card, null, null));

            var period = (await stranger.Invoices.GetPeriodAsync(stranger.UserId, card, Start, Closing, default)).Value;

            Assert.Equal((0L, 0L), (period.TotalCents, period.PaymentsCents));
            Assert.Empty(period.Items);
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, card, default);
        }
    }

    private static async Task<Guid> AccountAsync(StoreTestContext me, AccountType type) =>
        (await me.Accounts.CreateAsync(me.UserId, new NewAccount(StoreTestContext.UniqueName("Teste"), type, 0), default)).Value;

    private static async Task AddAsync(StoreTestContext me, TransactionData data) =>
        Assert.True((await me.Transactions.CreateAsync(me.UserId, data, default)).IsSuccess);
}
