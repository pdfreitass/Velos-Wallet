using Velos.Application.Accounts;
using Velos.Application.Categories;
using Velos.Application.Subscriptions;
using Velos.Application.Transactions;
using Velos.Domain.Accounts;
using Velos.Domain.Categories;
using Velos.Domain.Subscriptions;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// <see cref="Persistence.SubscriptionRadarStore"/> contra o banco real (spec 027). Dados de 2004 a
/// fevereiro de 2005, que nenhum outro teste usa; contas apagadas no <c>finally</c> (as transações vão junto).
/// </summary>
public class SubscriptionRadarStoreTests
{
    // "Hoje" é 15/12/2004: a janela vai de 01/07/2004 a 15/12/2004; "ainda cobrada" é desde 01/11/2004.
    private static readonly DateOnly Today = new(2004, 12, 15);
    private static readonly RecurringWindow Window = new(
        RecurringExpenseRules.WindowStart(Today), RecurringExpenseRules.ActiveSince(Today), Today);

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Ca1_to_ca5_only_the_obvious_monthly_charges_are_suggested()
    {
        await using var me = StoreTestContext.Me();
        var card = await AccountAsync(me, AccountType.CreditCard);
        var checking = await AccountAsync(me, AccountType.Checking);
        try
        {
            // CA1: em 4 dos 6 meses, sempre o mesmo valor.
            foreach (var month in new[] { 7, 9, 10, 11 }) await ExpenseAsync(me, card, 2_190, month, 10, "Spotify");
            // Reajuste de 12,5 % passa (RN2); o valor é o da última cobrança (RN3).
            foreach (var month in new[] { 8, 9, 10 }) await ExpenseAsync(me, card, 3_990, month, 5, "Netflix");
            await ExpenseAsync(me, card, 4_490, 12, 5, "Netflix");
            // Maiúscula, minúscula e espaços não separam (RN1); a descrição mostrada é a da última.
            await ExpenseAsync(me, card, 990, 10, 1, "  apple.com/bill ");
            await ExpenseAsync(me, card, 990, 11, 1, "APPLE.COM/BILL");
            await ExpenseAsync(me, card, 990, 12, 1, "Apple.com/Bill");
            // Uma cobrança a mais nos 6 meses é tolerada (RN2).
            foreach (var (month, day) in new[] { (10, 3), (11, 3), (11, 20), (12, 3) }) await ExpenseAsync(me, checking, 5_000, month, day, "Seguro");

            // CA2: várias por mês não entra; valor que varia mais de 25 % também não.
            foreach (var month in new[] { 10, 11, 12 })
                foreach (var day in new[] { 2, 9, 16 }) await ExpenseAsync(me, checking, 20_000 + day * 100, month, day, "Mercado");
            await ExpenseAsync(me, checking, 3_000, 10, 8, "Farmácia");
            await ExpenseAsync(me, checking, 12_000, 11, 8, "Farmácia");
            await ExpenseAsync(me, checking, 5_000, 12, 8, "Farmácia");
            // CA3: parou em setembro (não é deste mês nem do anterior).
            foreach (var month in new[] { 7, 8, 9 }) await ExpenseAsync(me, checking, 9_900, month, 12, "Academia antiga");
            // Só 2 meses não basta.
            foreach (var month in new[] { 11, 12 }) await ExpenseAsync(me, card, 1_000, month, 2, "Duas vezes");
            // CA4: parcela não é assinatura.
            await AddAsync(me, new(TransactionType.Expense, 500_000, new DateOnly(2004, 7, 20), "Notebook", card, null, null, 10));
            // Receita, transferência e despesa sem descrição não entram; nem o que é de antes da janela.
            foreach (var month in new[] { 9, 10, 11, 12 })
            {
                await AddAsync(me, new(TransactionType.Income, 300_000, new DateOnly(2004, month, 5), "Salário", checking, null, null));
                await AddAsync(me, new(TransactionType.Transfer, 10_000, new DateOnly(2004, month, 6), "Reserva", checking, card, null));
                await AddAsync(me, new(TransactionType.Expense, 1_500, new DateOnly(2004, month, 7), null, checking, null, null));
            }
            foreach (var month in new[] { 4, 5, 6 }) await ExpenseAsync(me, checking, 700, month, 1, "Antes da janela");
            await ExpenseAsync(me, checking, 700, 12, 1, "Antes da janela");

            var radar = (await me.Subscriptions.FindRecurringAsync(me.UserId, Window, RecurringExpenseRules.MaxItems, default)).Value;

            // RN7: as de maior valor primeiro.
            Assert.Equal(["Seguro", "Netflix", "Spotify", "Apple.com/Bill"], radar.Items.Select(i => i.Description));
            var spotify = radar.Items.Single(i => i.Description == "Spotify");
            Assert.Equal((2_190L, 26_280L, 4, new DateOnly(2004, 11, 10)), (spotify.AmountCents, spotify.YearlyCents, spotify.Months, spotify.LastDate));
            Assert.Equal(4_490, radar.Items.Single(i => i.Description == "Netflix").AmountCents);
            Assert.Equal(3, radar.Items.Single(i => i.Description == "Seguro").Months);
            Assert.Equal(spotify.AccountName, (await me.Accounts.GetAsync(me.UserId, card, default)).Value!.Name);
            // CA5: os totais batem com as linhas.
            Assert.Equal((5_000L + 4_490 + 2_190 + 990, (5_000L + 4_490 + 2_190 + 990) * 12), (radar.MonthlyTotalCents, radar.YearlyTotalCents));

            // RN7: o limite corta as menores, e o total continua sendo o de todas.
            var two = (await me.Subscriptions.FindRecurringAsync(me.UserId, Window, 2, default)).Value;
            Assert.Equal(["Seguro", "Netflix"], two.Items.Select(i => i.Description));
            Assert.Equal((4, radar.MonthlyTotalCents, radar.YearlyTotalCents), (two.TotalCount, two.MonthlyTotalCents, two.YearlyTotalCents));

            // CA-seg, cruzado: a sessão de outra pessoa com o meu id (só a RLS segura) e a minha sessão com o
            // id de outra (só o filtro do SQL segura). Cada um prova uma das duas barreiras.
            await using var stranger = StoreTestContext.Stranger();
            foreach (var (session, userId) in new[] { (stranger, stranger.UserId), (stranger, me.UserId), (me, stranger.UserId) })
            {
                var theirs = (await session.Subscriptions.FindRecurringAsync(userId, Window, RecurringExpenseRules.MaxItems, default)).Value;
                Assert.Empty(theirs.Items);
                Assert.Equal((0, 0L, 0L), (theirs.TotalCount, theirs.MonthlyTotalCents, theirs.YearlyTotalCents));
            }
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, card, default);
            await me.Accounts.DeleteAsync(me.UserId, checking, default);
        }
    }

    /// <summary>
    /// As bordas da RN1 a RN3, com a janela a atravessar o ano: "hoje" é 10/02/2005, a janela começa em
    /// 01/09/2004 e "ainda cobrada" é desde 01/01/2005.
    /// </summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_limits_of_each_rule_are_exact()
    {
        await using var me = StoreTestContext.Me();
        var today = new DateOnly(2005, 2, 10);
        var window = new RecurringWindow(RecurringExpenseRules.WindowStart(today), RecurringExpenseRules.ActiveSince(today), today);
        var account = await AccountAsync(me, AccountType.Checking);
        var category = (await me.Categories.CreateAsync(
            me.UserId, new NewCategory(StoreTestContext.UniqueName("Radar"), CategoryType.Expense, "#8A6A4F", "film"), default)).Value;
        try
        {
            // RN2, variação: exatamente 25 % entra; um centavo a mais sai.
            await OnAsync("Vinte e cinco", (10_000, "2004-12-05"), (10_000, "2005-01-05"), (12_500, "2005-02-05"));
            await OnAsync("Passou de vinte e cinco", (10_000, "2004-12-05"), (10_000, "2005-01-05"), (12_501, "2005-02-05"));
            // RN2, contagem: uma cobrança a mais entra; duas a mais saem.
            await OnAsync("Uma a mais", (900, "2004-12-06"), (900, "2005-01-06"), (900, "2005-01-20"), (900, "2005-02-06"));
            await OnAsync("Duas a mais", (800, "2004-12-06"), (800, "2004-12-20"), (800, "2005-01-06"), (800, "2005-01-20"), (800, "2005-02-06"));
            // RN2, ainda cobrada: no primeiro dia do mês anterior entra; na véspera sai.
            await OnAsync("Ainda cobrada", (700, "2004-11-01"), (700, "2004-12-01"), (700, "2005-01-01"));
            await OnAsync("Parou na véspera", (600, "2004-10-31"), (600, "2004-11-30"), (600, "2004-12-31"));
            // RN1, janela: o primeiro dia conta; a véspera não (ficam 2 meses). O que é depois de hoje também não.
            await OnAsync("No primeiro dia", (500, "2004-09-01"), (500, "2004-12-01"), (500, "2005-01-02"));
            await OnAsync("Antes do primeiro dia", (400, "2004-08-31"), (400, "2004-12-01"), (400, "2005-01-02"));
            await OnAsync("Só com a de amanhã", (300, "2004-12-11"), (300, "2005-01-11"), (300, "2005-02-11"));
            // RN1: acento, maiúscula e espaço repetido não separam.
            await OnAsync("Café Clube", (200, "2004-12-03"));
            await OnAsync("CAFÉ   CLUBE", (200, "2005-01-03"));
            await OnAsync("café clube", (200, "2005-02-03"));
            // RN3: com duas no mesmo dia, vale a lançada por último.
            await OnAsync("Duas no dia", (100, "2004-12-04"), (100, "2005-01-04"), (110, "2005-02-04"), (105, "2005-02-04"));

            var radar = (await me.Subscriptions.FindRecurringAsync(me.UserId, window, RecurringExpenseRules.MaxItems, default)).Value;

            Assert.Equal(
                [("Vinte e cinco", 12_500L), ("Uma a mais", 900L), ("Ainda cobrada", 700L), ("No primeiro dia", 500L), ("café clube", 200L), ("Duas no dia", 105L)],
                radar.Items.Select(i => (i.Description, i.AmountCents)));
            Assert.All(radar.Items, i => Assert.Equal(3, i.Months));
            Assert.Equal((6, radar.Items.Sum(i => i.AmountCents)), (radar.TotalCount, radar.MonthlyTotalCents));
            var name = (await me.Categories.GetAsync(me.UserId, category, default)).Value!.Name;
            Assert.All(radar.Items, i => Assert.Equal(name, i.CategoryName));
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, account, default);
            await me.Categories.DeleteAsync(me.UserId, category, default);
        }

        async Task OnAsync(string description, params (long Cents, string Date)[] charges)
        {
            foreach (var (cents, date) in charges)
            {
                var day = DateOnly.ParseExact(date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                await AddAsync(me, new(TransactionType.Expense, cents, day, description, account, null, category));
            }
        }
    }

    private static Task ExpenseAsync(StoreTestContext me, Guid account, long cents, int month, int day, string description) =>
        AddAsync(me, new(TransactionType.Expense, cents, new DateOnly(2004, month, day), description, account, null, null));

    private static async Task<Guid> AccountAsync(StoreTestContext me, AccountType type) =>
        (await me.Accounts.CreateAsync(me.UserId, new NewAccount(StoreTestContext.UniqueName("Radar"), type, 0), default)).Value;

    private static async Task AddAsync(StoreTestContext me, TransactionData data) =>
        Assert.True((await me.Transactions.CreateAsync(me.UserId, data, default)).IsSuccess);
}
