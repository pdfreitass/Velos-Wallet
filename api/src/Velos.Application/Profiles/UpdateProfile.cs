using FluentValidation;
using Velos.Application.Abstractions;
using Velos.Application.Auth;
using Velos.Application.Common;

namespace Velos.Application.Profiles;

/// <summary>Corrigir o próprio nome (spec 014, LGPD art. 18, III).</summary>
public sealed record UpdateProfileCommand(string? Name);

public sealed class UpdateProfileValidator : AbstractValidator<UpdateProfileCommand>
{
    public UpdateProfileValidator() =>
        // As mesmas regras e mensagens do cadastro (AuthRules.ValidName). O handler já tirou os espaços.
        RuleFor(command => command.Name ?? string.Empty).Cascade(CascadeMode.Stop)
            .ValidName()
            .OverridePropertyName("Name");
}

public sealed class UpdateProfileHandler(IValidator<UpdateProfileCommand> validator, IMyAccountStore store)
{
    public async Task<Result<Unit>> HandleAsync(UpdateProfileCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var input = command with { Name = (command.Name ?? string.Empty).Trim() };

        var validation = await validator.ValidateAsync(input, cancellationToken);
        if (!validation.IsValid)
        {
            return Result.Failure<Unit>(ValidationErrors.From(validation));
        }

        return await store.RenameAsync(input.Name!, cancellationToken);
    }
}
