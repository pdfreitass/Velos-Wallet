using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Transactions;
using Velos.Domain.Transactions;

namespace Velos.Application.Statements;

/// <param name="ContentBase64">Bytes do arquivo. O arquivo não é guardado nem registado (RN8).</param>
public sealed record PreviewImportCommand(Guid? AccountId, string? ContentBase64, bool PositiveIsExpense);

/// <summary>Spec 015, passo 1: lê o arquivo e monta a revisão. Não grava nada.</summary>
public sealed class PreviewImportHandler(IUserContext user, IStatementImportStore store, TimeProvider time)
{
    public async Task<Result<ImportPreview>> HandleAsync(PreviewImportCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var userId = user.UserId;

        if (command.AccountId is not { } accountId)
        {
            return Result.Failure<ImportPreview>(ValidationErrors.Field("accountId", "Escolha a conta"));
        }

        var bytes = Decode(command.ContentBase64);
        if (!bytes.IsSuccess) return Result.Failure<ImportPreview>(bytes.Error!);

        var read = StatementReader.Read(bytes.Value, command.PositiveIsExpense);
        if (!read.IsSuccess) return Result.Failure<ImportPreview>(read.Error!);
        var lines = read.Value.Lines;

        var refs = await store.GetReferencesAsync(userId, accountId, [], cancellationToken);
        if (!refs.IsSuccess) return Result.Failure<ImportPreview>(refs.Error!);
        if (!refs.Value.AccountFound)
        {
            return Result.Failure<ImportPreview>(ValidationErrors.Field("accountId", TransactionErrors.AccountNotFound));
        }

        var imported = await store.FindImportedAsync(userId, accountId, lines.Select(l => l.ImportId).ToList(), cancellationToken);
        if (!imported.IsSuccess) return Result.Failure<ImportPreview>(imported.Error!);

        var existing = await store.FindExistingAsync(
            userId, accountId, lines.Min(l => l.Date), lines.Max(l => l.Date), cancellationToken);
        if (!existing.IsSuccess) return Result.Failure<ImportPreview>(existing.Error!);

        var hints = await store.GetCategoryHintsAsync(userId, cancellationToken);
        if (!hints.IsSuccess) return Result.Failure<ImportPreview>(hints.Error!);

        var today = TransactionRules.Today(time);
        var similar = existing.Value.ToHashSet();
        var preview = lines.Select(line => ToPreviewLine(line, today, imported.Value, similar, hints.Value)).ToList();
        return Result.Success(new ImportPreview(read.Value.Format, preview));
    }

    private static ImportPreviewLine ToPreviewLine(
        StatementLine line, DateOnly today, IReadOnlySet<string> imported, HashSet<ExistingMovement> similar, CategoryHints hints)
    {
        var type = line.AmountCents < 0 ? TransactionType.Expense : TransactionType.Income;
        var amount = Math.Abs(line.AmountCents);
        var description = ImportRules.FitDescription(line.Description);

        var (status, problem) = ImportRules.Problem(line.Date, amount, today) is { } invalid
            ? (ImportLineStatus.Invalid, invalid)
            : imported.Contains(line.ImportId)
                ? (ImportLineStatus.AlreadyImported, null)
                : similar.Contains(new ExistingMovement(line.Date, amount, type))
                    ? (ImportLineStatus.LooksDuplicate, (string?)null)
                    : (ImportLineStatus.New, null);

        return new ImportPreviewLine(
            line.ImportId, line.Date, amount, type, description, BankDescription.Name(description),
            hints.Suggest(type, description), status, problem);
    }

    private static Result<byte[]> Decode(string? base64)
    {
        if (string.IsNullOrWhiteSpace(base64)) return Result.Failure<byte[]>(ImportErrors.UnrecognizedFormat);

        // Base64 tem 4 caracteres para cada 3 bytes: recusar antes de alocar um arquivo enorme.
        if (base64.Length > (StatementReader.MaxBytes + 2) / 3 * 4) return Result.Failure<byte[]>(ImportErrors.TooLarge);

        try
        {
            return Result.Success(Convert.FromBase64String(base64));
        }
        catch (FormatException)
        {
            return Result.Failure<byte[]>(ImportErrors.UnrecognizedFormat);
        }
    }
}
