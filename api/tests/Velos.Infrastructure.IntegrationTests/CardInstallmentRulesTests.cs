using Npgsql;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// Regras que o BANCO garante para cartão e parcelas (migration 0015, spec 016), contra o banco
/// real, como a conta de teste. Tudo numa transação desfeita no fim.
/// </summary>
public class CardInstallmentRulesTests
{
    private const string Card = "insert into public.accounts (user_id, name, type, credit_limit_cents, closing_day, due_day) values (@u, 'Cartão', 'credit_card'";

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Card_fields_are_optional_and_the_two_days_go_together()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            Assert.True(await sql.SucceedsAsync($"{Card}, 250000, 27, 7)"));
            Assert.True(await sql.SucceedsAsync($"{Card}, null, null, null)"));
            Assert.True(await sql.SucceedsAsync($"{Card}, 250000, null, null)"));
            Assert.True(await sql.SucceedsAsync($"{Card}, null, 31, 31)"));

            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync($"{Card}, null, 27, null)"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync($"{Card}, null, null, 7)"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync($"{Card}, null, 0, 7)"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync($"{Card}, null, 27, 32)"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync($"{Card}, 0, null, null)"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync($"{Card}, 100000000000, null, null)"));
        });
    }

    /// <summary>Spec 026, RN1 e RN5 (migration 0029): os dias antes do vencimento, de 1 a 25, nunca com o dia do fechamento.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Spec_026_days_before_due_replace_the_closing_day_from_1_to_25()
    {
        const string BeforeDue = "insert into public.accounts (user_id, name, type, closing_day, closing_days_before_due, due_day) values (@u, 'Cresol', 'credit_card'";
        await DbRules.InUserTransactionAsync(async sql =>
        {
            Assert.True(await sql.SucceedsAsync($"{BeforeDue}, null, 11, 7)"));
            Assert.True(await sql.SucceedsAsync($"{BeforeDue}, null, 1, 31)"));
            Assert.True(await sql.SucceedsAsync($"{BeforeDue}, null, 25, 1)"));
            Assert.True(await sql.SucceedsAsync($"{BeforeDue}, 27, null, 7)"));
            Assert.True(await sql.SucceedsAsync($"{BeforeDue}, null, null, null)"));

            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync($"{BeforeDue}, 27, 11, 7)"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync($"{BeforeDue}, null, 11, null)"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync($"{BeforeDue}, null, 0, 7)"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync($"{BeforeDue}, null, 26, 7)"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync(
                "insert into public.accounts (user_id, name, type, closing_days_before_due) values (@u, 'Poupança', 'savings', 11)"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Card_fields_only_exist_on_credit_cards()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync(
                "insert into public.accounts (user_id, name, type, credit_limit_cents) values (@u, 'Corrente', 'checking', 100000)"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync(
                "insert into public.accounts (user_id, name, type, closing_day, due_day) values (@u, 'Poupança', 'savings', 27, 7)"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Installments_are_expenses_from_2_to_24_with_the_number_inside_the_count()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            var (accountId, expenseCategory, incomeCategory) = await SetupAsync(sql);
            string Row(string type, Guid category, string group, string number, string count) =>
                $"insert into public.transactions (user_id, account_id, category_id, type, amount_cents, date, installment_group_id, installment_number, installment_count) " +
                $"values (@u, '{accountId}', '{category}', '{type}', 32500, current_date, {group}, {number}, {count})";

            var group = $"'{Guid.NewGuid()}'";
            Assert.True(await sql.SucceedsAsync(Row("expense", expenseCategory, group, "1", "2")));
            Assert.True(await sql.SucceedsAsync(Row("expense", expenseCategory, group, "2", "2")));
            Assert.True(await sql.SucceedsAsync(Row("expense", expenseCategory, $"'{Guid.NewGuid()}'", "24", "24")));
            Assert.True(await sql.SucceedsAsync(Row("expense", expenseCategory, "null", "null", "null")));

            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync(Row("income", incomeCategory, $"'{Guid.NewGuid()}'", "1", "2")));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync(Row("expense", expenseCategory, $"'{Guid.NewGuid()}'", "1", "1")));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync(Row("expense", expenseCategory, $"'{Guid.NewGuid()}'", "1", "25")));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync(Row("expense", expenseCategory, $"'{Guid.NewGuid()}'", "3", "2")));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync(Row("expense", expenseCategory, $"'{Guid.NewGuid()}'", "0", "2")));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync(Row("expense", expenseCategory, $"'{Guid.NewGuid()}'", "null", "2")));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync(Row("expense", expenseCategory, "null", "1", "2")));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync(Row("expense", expenseCategory, $"'{Guid.NewGuid()}'", "1", "null")));
            Assert.Equal(PostgresErrorCodes.CheckViolation, await sql.FailsWithAsync(Row("expense", expenseCategory, $"'{Guid.NewGuid()}'", "null", "null")));

            // A mesma parcela não entra duas vezes na mesma compra.
            Assert.Equal(PostgresErrorCodes.UniqueViolation, await sql.FailsWithAsync(Row("expense", expenseCategory, group, "2", "2")));
        });
    }

    private static async Task<(Guid Account, Guid Expense, Guid Income)> SetupAsync(DbRules.Sql sql)
    {
        var account = await sql.ScalarAsync<Guid>($"{Card}, 250000, 27, 7) returning id");
        var expense = await sql.ScalarAsync<Guid>("insert into public.categories (user_id, name, type) values (@u, 'Despesa T2 016', 'expense') returning id");
        var income = await sql.ScalarAsync<Guid>("insert into public.categories (user_id, name, type) values (@u, 'Receita T2 016', 'income') returning id");
        return (account, expense, income);
    }
}
