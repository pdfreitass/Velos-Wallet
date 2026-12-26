using Velos.Domain.Accounts;

namespace Velos.Application.Accounts;

/// <summary>
/// Conta como a lista e o formulário mostram. <see cref="BalanceCents"/> vem da view account_balances.
/// Só no cartão (spec 016): limite, dias, <see cref="UsedCents"/> (a dívida, com as parcelas futuras,
/// RN9) e <see cref="AvailableCents"/> (limite − usado; nulo sem limite; pode ser negativo). Com
/// <see cref="ClosingDaysBeforeDue"/>, a fatura fecha N dias antes do vencimento (spec 026).
/// </summary>
public sealed record AccountSummary(
    Guid Id,
    string Name,
    AccountType Type,
    long InitialBalanceCents,
    long BalanceCents,
    long? CreditLimitCents = null,
    int? ClosingDay = null,
    int? DueDay = null,
    long? UsedCents = null,
    long? AvailableCents = null,
    int? ClosingDaysBeforeDue = null);

/// <summary>Dados já validados e normalizados (nome sem espaços nas pontas; saldo com sinal).</summary>
public sealed record NewAccount(
    string Name,
    AccountType Type,
    long InitialBalanceCents,
    long? CreditLimitCents = null,
    int? ClosingDay = null,
    int? DueDay = null,
    int? ClosingDaysBeforeDue = null);

/// <summary>O tipo fica de fora: não muda depois de criada (RN1).</summary>
public sealed record AccountChanges(
    string Name,
    long InitialBalanceCents,
    long? CreditLimitCents = null,
    int? ClosingDay = null,
    int? DueDay = null,
    int? ClosingDaysBeforeDue = null);

/// <summary>RN6: o que vai junto ao excluir a conta. As contas fixas são da spec 030 (RN10).</summary>
public sealed record AccountDeletionImpact(
    int IncomeCount,
    int ExpenseCount,
    int TransferCount,
    IReadOnlyList<AffectedAccount> AffectedAccounts,
    int FixedItemCount = 0);

/// <summary>Outra conta cujo saldo muda porque uma transferência com ela vai sumir.</summary>
public sealed record AffectedAccount(Guid Id, string Name);
