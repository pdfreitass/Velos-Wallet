using Microsoft.EntityFrameworkCore;
using Velos.Application.Accounts;
using Velos.Application.Transactions;
using Velos.Domain.Accounts;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// Spec 021, a parte da API que só o banco real prova: criação idempotente (VW-19), erro de dado
/// que não vira "indisponível" (VW-18) e cota estourada que chega como <c>limit_reached</c> (VW-08).
/// </summary>
public class SecurityHardeningStoreTests
{
    private static readonly DateOnly Day = new(2001, 2, 3);

    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_same_idempotency_key_creates_the_transaction_only_once()
    {
        await using var me = StoreTestContext.Me();
        var account = await NewAccountAsync(me);
        try
        {
            var key = Guid.NewGuid();
            var data = new TransactionData(TransactionType.Expense, 1_234, Day, "Repetido", account, null, null);

            var first = await me.Transactions.CreateOnceAsync(me.UserId, key, data, default);
            var again = await me.Transactions.CreateOnceAsync(me.UserId, key, data, default);

            Assert.Equal(key, first.Value);
            Assert.Equal(key, again.Value);
            Assert.Equal(1, await CountAsync(me, account));
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, account, default);
        }
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_same_key_with_other_content_is_refused_and_not_replayed()
    {
        await using var me = StoreTestContext.Me();
        var account = await NewAccountAsync(me);
        try
        {
            var key = Guid.NewGuid();
            var data = new TransactionData(TransactionType.Expense, 1_234, Day, "Original", account, null, null);

            await me.Transactions.CreateOnceAsync(me.UserId, key, data, default);
            var other = await me.Transactions.CreateOnceAsync(me.UserId, key, data with { AmountCents = 9_999 }, default);

            Assert.Equal("idempotency_mismatch", other.Error!.Code);
            Assert.Equal(1, await CountAsync(me, account));
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, account, default);
        }
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Parallel_repeats_with_the_same_key_still_create_one_transaction()
    {
        var key = Guid.NewGuid();
        await using var setup = StoreTestContext.Me();
        var account = await NewAccountAsync(setup);
        try
        {
            var data = new TransactionData(TransactionType.Expense, 500, Day, "Paralelo", account, null, null);

            // Um contexto por "request": cada um com a sua conexão, como na API.
            var attempts = Enumerable.Range(0, 4).Select(async _ =>
            {
                await using var me = StoreTestContext.Me();
                return await me.Transactions.CreateOnceAsync(me.UserId, key, data, default);
            });
            var results = await Task.WhenAll(attempts);

            Assert.All(results, result => Assert.Equal(key, result.Value));
            Assert.Equal(1, await CountAsync(setup, account));
        }
        finally
        {
            await setup.Accounts.DeleteAsync(setup.UserId, account, default);
        }
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task A_null_byte_in_the_text_is_bad_input_and_not_an_outage()
    {
        await using var me = StoreTestContext.Me();
        var account = await NewAccountAsync(me);
        try
        {
            var result = await me.Transactions.CreateAsync(me.UserId, new TransactionData(
                TransactionType.Expense, 100, Day, "antes\0depois", account, null, null), default);

            Assert.Equal("validation_failed", result.Error!.Code);
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, account, default);
        }
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Hitting_the_account_quota_answers_limit_reached()
    {
        await using var me = StoreTestContext.Me();
        var existing = await me.Session.AsUserAsync(
            (db, ct) => db.Database.SqlQuery<int>($"select count(*)::int as \"Value\" from public.accounts").SingleAsync(ct),
            default);
        var created = new List<Guid>();
        try
        {
            for (var i = existing; i < 50; i++)
            {
                created.Add(await NewAccountAsync(me));
            }

            var over = await me.Accounts.CreateAsync(
                me.UserId, new NewAccount(StoreTestContext.UniqueName("Teste"), AccountType.Checking, 0), default);

            Assert.Equal("limit_reached", over.Error!.Code);
            Assert.Contains("limite de contas", over.Error.Message, StringComparison.Ordinal);
        }
        finally
        {
            foreach (var id in created)
            {
                await me.Accounts.DeleteAsync(me.UserId, id, default);
            }
        }
    }

    private static async Task<Guid> NewAccountAsync(StoreTestContext context)
    {
        var result = await context.Accounts.CreateAsync(
            context.UserId, new NewAccount(StoreTestContext.UniqueName("Teste"), AccountType.Checking, 0), default);
        Assert.True(result.IsSuccess, result.Error?.Code);
        return result.Value;
    }

    private static Task<int> CountAsync(StoreTestContext context, Guid accountId) =>
        context.Session.AsUserAsync(
            (db, ct) => db.Database.SqlQuery<int>(
                $"select count(*)::int as \"Value\" from public.transactions where account_id = {accountId}").SingleAsync(ct),
            default);
}
