using Velos.Domain.FixedItems;
using Velos.Domain.Transactions;

namespace Velos.Application.FixedItems;

/// <summary>O que se grava de uma conta fixa. O tipo não muda depois de criada.</summary>
public sealed record FixedItemData(string Name, long AmountCents, int DueDay, Guid AccountId, Guid? CategoryId);

/// <summary>Uma conta fixa no formulário de edição.</summary>
public sealed record FixedItemDetail(
    Guid Id, TransactionType Type, string Name, long AmountCents, int DueDay, Guid AccountId, Guid? CategoryId,
    DateOnly StartsOn, bool IsPaused);

public sealed record FixedItemCategory(string Name, string Color, string Icon);

/// <summary>O lançamento ligado num mês: o valor e a data são os dele, não os do cadastro.</summary>
public sealed record FixedItemPayment(Guid TransactionId, long AmountCents, DateOnly Date);

/// <summary>O que aconteceu num mês. <c>Payment</c> nulo = pulada.</summary>
public sealed record FixedItemRecord(FixedItemPayment? Payment);

/// <summary>Uma conta fixa como o banco a devolve, com o que já aconteceu no mês e no anterior.</summary>
/// <param name="Current"><c>null</c> = ainda falta neste mês.</param>
/// <param name="PreviousIsSettled">O mês anterior já foi feito ou pulado (RN9).</param>
public sealed record FixedItemRow(
    Guid Id, TransactionType Type, string Name, long AmountCents, int DueDay, string AccountName,
    FixedItemCategory? Category, DateOnly StartsOn, bool IsPaused, FixedItemRecord? Current, bool PreviousIsSettled);

/// <summary>Todas as contas fixas e quanto falta no mês, somado no banco (ADR 0006, RN8).</summary>
public sealed record FixedItemsOfMonth(IReadOnlyList<FixedItemRow> Rows, long ToPayCents, long ToReceiveCents);

/// <summary>Um lançamento que ainda não está ligado a nenhuma conta fixa (RN6).</summary>
public sealed record UnlinkedTransaction(
    Guid Id, TransactionType Type, long AmountCents, DateOnly Date, string? Description, string AccountName, string? CategoryName);

/// <param name="IsLikely">Mesmo nome e quase o mesmo valor: a tela pergunta "É este?".</param>
public sealed record FixedItemCandidate(
    Guid TransactionId, long AmountCents, DateOnly Date, string? Description, string AccountName, string? CategoryName, bool IsLikely);

/// <summary>Uma conta fixa num mês (RN4).</summary>
/// <param name="SuggestedDate">A data que o "Paguei" já traz (RN5).</param>
/// <param name="Suggestion">Só para a que falta e tem um lançamento bem parecido.</param>
public sealed record FixedItemInMonth(
    Guid Id, TransactionType Type, string Name, long AmountCents, string AccountName, FixedItemCategory? Category,
    string Month, DateOnly DueDate, FixedItemStatus Status, DateOnly SuggestedDate, FixedItemPayment? Payment,
    FixedItemCandidate? Suggestion);

/// <summary>Uma conta fixa que não vale neste mês: pausada ou que ainda não começou.</summary>
public sealed record InactiveFixedItem(
    Guid Id, TransactionType Type, string Name, long AmountCents, int DueDay, bool IsPaused, string StartsOn);

/// <param name="Month">O mês corrente em Brasília, "yyyy-MM".</param>
/// <param name="Previous">RN9: as do mês passado ainda em aberto. Fora dos totais.</param>
/// <param name="Items">As que faltam, por vencimento; depois as feitas e as puladas.</param>
public sealed record FixedMonth(
    string Month, long ToPayCents, long ToReceiveCents, IReadOnlyList<FixedItemInMonth> Previous,
    IReadOnlyList<FixedItemInMonth> Items, IReadOnlyList<InactiveFixedItem> Inactive);

/// <summary>O que aconteceu ao mexer num mês. O banco decide com a conta fixa presa, para dois toques não valerem dois (RN7).</summary>
public enum FixedMonthChange
{
    Done,
    NotFound,

    /// <summary>O mês já foi feito com outro lançamento, ou pulado.</summary>
    AlreadySettled,

    /// <summary>Pausada, ou ainda não começou nesse mês.</summary>
    NotDue,

    /// <summary>O lançamento não existe, é de outro tipo, é parcela ou já serve a outra conta fixa.</summary>
    TransactionUnavailable,
}
