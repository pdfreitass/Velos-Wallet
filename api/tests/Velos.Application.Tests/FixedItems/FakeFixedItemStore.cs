using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.FixedItems;
using Velos.Domain.Transactions;

namespace Velos.Application.Tests.FixedItems;

internal sealed class FakeFixedItemStore : IFixedItemStore
{
    public FixedItemsOfMonth Month { get; set; } = new([], 0, 0);

    public List<UnlinkedTransaction> Unlinked { get; } = [];

    public FixedItemDetail? Item { get; set; }

    public FixedMonthChange Change { get; set; } = FixedMonthChange.Done;

    public AppError? Failure { get; set; }

    public List<string> Calls { get; } = [];

    public FixedItemData? Saved { get; private set; }

    public Task<Result<FixedItemsOfMonth>> GetMonthAsync(Guid userId, DateOnly month, CancellationToken cancellationToken) =>
        Reply(userId, $"month:{month:yyyy-MM-dd}", Month);

    public Task<Result<IReadOnlyList<UnlinkedTransaction>>> ListUnlinkedAsync(
        Guid userId, DateOnly from, DateOnly until, CancellationToken cancellationToken) =>
        Reply<IReadOnlyList<UnlinkedTransaction>>(userId, $"unlinked:{from:yyyy-MM-dd}..{until:yyyy-MM-dd}",
            Unlinked.Where(t => t.Date >= from && t.Date <= until).ToList());

    public Task<Result<FixedItemDetail?>> GetAsync(Guid userId, Guid itemId, CancellationToken cancellationToken) =>
        Reply(userId, "get", Item?.Id == itemId ? Item : null);

    public Task<Result<Guid>> CreateAsync(
        Guid userId, TransactionType type, FixedItemData data, DateOnly startsOn, CancellationToken cancellationToken)
    {
        Saved = data;
        return Reply(userId, $"create:{type}|{startsOn:yyyy-MM-dd}", Guid.NewGuid());
    }

    public Task<Result<bool>> UpdateAsync(Guid userId, Guid itemId, FixedItemData data, CancellationToken cancellationToken)
    {
        Saved = data;
        return Reply(userId, "update", Item?.Id == itemId);
    }

    public Task<Result<bool>> PauseAsync(Guid userId, Guid itemId, CancellationToken cancellationToken) =>
        Reply(userId, "pause", Item?.Id == itemId);

    public Task<Result<bool>> ResumeAsync(Guid userId, Guid itemId, DateOnly startsOn, CancellationToken cancellationToken) =>
        Reply(userId, $"resume:{startsOn:yyyy-MM-dd}", Item?.Id == itemId);

    public Task<Result<bool>> DeleteAsync(Guid userId, Guid itemId, CancellationToken cancellationToken) =>
        Reply(userId, "delete", Item?.Id == itemId);

    public Task<Result<FixedMonthChange>> SettleAsync(
        Guid userId, Guid itemId, DateOnly month, long amountCents, DateOnly paidOn, CancellationToken cancellationToken) =>
        Reply(userId, $"settle:{month:yyyy-MM-dd}|{amountCents}|{paidOn:yyyy-MM-dd}", Change);

    public Task<Result<FixedMonthChange>> LinkAsync(
        Guid userId, Guid itemId, DateOnly month, Guid transactionId, CancellationToken cancellationToken) =>
        Reply(userId, $"link:{month:yyyy-MM-dd}|{transactionId}", Change);

    public Task<Result<FixedMonthChange>> SkipAsync(Guid userId, Guid itemId, DateOnly month, CancellationToken cancellationToken) =>
        Reply(userId, $"skip:{month:yyyy-MM-dd}", Change);

    public Task<Result<FixedMonthChange>> UndoAsync(Guid userId, Guid itemId, DateOnly month, CancellationToken cancellationToken) =>
        Reply(userId, $"undo:{month:yyyy-MM-dd}", Change);

    private Task<Result<T>> Reply<T>(Guid userId, string call, T value)
    {
        Assert.Equal(FakeUserContext.DefaultUserId, userId);
        Calls.Add(call);
        return Task.FromResult(Failure is null ? Result.Success(value) : Result.Failure<T>(Failure));
    }
}
