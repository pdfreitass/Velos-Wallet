using FluentValidation;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Transactions;
using Velos.Domain.Categories;
using Velos.Domain.Transactions;

namespace Velos.Application.Statements;

/// <summary>Um movimento revisto na tela. Valor positivo; o sentido vem do tipo.</summary>
public sealed record ImportLineInput(
    string? ImportId, DateOnly? Date, long AmountCents, TransactionType? Type, string? Description, Guid? CategoryId);

public sealed record ConfirmImportCommand(Guid? AccountId, IReadOnlyList<ImportLineInput>? Lines);

/// <summary>
/// Spec 015, passo 2. Não confia na revisão do front: cada linha passa pelas regras do lançamento
/// manual (RN3), a conta e as categorias são conferidas no banco, e tudo entra de uma vez (RN7).
/// </summary>
public sealed class ConfirmImportHandler(
    IValidator<TransactionInput> validator, IUserContext user, IStatementImportStore store)
{
    public async Task<Result<ImportOutcome>> HandleAsync(ConfirmImportCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var userId = user.UserId;

        if (command.AccountId is not { } accountId) return Fail("accountId", "Escolha a conta");
        var lines = command.Lines ?? [];
        if (lines.Count == 0) return Result.Failure<ImportOutcome>(ImportErrors.NothingSelected);
        if (lines.Count > StatementReader.MaxLines) return Result.Failure<ImportOutcome>(ImportErrors.TooManyLines);

        var rows = new List<ImportRow>(lines.Count);
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < lines.Count; index++)
        {
            var row = await ValidateLineAsync(lines[index], accountId, cancellationToken);
            if (row.Error is { } error) return Fail("lines", $"Movimento {index + 1}: {error}");
            if (!seenIds.Add(row.Row!.ImportId)) return Fail("lines", $"Movimento {index + 1}: repetido no envio");
            rows.Add(row.Row);
        }

        var refs = await store.GetReferencesAsync(
            userId, accountId, rows.Select(r => r.CategoryId).Distinct().ToList(), cancellationToken);
        if (!refs.IsSuccess) return Result.Failure<ImportOutcome>(refs.Error!);
        if (!refs.Value.AccountFound) return Fail("accountId", TransactionErrors.AccountNotFound);

        for (var index = 0; index < rows.Count; index++)
        {
            var expected = rows[index].Type == TransactionType.Income ? CategoryType.Income : CategoryType.Expense;
            if (!refs.Value.Categories.TryGetValue(rows[index].CategoryId, out var actual) || actual != expected)
            {
                return Fail("lines", $"Movimento {index + 1}: {TransactionInputValidator.CategoryMessage(rows[index].Type)}");
            }
        }

        var inserted = await store.ImportAsync(userId, accountId, rows, cancellationToken);
        if (!inserted.IsSuccess) return Result.Failure<ImportOutcome>(inserted.Error!);

        return Result.Success(new ImportOutcome(inserted.Value, rows.Count - inserted.Value));
    }

    private async Task<(ImportRow? Row, string? Error)> ValidateLineAsync(
        ImportLineInput line, Guid accountId, CancellationToken cancellationToken)
    {
        if (line.Type is not (TransactionType.Expense or TransactionType.Income)) return (null, "tipo inválido");

        var importId = line.ImportId?.Trim();
        if (string.IsNullOrEmpty(importId) || importId.Length > ImportRules.MaxImportIdLength)
        {
            return (null, "identificador inválido");
        }

        var description = ImportRules.FitDescription(line.Description);
        var input = new TransactionInput(line.Type, line.AmountCents, line.Date, description, accountId, null, line.CategoryId);
        var validation = await validator.ValidateAsync(input, cancellationToken);
        if (!validation.IsValid) return (null, validation.Errors[0].ErrorMessage);

        return (new ImportRow(line.Type.Value, line.AmountCents, line.Date!.Value, description, line.CategoryId!.Value, importId), null);
    }

    private static Result<ImportOutcome> Fail(string field, string message) =>
        Result.Failure<ImportOutcome>(ValidationErrors.Field(field, message));
}
