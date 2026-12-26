using System.Text.Json;
using Npgsql;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// Para testar as regras que o BANCO garante: abre uma transação como a conta de teste (RLS
/// valendo, papel authenticated) e a DESFAZ no fim, para nenhum teste deixar dado gravado.
/// </summary>
internal static class DbRules
{
    /// <param name="userId">Outra pessoa; sem valor, a conta de teste.</param>
    /// <param name="commit">Só para testes com duas conexões, que limpam os próprios dados.</param>
    public static async Task InUserTransactionAsync(Func<Sql, Task> body, bool commit = false, Guid? userId = null)
    {
        var actor = userId ?? TestDatabase.TestUserId!.Value;
        await using var connection = new NpgsqlConnection(TestDatabase.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var claims = JsonSerializer.Serialize(new Dictionary<string, string> { ["sub"] = actor.ToString(), ["role"] = "authenticated" });
        await using (var setup = new NpgsqlCommand("select set_config('role', 'authenticated', true), set_config('request.jwt.claims', @c, true)", connection, transaction))
        {
            setup.Parameters.AddWithValue("c", claims);
            await setup.ExecuteNonQueryAsync();
        }

        var committed = false;
        try
        {
            await body(new Sql(connection, transaction, actor));
            if (commit)
            {
                await transaction.CommitAsync();
                committed = true;
            }
        }
        finally
        {
            if (!committed) await transaction.RollbackAsync();
        }
    }

    /// <summary>
    /// Outra conexão, no papel do agendador, para os testes com duas ao mesmo tempo. O tempo máximo faz uma
    /// espera por uma linha presa virar falha, em vez de travar os testes.
    /// </summary>
    public static async Task<NpgsqlConnection> OpenSchedulerAsync()
    {
        var connection = new NpgsqlConnection(TestDatabase.ConnectionString);
        await connection.OpenAsync();
        await using var setup = new NpgsqlCommand("set role velos_jobs; set statement_timeout = '5s'", connection);
        await setup.ExecuteNonQueryAsync();
        return connection;
    }

    /// <summary>Cada comando roda num savepoint: um erro esperado não aborta a transação inteira.</summary>
    internal sealed class Sql(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid userId)
    {
        public async Task<bool> SucceedsAsync(string text)
        {
            await ExecuteAsync(text);
            return true;
        }

        public async Task<string> FailsWithAsync(string text)
        {
            await transaction.SaveAsync("caso");
            try
            {
                await ExecuteAsync(text);
            }
            catch (PostgresException error)
            {
                await transaction.RollbackAsync("caso");
                return error.SqlState;
            }

            throw new Xunit.Sdk.XunitException($"Era para falhar, mas passou: {text}");
        }

        public async Task<T> ScalarAsync<T>(string text)
        {
            await using var command = Command(text);
            var value = await command.ExecuteScalarAsync();
            return value is null or DBNull ? default! : (T)value;
        }

        private async Task ExecuteAsync(string text)
        {
            await using var command = Command(text);
            await command.ExecuteNonQueryAsync();
        }

        private NpgsqlCommand Command(string text)
        {
            var command = new NpgsqlCommand(text, connection, transaction);
            command.Parameters.AddWithValue("u", userId);
            return command;
        }
    }
}
