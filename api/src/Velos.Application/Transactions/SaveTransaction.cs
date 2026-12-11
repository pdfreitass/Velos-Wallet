using FluentValidation;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Domain.Transactions;

namespace Velos.Application.Transactions;

/// <summary>Valor sempre positivo; o sentido vem do tipo (RN2). Não há campo de usuário: o dono é o do JWT.</summary>
public sealed record SaveTransactionCommand(
    TransactionType? Type,
    long AmountCents,
    DateOnly? Date,
    string? Description,
    Guid? AccountId,
    Guid? TransferAccountId,
    Guid? CategoryId,
    int? InstallmentCount = null)
{
    internal TransactionInput ToInput() =>
        new(Type, AmountCents, Date, Description, AccountId, TransferAccountId, CategoryId, InstallmentCount);
}

public sealed class CreateTransactionHandler(
    IValidator<TransactionInput> validator, IUserContext user, ITransactionStore transactions)
{
    public Task<Result<Guid>> HandleAsync(SaveTransactionCommand command, CancellationToken cancellationToken) =>
        HandleAsync(command, requestId: null, cancellationToken);

    /// <param name="requestId">
    /// Chave de idempotência do formulário (cabeçalho <c>Idempotency-Key</c>, spec 021): repetir o
    /// envio com a mesma chave não cria um segundo lançamento.
    /// </param>
    public async Task<Result<Guid>> HandleAsync(
        SaveTransactionCommand command, Guid? requestId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var userId = user.UserId;

        var data = await TransactionPreparation.PrepareAsync(validator, transactions, userId, command.ToInput(), cancellationToken);
        if (!data.IsSuccess) return Result.Failure<Guid>(data.Error!);

        return requestId is { } id
            ? await transactions.CreateOnceAsync(userId, id, data.Value, cancellationToken)
            : await transactions.CreateAsync(userId, data.Value, cancellationToken);
    }
}

/// <summary>RN8: muda tudo, mas o tipo só troca entre despesa e receita.</summary>
public sealed class UpdateTransactionHandler(
    IValidator<TransactionInput> validator, IUserContext user, ITransactionStore transactions)
{
    public async Task<Result<Unit>> HandleAsync(Guid transactionId, SaveTransactionCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var userId = user.UserId;

        var found = await transactions.GetAsync(userId, transactionId, cancellationToken);
        if (!found.IsSuccess) return Result.Failure<Unit>(found.Error!);
        if (found.Value is not { } current) return Result.Failure<Unit>(TransactionErrors.NotFound);

        if (command.Type is { } newType && Enum.IsDefined(newType) && !TransactionRules.CanChangeType(current.Type, newType))
        {
            return Result.Failure<Unit>(ValidationErrors.Field("type", TransactionErrors.TypeChangeNotAllowed));
        }

        var data = await TransactionPreparation.PrepareAsync(validator, transactions, userId, command.ToInput(), cancellationToken);
        if (!data.IsSuccess) return Result.Failure<Unit>(data.Error!);

        var updated = await transactions.UpdateAsync(userId, transactionId, data.Value, cancellationToken);
        if (!updated.IsSuccess) return Result.Failure<Unit>(updated.Error!);

        // Sumiu entre a leitura e a gravação (excluída em outra aba).
        return updated.Value ? Result.Ok() : Result.Failure<Unit>(TransactionErrors.NotFound);
    }
}
