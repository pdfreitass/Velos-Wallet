using FluentValidation;
using Velos.Domain.Accounts;

namespace Velos.Application.Accounts;

/// <summary>
/// O que criar e editar validam em comum. Na criação o tipo é o escolhido; na edição, o da conta
/// salva (o saldo é validado contra ele, RN3). O nome chega já sem os espaços das pontas.
/// </summary>
public sealed record AccountInput(
    string Name,
    AccountType? Type,
    long InitialBalanceCents,
    long? CreditLimitCents = null,
    int? ClosingDay = null,
    int? DueDay = null,
    int? ClosingDaysBeforeDue = null)
{
    /// <summary>
    /// Limite e dias só existem no cartão (spec 016, RN1): em outro tipo, o que vier é descartado em
    /// vez de recusado (o formulário esconde os campos).
    /// </summary>
    public AccountInput WithoutCardFieldsUnlessCard() =>
        Type == AccountType.CreditCard ? this : this with { CreditLimitCents = null, ClosingDay = null, DueDay = null, ClosingDaysBeforeDue = null };
}

/// <summary>
/// RN1–RN3 com as MESMAS mensagens do Zod do front (<c>web/src/lib/validations/accounts.ts</c>).
/// Os limites vêm do <see cref="AccountRules"/>.
/// </summary>
public sealed class AccountInputValidator : AbstractValidator<AccountInput>
{
    public AccountInputValidator()
    {
        RuleFor(input => input.Name).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Informe o nome da conta")
            .MaximumLength(AccountRules.NameMaxLength)
                .WithMessage($"O nome pode ter no máximo {AccountRules.NameMaxLength} caracteres");

        RuleFor(input => input.Type).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Escolha o tipo da conta")
            .IsInEnum().WithMessage("Escolha o tipo da conta");

        RuleFor(input => input.InitialBalanceCents).Cascade(CascadeMode.Stop)
            .InclusiveBetween(-AccountRules.MaxBalanceCents, AccountRules.MaxBalanceCents)
                .WithMessage("O valor máximo é R$ 999.999.999,99")
            .Must((input, cents) => input.Type is not { } type
                                    || !Enum.IsDefined(type)
                                    || AccountRules.IsValidInitialBalance(type, cents))
                .WithMessage(input => input.Type == AccountType.CreditCard
                    ? "No cartão, informe quanto você deve (o valor vira dívida)"
                    : "O saldo inicial não pode ser negativo");

        // Spec 016, RN1.
        RuleFor(input => input.CreditLimitCents)
            .Must(AccountRules.IsValidCreditLimit)
            .WithMessage("O limite vai de R$ 0,01 a R$ 999.999.999,99");

        // Spec 026, RN1: com o vencimento, exatamente um modo de fechar (o dia ou os dias antes).
        RuleFor(input => input.ClosingDay).Cascade(CascadeMode.Stop)
            .NotNull().When(input => input.DueDay is not null && input.ClosingDaysBeforeDue is null)
                .WithMessage("Informe também o fechamento da fatura")
            .InclusiveBetween(AccountRules.MinCardDay, AccountRules.MaxCardDay).WithMessage("Escolha um dia de 1 a 31");

        RuleFor(input => input.ClosingDaysBeforeDue).Cascade(CascadeMode.Stop)
            .Null().When(input => input.ClosingDay is not null).WithMessage("Escolha só um jeito de fechar a fatura")
            .InclusiveBetween(AccountRules.MinDaysBeforeDue, AccountRules.MaxDaysBeforeDue)
                .WithMessage($"Escolha de {AccountRules.MinDaysBeforeDue} a {AccountRules.MaxDaysBeforeDue} dias");

        RuleFor(input => input.DueDay).Cascade(CascadeMode.Stop)
            .NotNull().When(input => input.ClosingDay is not null || input.ClosingDaysBeforeDue is not null)
                .WithMessage("Informe também o dia de vencimento")
            .InclusiveBetween(AccountRules.MinCardDay, AccountRules.MaxCardDay).WithMessage("Escolha um dia de 1 a 31");
    }
}
