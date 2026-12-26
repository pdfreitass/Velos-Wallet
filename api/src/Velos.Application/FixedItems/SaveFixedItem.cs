using FluentValidation;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Transactions;
using Velos.Domain.Categories;
using Velos.Domain.FixedItems;
using Velos.Domain.Transactions;

namespace Velos.Application.FixedItems;

/// <summary>Valor sempre positivo; o sentido vem do tipo. O dono é o do JWT.</summary>
/// <param name="StartsOn">"yyyy-MM"; vazio = a RN3 decide. Só ao cadastrar.</param>
public sealed record SaveFixedItemCommand(
    TransactionType? Type, string? Name, long AmountCents, int DueDay, Guid? AccountId, Guid? CategoryId, string? StartsOn)
{
    /// <summary>Chamar só depois de validar.</summary>
    internal FixedItemData ToData() => new(Name!.Trim(), AmountCents, DueDay, AccountId!.Value, CategoryId);
}

/// <summary>RN12 com as MESMAS mensagens do Zod do front (<c>web/src/lib/validations/fixed-items.ts</c>).</summary>
public sealed class FixedItemInputValidator : AbstractValidator<SaveFixedItemCommand>
{
    public FixedItemInputValidator()
    {
        RuleFor(input => input.Type)
            .Must(type => type is TransactionType.Expense or TransactionType.Income).WithMessage("Escolha se é a pagar ou a receber");

        RuleFor(input => input.Name).Cascade(CascadeMode.Stop)
            .Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage("Informe o nome")
            .Must(name => name!.Trim().Length <= FixedItemRules.NameMaxLength)
                .WithMessage($"O nome pode ter no máximo {FixedItemRules.NameMaxLength} caracteres");

        RuleFor(input => input.AmountCents).Cascade(CascadeMode.Stop)
            .GreaterThan(0).WithMessage("Informe um valor maior que zero")
            .LessThanOrEqualTo(TransactionRules.MaxAmountCents).WithMessage("O valor máximo é R$ 999.999.999,99");

        RuleFor(input => input.DueDay)
            .InclusiveBetween(FixedItemRules.MinDueDay, FixedItemRules.MaxDueDay).WithMessage("Escolha um dia de 1 a 31");

        RuleFor(input => input.AccountId).NotNull().WithMessage("Escolha a conta");
    }
}

public sealed class CreateFixedItemHandler(
    IValidator<SaveFixedItemCommand> validator, IUserContext user, IFixedItemStore items, ITransactionStore references, TimeProvider time)
{
    public async Task<Result<Guid>> HandleAsync(SaveFixedItemCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid) return Result.Failure<Guid>(ValidationErrors.From(validation));

        var today = TransactionRules.Today(time);
        if (StartOf(command, today) is not { } startsOn)
        {
            return Result.Failure<Guid>(ValidationErrors.Field(nameof(command.StartsOn), "Escolha este mês ou o próximo"));
        }

        var type = command.Type!.Value;
        if (await FixedItemReferences.CheckAsync(references, user.UserId, type, command, cancellationToken) is { } error)
        {
            return Result.Failure<Guid>(error);
        }

        return await items.CreateAsync(user.UserId, type, command.ToData(), startsOn, cancellationToken);
    }

    /// <summary>RN3: a pessoa pode trocar entre este mês e o próximo.</summary>
    private static DateOnly? StartOf(SaveFixedItemCommand command, DateOnly today)
    {
        if (string.IsNullOrEmpty(command.StartsOn)) return FixedItemRules.DefaultStart(today, command.DueDay);

        var current = FixedItemRules.MonthOf(today);
        foreach (var month in new[] { current, current.AddMonths(1) })
        {
            if (command.StartsOn == MonthKey.Format(month)) return month;
        }

        return null;
    }
}

/// <summary>RN10: vale para o mês atual, se ainda não foi feita, e para os seguintes. O tipo fica o gravado.</summary>
public sealed class UpdateFixedItemHandler(
    IValidator<SaveFixedItemCommand> validator, IUserContext user, IFixedItemStore items, ITransactionStore references)
{
    public async Task<Result<Unit>> HandleAsync(Guid itemId, SaveFixedItemCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var found = await items.GetAsync(user.UserId, itemId, cancellationToken);
        if (!found.IsSuccess) return Result.Failure<Unit>(found.Error!);
        if (found.Value is not { } current) return Result.Failure<Unit>(FixedItemErrors.NotFound);

        var input = command with { Type = current.Type };
        var validation = await validator.ValidateAsync(input, cancellationToken);
        if (!validation.IsValid) return Result.Failure<Unit>(ValidationErrors.From(validation));

        if (await FixedItemReferences.CheckAsync(references, user.UserId, current.Type, input, cancellationToken) is { } error)
        {
            return Result.Failure<Unit>(error);
        }

        return FixedItemErrors.ToResult(await items.UpdateAsync(user.UserId, itemId, input.ToData(), cancellationToken));
    }
}

/// <summary>A conta e a categoria têm de ser da pessoa, e a categoria do tipo certo (CA-seg).</summary>
internal static class FixedItemReferences
{
    public static async Task<AppError?> CheckAsync(
        ITransactionStore references, Guid userId, TransactionType type, SaveFixedItemCommand input, CancellationToken cancellationToken)
    {
        var refs = await references.GetReferencesAsync(userId, input.AccountId!.Value, null, input.CategoryId, cancellationToken);
        if (!refs.IsSuccess) return refs.Error;
        if (!refs.Value.AccountFound) return ValidationErrors.Field("accountId", TransactionErrors.AccountNotFound);

        var expected = type == TransactionType.Income ? CategoryType.Income : CategoryType.Expense;
        return input.CategoryId is null || refs.Value.CategoryType == expected
            ? null
            : ValidationErrors.Field("categoryId", TransactionInputValidator.CategoryMessage(type));
    }
}
