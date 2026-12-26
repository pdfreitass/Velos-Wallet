using Velos.Application.FixedItems;

namespace Velos.Infrastructure.Persistence;

/// <summary>As linhas que o banco devolve (FixedItemStore.cs).</summary>
internal sealed partial class FixedItemStore
{
    private sealed class ItemRow
    {
        public Guid Id { get; set; }

        public string Type { get; set; } = "";

        public string Name { get; set; } = "";

        public long AmountCents { get; set; }

        public int DueDay { get; set; }

        public DateOnly StartsOn { get; set; }

        public bool IsPaused { get; set; }

        public string AccountName { get; set; } = "";

        public string? CategoryName { get; set; }

        public string? CategoryColor { get; set; }

        public string? CategoryIcon { get; set; }

        public bool IsSettled { get; set; }

        public bool PreviousIsSettled { get; set; }

        public Guid? TransactionId { get; set; }

        public long? PaidCents { get; set; }

        public DateOnly? PaidOn { get; set; }

        public FixedItemRow ToModel() => new(
            Id, PgEnums.ToTransactionType(Type), Name, AmountCents, DueDay, AccountName,
            CategoryName is null ? null : new FixedItemCategory(CategoryName, CategoryColor!, CategoryIcon!),
            StartsOn, IsPaused,
            !IsSettled ? null
                : new FixedItemRecord(TransactionId is { } id ? new FixedItemPayment(id, PaidCents!.Value, PaidOn!.Value) : null),
            PreviousIsSettled);
    }

    private sealed class TotalsRow
    {
        public long ToPayCents { get; set; }

        public long ToReceiveCents { get; set; }
    }

    private sealed class UnlinkedRow
    {
        public Guid Id { get; set; }

        public string Type { get; set; } = "";

        public long AmountCents { get; set; }

        public DateOnly Date { get; set; }

        public string? Description { get; set; }

        public string AccountName { get; set; } = "";

        public string? CategoryName { get; set; }
    }

    private sealed class DetailRow
    {
        public Guid Id { get; set; }

        public string Type { get; set; } = "";

        public string Name { get; set; } = "";

        public long AmountCents { get; set; }

        public int DueDay { get; set; }

        public Guid AccountId { get; set; }

        public Guid? CategoryId { get; set; }

        public DateOnly StartsOn { get; set; }

        public bool IsPaused { get; set; }
    }
}
