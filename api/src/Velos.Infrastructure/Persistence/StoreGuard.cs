using System.Data.Common;
using Microsoft.Extensions.Logging;
using Npgsql;
using Velos.Application.Common;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// Traduz falhas do banco em <see cref="AppError"/> sem repassar a mensagem do Postgres (CLAUDE.md).
/// Check, FK e not null viram <c>validation_failed</c>: a Application já validou, então chegar aqui
/// é sinal de corrida ou de regra só do banco. Conexão e timeout viram <c>database_unavailable</c>.
/// </summary>
/// <remarks>
/// Spec 021 (achado VW-18): erro de DADO não pode virar 503. Texto com byte nulo (22021), número
/// fora da faixa (22003), texto longo demais (22001) e parâmetro inválido (22023) são entrada ruim:
/// 400. Valor único repetido (23505) é conflito: 409. Cota por pessoa estourada (54000, migration
/// 0023) é <c>limit_reached</c>: 409, com a mensagem do tipo de registro.
/// </remarks>
internal static partial class StoreGuard
{
    private static readonly AppError RefusedByDatabase = new(
        "validation_failed", ErrorKind.Validation, "Revise os campos destacados.");

    private static readonly AppError AlreadyExists = new(
        "conflict", ErrorKind.Conflict, "Este registro já existe.");

    /// <summary>Os códigos de erro de dado do cliente (classe 22 do Postgres) que viram 400.</summary>
    private static readonly HashSet<string> BadInput =
    [
        PostgresErrorCodes.CharacterNotInRepertoire,
        PostgresErrorCodes.NumericValueOutOfRange,
        PostgresErrorCodes.StringDataRightTruncation,
        PostgresErrorCodes.InvalidParameterValue,
        PostgresErrorCodes.UntranslatableCharacter,
        PostgresErrorCodes.DatetimeFieldOverflow,
        PostgresErrorCodes.InvalidDatetimeFormat,
        PostgresErrorCodes.InvalidTextRepresentation,
    ];

    /// <summary>
    /// Mensagem de cada cota da migration 0023. O trigger põe o nome da tabela no HINT do erro,
    /// que nunca vai para o cliente: só escolhe a frase daqui.
    /// </summary>
    private static readonly Dictionary<string, string> QuotaMessages = new(StringComparer.Ordinal)
    {
        ["accounts"] = "Você chegou ao limite de contas. Exclua uma conta que não usa para criar outra.",
        ["categories"] = "Você chegou ao limite de categorias. Exclua uma que não usa para criar outra.",
        ["goals"] = "Você chegou ao limite de metas. Exclua uma meta que não usa para criar outra.",
        ["fixed_items"] = "Você chegou ao limite de contas fixas. Exclua uma que não usa para criar outra.",
        ["fixed_item_months"] = "Você marcou contas fixas demais hoje. Tente de novo amanhã.",
        ["transactions"] = "Você chegou ao limite de lançamentos por dia. Tente de novo amanhã.",
        ["goal_contributions"] = "Você chegou ao limite de aportes por dia. Tente de novo amanhã.",
        // Spec 022, RN9: as duas cotas da create_personal_access_token (migration 0025).
        ["personal_access_tokens"] = "Você já tem 5 chaves ativas. Revogue uma que não usa para gerar outra.",
        ["personal_access_tokens_stored"] = "Você gerou chaves demais nos últimos 30 dias. Tente de novo mais tarde.",
    };

    internal const string LimitReachedCode = "limit_reached";

    internal static AppError LimitReached(string? table) => new(
        LimitReachedCode,
        ErrorKind.Conflict,
        table is not null && QuotaMessages.TryGetValue(table, out var message)
            ? message
            : "Você chegou ao limite deste tipo de registro.");

    public static async Task<Result<T>> RunAsync<T>(
        ILogger logger,
        string operation,
        Func<Task<T>> work,
        Func<PostgresException, AppError?>? translate = null)
    {
        try
        {
            return Result.Success(await work());
        }
        catch (PostgresException exception) when (translate?.Invoke(exception) is { } error)
        {
            return Result.Failure<T>(error);
        }
        catch (PostgresException exception) when (exception.SqlState is PostgresErrorCodes.CheckViolation
                                                      or PostgresErrorCodes.ForeignKeyViolation
                                                      or PostgresErrorCodes.NotNullViolation
                                                  || BadInput.Contains(exception.SqlState))
        {
            LogRefused(logger, operation, exception.SqlState, exception.ConstraintName);
            return Result.Failure<T>(RefusedByDatabase);
        }
        catch (PostgresException exception) when (exception.SqlState is PostgresErrorCodes.UniqueViolation)
        {
            LogRefused(logger, operation, exception.SqlState, exception.ConstraintName);
            return Result.Failure<T>(AlreadyExists);
        }
        catch (PostgresException exception) when (exception.SqlState is PostgresErrorCodes.ProgramLimitExceeded
                                                  && exception.Hint is { } table && QuotaMessages.ContainsKey(table))
        {
            LogQuota(logger, operation, exception.Hint);
            return Result.Failure<T>(LimitReached(exception.Hint));
        }
        catch (PostgresException exception) when (exception.SqlState is PostgresErrorCodes.ProgramLimitExceeded)
        {
            // 54000 sem uma das nossas cotas no HINT (ex.: valor grande demais para um índice) é dado
            // que o banco não aceita, não "limite atingido": dizer "limite" enganaria a pessoa.
            LogRefused(logger, operation, exception.SqlState, exception.ConstraintName);
            return Result.Failure<T>(RefusedByDatabase);
        }
        catch (Exception exception) when (exception is DbException or TimeoutException)
        {
            LogUnavailable(logger, operation, exception);
            return Result.Failure<T>(CommonErrors.DatabaseUnavailable);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Banco recusou {Operation}: {SqlState} em {Constraint}")]
    private static partial void LogRefused(ILogger logger, string operation, string sqlState, string? constraint);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cota por pessoa atingida em {Operation}: {Table}")]
    private static partial void LogQuota(ILogger logger, string operation, string? table);

    [LoggerMessage(Level = LogLevel.Error, Message = "Banco indisponível em {Operation}")]
    private static partial void LogUnavailable(ILogger logger, string operation, Exception exception);
}
