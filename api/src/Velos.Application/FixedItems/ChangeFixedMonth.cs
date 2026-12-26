using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Domain.Transactions;

namespace Velos.Application.FixedItems;

/// <summary>"Paguei", "Já lancei", "Pular este mês" e o desfazer (RN5 a RN7).</summary>
public sealed class ChangeFixedMonthHandler(IUserContext user, IFixedItemStore items, TimeProvider time)
{
    /// <summary>RN5: um lançamento normal, com as mesmas regras de valor e data da spec 004.</summary>
    public async Task<Result<Unit>> SettleAsync(
        Guid itemId, string? month, long amountCents, DateOnly? date, CancellationToken cancellationToken)
    {
        if (FixedMonthKey.Parse(month, time) is not { } start) return Result.Failure<Unit>(FixedMonthKey.Invalid);
        if (InputError(amountCents, date) is { } error) return Result.Failure<Unit>(error);

        return FixedItemErrors.ToResult(
            await items.SettleAsync(user.UserId, itemId, start, amountCents, date!.Value, cancellationToken));
    }

    public async Task<Result<Unit>> LinkAsync(Guid itemId, string? month, Guid transactionId, CancellationToken cancellationToken) =>
        FixedMonthKey.Parse(month, time) is { } start
            ? FixedItemErrors.ToResult(await items.LinkAsync(user.UserId, itemId, start, transactionId, cancellationToken))
            : Result.Failure<Unit>(FixedMonthKey.Invalid);

    public async Task<Result<Unit>> SkipAsync(Guid itemId, string? month, CancellationToken cancellationToken) =>
        FixedMonthKey.Parse(month, time) is { } start
            ? FixedItemErrors.ToResult(await items.SkipAsync(user.UserId, itemId, start, cancellationToken))
            : Result.Failure<Unit>(FixedMonthKey.Invalid);

    public async Task<Result<Unit>> UndoAsync(Guid itemId, string? month, CancellationToken cancellationToken) =>
        FixedMonthKey.Parse(month, time) is { } start
            ? FixedItemErrors.ToResult(await items.UndoAsync(user.UserId, itemId, start, cancellationToken))
            : Result.Failure<Unit>(FixedMonthKey.Invalid);

    /// <summary>As mesmas mensagens do lançamento (TransactionInputValidator).</summary>
    private AppError? InputError(long amountCents, DateOnly? date)
    {
        if (amountCents <= 0) return ValidationErrors.Field(nameof(amountCents), "Informe um valor maior que zero");
        if (!TransactionRules.IsValidAmount(amountCents)) return ValidationErrors.Field(nameof(amountCents), "O valor máximo é R$ 999.999.999,99");
        if (date is not { } day) return ValidationErrors.Field(nameof(date), "Informe a data");
        if (day < TransactionRules.MinDate) return ValidationErrors.Field(nameof(date), "Informe uma data a partir de 2000");
        return TransactionRules.IsValidDate(day, TransactionRules.Today(time))
            ? null
            : ValidationErrors.Field(nameof(date), "A data não pode ser no futuro");
    }
}
