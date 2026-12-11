using Npgsql;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// Regras que o BANCO garante para contas e categorias (migration 0009, spec 002), contra o banco
/// real, como a conta de teste (RLS valendo). Tudo roda numa transação DESFEITA no final: nenhum
/// teste deixa dado gravado.
/// </summary>
public class AccountCategoryRulesTests
{
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Initial_balance_sign_depends_on_the_account_type()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            Assert.True(await sql.SucceedsAsync("insert into public.accounts (user_id, name, type, initial_balance_cents) values (@u, 'Corrente', 'checking', -35000)"));
            Assert.True(await sql.SucceedsAsync("insert into public.accounts (user_id, name, type, initial_balance_cents) values (@u, 'Cartão', 'credit_card', -64090)"));
            Assert.True(await sql.SucceedsAsync("insert into public.accounts (user_id, name, type, initial_balance_cents) values (@u, 'Cartão zerado', 'credit_card', 0)"));

            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync("insert into public.accounts (user_id, name, type, initial_balance_cents) values (@u, 'Poupança', 'savings', -1)"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync("insert into public.accounts (user_id, name, type, initial_balance_cents) values (@u, 'Dinheiro', 'cash', -1)"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync("insert into public.accounts (user_id, name, type, initial_balance_cents) values (@u, 'Cartão', 'credit_card', 1)"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Names_have_a_maximum_length()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            Assert.True(await sql.SucceedsAsync($"insert into public.accounts (user_id, name, type) values (@u, '{new string('a', 40)}', 'cash')"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync($"insert into public.accounts (user_id, name, type) values (@u, '{new string('a', 41)}', 'cash')"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync($"insert into public.categories (user_id, name, type) values (@u, '{new string('a', 31)}', 'expense')"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Category_name_is_unique_per_type_ignoring_case()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            // "Lazer" de despesa já existe entre as categorias padrão.
            Assert.True(await sql.SucceedsAsync("insert into public.categories (user_id, name, type) values (@u, 'Lazer', 'income')"));
            Assert.Equal(PostgresErrorCodes.UniqueViolation, await sql.FailsWithAsync("insert into public.categories (user_id, name, type) values (@u, 'lazer', 'expense')"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Deleting_a_category_keeps_its_transactions_without_category()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var accountId = await sql.ScalarAsync<Guid>("insert into public.accounts (user_id, name, type) values (@u, 'Conta T11', 'cash') returning id");
            var categoryId = await sql.ScalarAsync<Guid>("insert into public.categories (user_id, name, type) values (@u, 'Categoria T11', 'expense') returning id");
            var transactionId = await sql.ScalarAsync<Guid>(
                $"insert into public.transactions (user_id, account_id, category_id, type, amount_cents, date) values (@u, '{accountId}', '{categoryId}', 'expense', 1000, current_date) returning id");

            // Antes da 0009 este delete falhava (o set null tentava anular também o user_id).
            Assert.True(await sql.SucceedsAsync($"delete from public.categories where id = '{categoryId}'"));

            Assert.Null(await sql.ScalarAsync<Guid?>($"select category_id from public.transactions where id = '{transactionId}'"));
            Assert.Equal(TestDatabase.TestUserId, await sql.ScalarAsync<Guid>($"select user_id from public.transactions where id = '{transactionId}'"));
        });
    }
}
