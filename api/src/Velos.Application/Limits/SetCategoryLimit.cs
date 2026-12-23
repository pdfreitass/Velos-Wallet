using FluentValidation;
using Velos.Application.Abstractions;
using Velos.Application.Categories;
using Velos.Application.Common;
using Velos.Domain.Categories;

namespace Velos.Application.Limits;

public sealed record CategoryLimitInput(long LimitCents);

/// <summary>RN1 com as MESMAS mensagens do Zod do front (<c>web/src/lib/validations/limits.ts</c>).</summary>
public sealed class CategoryLimitInputValidator : AbstractValidator<CategoryLimitInput>
{
    public CategoryLimitInputValidator()
    {
        RuleFor(input => input.LimitCents).Cascade(CascadeMode.Stop)
            .GreaterThan(0).WithMessage("Informe um valor maior que zero")
            .LessThanOrEqualTo(LimitRules.MaxLimitCents).WithMessage("O valor máximo é R$ 999.999.999,99");
    }
}

/// <summary>Define ou muda o limite de uma categoria de despesa (RN1).</summary>
public sealed class SetCategoryLimitHandler(
    IValidator<CategoryLimitInput> validator, IUserContext user, ICategoryStore categories, ICategoryLimitStore limits)
{
    public async Task<Result<Unit>> HandleAsync(Guid categoryId, long limitCents, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(new CategoryLimitInput(limitCents), cancellationToken);
        if (!validation.IsValid) return Result.Failure<Unit>(ValidationErrors.From(validation));

        // O tipo da categoria não muda depois de criada (spec 002, RN8): ler antes de gravar não tem corrida.
        var found = await categories.GetAsync(user.UserId, categoryId, cancellationToken);
        if (!found.IsSuccess) return Result.Failure<Unit>(found.Error!);
        if (found.Value is not { } category) return Result.Failure<Unit>(CategoryErrors.NotFound);
        if (category.Type != CategoryType.Expense)
        {
            return Result.Failure<Unit>(ValidationErrors.Field(
                nameof(CategoryLimitInput.LimitCents), "Só categorias de despesa podem ter limite"));
        }

        var saved = await limits.SetAsync(user.UserId, categoryId, limitCents, cancellationToken);
        if (!saved.IsSuccess) return Result.Failure<Unit>(saved.Error!);
        return saved.Value ? Result.Ok() : Result.Failure<Unit>(CategoryErrors.NotFound);
    }
}

/// <summary>Tira o limite. Repetir não dá erro: a categoria só tem de existir.</summary>
public sealed class RemoveCategoryLimitHandler(IUserContext user, ICategoryLimitStore limits)
{
    public async Task<Result<Unit>> HandleAsync(Guid categoryId, CancellationToken cancellationToken)
    {
        var removed = await limits.SetAsync(user.UserId, categoryId, null, cancellationToken);
        if (!removed.IsSuccess) return Result.Failure<Unit>(removed.Error!);
        return removed.Value ? Result.Ok() : Result.Failure<Unit>(CategoryErrors.NotFound);
    }
}
