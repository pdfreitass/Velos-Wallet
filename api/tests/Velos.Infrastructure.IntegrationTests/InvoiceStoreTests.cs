using Microsoft.EntityFrameworkCore;
using Velos.Application.Accounts;
using Velos.Application.Cards;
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
    // Fatura que fecha a 27/12/2001: compras de 28/11 a 27/12. Os pagamentos dela são os de depois do
    // fechamento até o fechamento seguinte, 27/01/2002 (spec 025, RN1).
    private static readonly DateOnly Start = new(2001, 11, 28);
    private static readonly DateOnly Closing = new(2001, 12, 27);
    private static readonly DateOnly NextClosing = new(2002, 1, 27);

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Period_sums_purchases_minus_refunds_and_lists_payments_apart()
    {
        await using var me = StoreTestContext.Me();
        var card = await AccountAsync(me, AccountType.CreditCard);
        var checking = await AccountAsync(me, AccountType.Checking);
        var otherCard = await AccountAsync(me, AccountType.CreditCard);
        try
        {
            await AddAsync(me, new(TransactionType.Expense, 10_000, Start, "Primeiro dia", card, null, null));
            await AddAsync(me, new(TransactionType.Expense, 20_000, Closing, "Dia do fechamento", card, null, null));
            await AddAsync(me, new(TransactionType.Income, 3_000, Closing.AddDays(-1), "Estorno", card, null, null));
            // Spec 025, RN1: os pagamentos desta fatura são os do período seguinte, as duas pontas incluídas.
            await AddAsync(me, new(TransactionType.Transfer, 50_000, Closing.AddDays(6), "Pagamento", checking, card, null));
            await AddAsync(me, new(TransactionType.Transfer, 7_000, NextClosing, "No fechamento seguinte", checking, card, null));
            // Não pagam esta fatura: no dia do fechamento (paga a anterior), depois do fechamento
            // seguinte (paga a próxima) e o pagamento de outro cartão.
            await AddAsync(me, new(TransactionType.Transfer, 9_000, Closing, "Paga a anterior", checking, card, null));
            await AddAsync(me, new(TransactionType.Transfer, 8_000, NextClosing.AddDays(1), "Paga a próxima", checking, card, null));
            await AddAsync(me, new(TransactionType.Transfer, 6_000, Closing.AddDays(6), "Outro cartão", checking, otherCard, null));
            // CA4: fora do período (o dia anterior ao início e o dia seguinte ao fechamento).
            await AddAsync(me, new(TransactionType.Expense, 99_000, Start.AddDays(-1), null, card, null, null));
            await AddAsync(me, new(TransactionType.Expense, 99_000, Closing.AddDays(1), null, card, null, null));
            // Outra conta não entra.
            await AddAsync(me, new(TransactionType.Expense, 77_000, Closing, null, checking, null, null));
            // Parcelada: só a parcela do período.
            await AddAsync(me, new(TransactionType.Expense, 65_000, new DateOnly(2001, 12, 10), "Notebook", card, null, null, 2));

            var period = (await me.Invoices.GetPeriodAsync(me.UserId, card, Start, Closing, NextClosing, default)).Value;

            Assert.Equal(10_000 + 20_000 - 3_000 + 32_500, period.TotalCents);
            Assert.Equal(50_000 + 7_000, period.PaymentsCents);
            Assert.Equal(["Dia do fechamento", "Estorno", "Notebook", "Primeiro dia"], period.Items.Select(i => i.Description));
            Assert.Equal((1, 2), (period.Items[2].InstallmentNumber!.Value, period.Items[2].InstallmentCount!.Value));
            Assert.Equal(["No fechamento seguinte", "Pagamento"], period.Payments.Select(p => p.Description));

            // As linhas sem as somas (o caminho da tela sem mês) são as mesmas.
            var lines = (await me.Invoices.GetLinesAsync(me.UserId, card, Start, Closing, NextClosing, default)).Value;
            Assert.Equal(period.Items.Select(i => i.Id), lines.Items.Select(i => i.Id));
            Assert.Equal(period.Payments.Select(p => p.Id), lines.Payments.Select(p => p.Id));
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, card, default);
            await me.Accounts.DeleteAsync(me.UserId, checking, default);
            await me.Accounts.DeleteAsync(me.UserId, otherCard, default);
        }
    }

    /// <summary>
    /// Spec 025, CA1 e RN1: cartão que fecha dia 27 e vence dia 7. O pagamento em 3/12 paga a fatura de
    /// dezembro (fechada em 27/11) e some da de janeiro; o pagamento no próprio dia 27/11 paga a de
    /// novembro, porque a de dezembro só fecha no fim daquele dia.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Ca1_a_payment_pays_the_invoice_that_closed_last_before_it()
    {
        await using var me = StoreTestContext.Me();
        var card = await AccountAsync(me, AccountType.CreditCard);
        var checking = await AccountAsync(me, AccountType.Checking);
        try
        {
            await AddAsync(me, new(TransactionType.Expense, 120_000, new DateOnly(2001, 11, 10), "Compra", card, null, null));
            await AddAsync(me, new(TransactionType.Transfer, 120_000, new DateOnly(2001, 12, 3), "Em 3/12", checking, card, null));
            await AddAsync(me, new(TransactionType.Transfer, 4_000, new DateOnly(2001, 11, 27), "Em 27/11", checking, card, null));

            // Novembro: 28/09–27/10. Dezembro: 28/10–27/11. Janeiro: 28/11–27/12.
            var november = (await me.Invoices.GetPeriodAsync(
                me.UserId, card, new(2001, 9, 28), new(2001, 10, 27), new(2001, 11, 27), default)).Value;
            var december = (await me.Invoices.GetPeriodAsync(
                me.UserId, card, new(2001, 10, 28), new(2001, 11, 27), new(2001, 12, 27), default)).Value;
            var january = (await me.Invoices.GetPeriodAsync(
                me.UserId, card, new(2001, 11, 28), new(2001, 12, 27), new(2002, 1, 27), default)).Value;

            Assert.Equal((0L, 4_000L), (november.TotalCents, november.PaymentsCents));
            Assert.Equal("Em 27/11", Assert.Single(november.Payments).Description);
            Assert.Equal((120_000L, 120_000L), (december.TotalCents, december.PaymentsCents));
            Assert.Equal("Em 3/12", Assert.Single(december.Payments).Description);
            Assert.Equal((0L, 0L), (january.TotalCents, january.PaymentsCents));
            Assert.Empty(january.Payments);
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
        var checking = await AccountAsync(me, AccountType.Checking);
        try
        {
            await AddAsync(me, new(TransactionType.Expense, 10_000, Closing, null, card, null, null));
            await AddAsync(me, new(TransactionType.Transfer, 5_000, Closing.AddDays(1), null, checking, card, null));

            var period = (await stranger.Invoices.GetPeriodAsync(stranger.UserId, card, Start, Closing, NextClosing, default)).Value;

            Assert.Equal((0L, 0L), (period.TotalCents, period.PaymentsCents));
            Assert.Empty(period.Items);
            Assert.Empty(period.Payments);
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, card, default);
            await me.Accounts.DeleteAsync(me.UserId, checking, default);
        }
    }

    /// <summary>
    /// Spec 023, RN7: a soma em lote do bloco do Início é a mesma da tela da fatura, um item por
    /// período na ordem pedida, zero para o período vazio; o cartão de outra pessoa soma zero.
    /// Spec 025, CA5: os pagamentos que a tela mostra numa fatura são os que o Início abate dela
    /// (os do período seguinte).
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Batch_totals_match_the_invoice_screen_and_ignore_other_people()
    {
        await using var me = StoreTestContext.Me();
        await using var stranger = StoreTestContext.Stranger();
        var card = await AccountAsync(me, AccountType.CreditCard);
        var checking = await AccountAsync(me, AccountType.Checking);
        try
        {
            await AddAsync(me, new(TransactionType.Expense, 10_000, Start, "Compra", card, null, null));
            await AddAsync(me, new(TransactionType.Income, 3_000, Closing, "Estorno", card, null, null));
            await AddAsync(me, new(TransactionType.Transfer, 4_000, Closing, "Pagamento", checking, card, null));
            // O período seguinte: só um pagamento, depois do fechamento.
            await AddAsync(me, new(TransactionType.Transfer, 5_000, Closing.AddDays(1), "Pagamento", checking, card, null));
            var next = new InvoicePeriodKey(card, Closing.AddDays(1), new DateOnly(2002, 1, 27));
            var empty = new InvoicePeriodKey(card, new DateOnly(2001, 1, 28), new DateOnly(2001, 2, 27));
            InvoicePeriodKey[] periods = [next, new(card, Start, Closing), empty];

            var totals = (await me.Invoices.GetTotalsAsync(me.UserId, periods, default)).Value;
            var screen = (await me.Invoices.GetPeriodAsync(me.UserId, card, Start, Closing, NextClosing, default)).Value;
            var theirs = (await stranger.Invoices.GetTotalsAsync(stranger.UserId, periods, default)).Value;

            Assert.Equal(
                [(next.PeriodStart, 0L, 5_000L), (Start, 7_000L, 4_000L), (empty.PeriodStart, 0L, 0L)],
                totals.Select(t => (t.PeriodStart, t.TotalCents, t.PaymentsCents)));
            Assert.Equal((screen.TotalCents, screen.PaymentsCents), (totals[1].TotalCents, totals[0].PaymentsCents));
            Assert.All(theirs, t => Assert.Equal((0L, 0L), (t.TotalCents, t.PaymentsCents)));
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, card, default);
            await me.Accounts.DeleteAsync(me.UserId, checking, default);
        }
    }

    /// <summary>
    /// Revisão security da spec 025: os pagamentos têm datas depois das compras e viriam primeiro num teto
    /// comum, escondendo as compras. Cada grupo tem o seu teto; as somas continuam inteiras.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Each_group_has_its_own_cap_so_payments_never_hide_the_purchases()
    {
        await using var me = StoreTestContext.Me();
        var card = await AccountAsync(me, AccountType.CreditCard);
        var checking = await AccountAsync(me, AccountType.Checking);
        try
        {
            await AddAsync(me, new(TransactionType.Expense, 10_000, Start, "Compra", card, null, null));
            var payments = Persistence.InvoiceLinesQuery.MaxPayments + 1;
            await me.Session.AsUserAsync(
                (db, ct) => db.Database.ExecuteSqlAsync($"""
                    insert into public.transactions (user_id, account_id, transfer_account_id, type, amount_cents, date)
                    select {me.UserId}, {checking}, {card}, 'transfer'::public.transaction_type, 100, {Closing.AddDays(1)}
                    from generate_series(1, {payments})
                    """, ct),
                default);

            var period = (await me.Invoices.GetPeriodAsync(me.UserId, card, Start, Closing, NextClosing, default)).Value;

            Assert.Equal("Compra", Assert.Single(period.Items).Description);
            Assert.Equal(Persistence.InvoiceLinesQuery.MaxPayments, period.Payments.Count);
            Assert.Equal((10_000L, payments * 100L), (period.TotalCents, period.PaymentsCents));
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, card, default);
            await me.Accounts.DeleteAsync(me.UserId, checking, default);
        }
    }

    /// <summary>
    /// Spec 025, RN9: o que o cartão devia antes desta fatura = saldo inicial devedor + compras − estornos
    /// de antes do período − pagamentos até o fechamento (que pagaram faturas anteriores).
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Rn9_previous_debt_is_what_the_card_owed_before_the_period()
    {
        await using var me = StoreTestContext.Me();
        await using var stranger = StoreTestContext.Stranger();
        var card = await AccountAsync(me, AccountType.CreditCard, initialBalanceCents: -100_000);
        var checking = await AccountAsync(me, AccountType.Checking);
        try
        {
            Assert.Equal(100_000, await DebtAsync(me, me.UserId));

            await AddAsync(me, new(TransactionType.Expense, 20_000, Start.AddDays(-1), "Antes", card, null, null));
            await AddAsync(me, new(TransactionType.Income, 5_000, Start.AddDays(-2), "Estorno de antes", card, null, null));
            await AddAsync(me, new(TransactionType.Transfer, 30_000, Closing, "Pagou a anterior", checking, card, null));
            // Desta fatura: as compras e os estornos do período e o pagamento depois do fechamento não contam.
            await AddAsync(me, new(TransactionType.Expense, 7_000, Start, "Do período", card, null, null));
            await AddAsync(me, new(TransactionType.Income, 2_000, Closing, "Estorno do período", card, null, null));
            await AddAsync(me, new(TransactionType.Transfer, 9_000, Closing.AddDays(1), "Paga esta", checking, card, null));
            // Dinheiro tirado do cartão: é dívida, mas nunca entra no total da fatura; por isso conta até o fechamento.
            await AddAsync(me, new(TransactionType.Transfer, 4_000, Closing, "Saque no cartão", card, checking, null));
            await AddAsync(me, new(TransactionType.Transfer, 3_000, Closing.AddDays(1), "Saque depois", card, checking, null));

            Assert.Equal(100_000 + 20_000 - 5_000 - 30_000 + 4_000, await DebtAsync(me, me.UserId));

            // CA-seg, cruzado: a minha sessão com o id de outra pessoa (o filtro) e a dela com o meu (a RLS).
            Assert.Equal(0, await DebtAsync(me, stranger.UserId));
            Assert.Equal(0, await DebtAsync(stranger, me.UserId));

            // Pagou mais do que devia: crédito não é dívida negativa.
            await AddAsync(me, new(TransactionType.Transfer, 500_000, Closing, "Adiantou", checking, card, null));
            Assert.Equal(0, await DebtAsync(me, me.UserId));
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, card, default);
            await me.Accounts.DeleteAsync(me.UserId, checking, default);
        }

        async Task<long> DebtAsync(StoreTestContext session, Guid userId) =>
            (await session.Invoices.GetPreviousDebtAsync(userId, card, Start, Closing, default)).Value;
    }

    private static async Task<Guid> AccountAsync(StoreTestContext me, AccountType type, long initialBalanceCents = 0) =>
        (await me.Accounts.CreateAsync(
            me.UserId, new NewAccount(StoreTestContext.UniqueName("Teste"), type, initialBalanceCents), default)).Value;

    private static async Task AddAsync(StoreTestContext me, TransactionData data) =>
        Assert.True((await me.Transactions.CreateAsync(me.UserId, data, default)).IsSuccess);
}
