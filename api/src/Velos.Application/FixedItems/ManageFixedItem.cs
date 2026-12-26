using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Domain.FixedItems;
using Velos.Domain.Transactions;

namespace Velos.Application.FixedItems;

public sealed class GetFixedItemHandler(IUserContext user, IFixedItemStore items)
{
    public async Task<Result<FixedItemDetail>> HandleAsync(Guid itemId, CancellationToken cancellationToken)
    {
        var found = await items.GetAsync(user.UserId, itemId, cancellationToken);
        if (!found.IsSuccess) return Result.Failure<FixedItemDetail>(found.Error!);
        return found.Value is { } item ? Result.Success(item) : Result.Failure<FixedItemDetail>(FixedItemErrors.NotFound);
    }
}

/// <summary>Pausar tira dos próximos meses; voltar recomeça no próximo vencimento, sem criar atraso (RN10).</summary>
public sealed class PauseFixedItemHandler(IUserContext user, IFixedItemStore items, TimeProvider time)
{
    public async Task<Result<Unit>> HandleAsync(Guid itemId, bool paused, CancellationToken cancellationToken)
    {
        if (paused) return FixedItemErrors.ToResult(await items.PauseAsync(user.UserId, itemId, cancellationToken));

        var found = await items.GetAsync(user.UserId, itemId, cancellationToken);
        if (!found.IsSuccess) return Result.Failure<Unit>(found.Error!);
        if (found.Value is not { } item) return Result.Failure<Unit>(FixedItemErrors.NotFound);

        var startsOn = FixedItemRules.DefaultStart(TransactionRules.Today(time), item.DueDay);
        return FixedItemErrors.ToResult(await items.ResumeAsync(user.UserId, itemId, startsOn, cancellationToken));
    }
}

/// <summary>RN10: os lançamentos já feitos ficam.</summary>
public sealed class DeleteFixedItemHandler(IUserContext user, IFixedItemStore items)
{
    public async Task<Result<Unit>> HandleAsync(Guid itemId, CancellationToken cancellationToken) =>
        FixedItemErrors.ToResult(await items.DeleteAsync(user.UserId, itemId, cancellationToken));
}
