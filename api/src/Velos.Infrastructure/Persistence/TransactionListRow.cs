using Velos.Application.Transactions;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// Uma linha da lista de transações como o SQL devolve (nomes das colunas = nomes das propriedades).
/// Usada pela lista do mês e pela fatura do cartão (spec 016).
/// </summary>
internal sealed class TransactionListRow
{
    public Guid Id { get; set; }

    public string Type { get; set; } = string.Empty;

    public long AmountCents { get; set; }

    public DateOnly Date { get; set; }

    public string? Description { get; set; }

    public Guid AccountId { get; set; }

    public string AccountName { get; set; } = string.Empty;

    public Guid? TransferAccountId { get; set; }

    public string? TransferAccountName { get; set; }

    public Guid? CategoryId { get; set; }

    public string? CategoryName { get; set; }

    public string? CategoryColor { get; set; }

    public string? CategoryIcon { get; set; }

    public int? InstallmentNumber { get; set; }

    public int? InstallmentCount { get; set; }

    public TransactionListItem ToItem() => new(
        Id,
        PgEnums.ToTransactionType(Type),
        AmountCents,
        Date,
        Description,
        new AccountRef(AccountId, AccountName),
        TransferAccountId is { } target ? new AccountRef(target, TransferAccountName ?? string.Empty) : null,
        CategoryId is { } category
            ? new CategoryRef(category, CategoryName ?? string.Empty, CategoryColor ?? string.Empty, CategoryIcon ?? string.Empty)
            : null,
        InstallmentNumber,
        InstallmentCount);
}
