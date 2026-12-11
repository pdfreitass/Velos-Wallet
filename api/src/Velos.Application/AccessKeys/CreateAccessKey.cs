using FluentValidation;
using Velos.Application.Abstractions;
using Velos.Application.Auth;
using Velos.Application.Common;
using Velos.Domain.AccessKeys;

namespace Velos.Application.AccessKeys;

/// <param name="Name">Como a pessoa reconhece a chave na lista (RN2).</param>
/// <param name="ExpiresInDays">30, 90 ou 365; vazio = 90 (RN3).</param>
/// <param name="Password">A senha atual (RN8).</param>
/// <param name="CaptchaToken">Com o CAPTCHA ligado, o GoTrue o exige para conferir a senha.</param>
public sealed record CreateAccessKeyCommand(string? Name, int? ExpiresInDays, string? Password, string? CaptchaToken = null);

public sealed class CreateAccessKeyValidator : AbstractValidator<CreateAccessKeyCommand>
{
    public CreateAccessKeyValidator()
    {
        // O handler já tirou os espaços das pontas.
        RuleFor(command => command.Name).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Dê um nome à chave")
            .MaximumLength(AccessKeyRules.NameMaxLength)
            .WithMessage($"Use no máximo {AccessKeyRules.NameMaxLength} caracteres");
        RuleFor(command => command.ExpiresInDays)
            .Must(days => days is { } value && AccessKeyRules.IsAllowedValidity(value))
            .WithMessage("Escolha 30, 90 ou 365 dias");
        RuleFor(command => command.Password)
            .NotEmpty().WithMessage("Informe sua senha");
    }
}

/// <summary>
/// Gerar uma chave de acesso (spec 022). A senha é reconferida antes (RN8); a chave em claro sai só
/// nesta resposta (RN1), e o banco recebe o hash pela função no papel próprio (migration 0025).
/// </summary>
public sealed class CreateAccessKeyHandler(
    IValidator<CreateAccessKeyCommand> validator,
    PasswordProof passwordProof,
    IAccessKeyStore store,
    IIdentityProvider identity,
    TimeProvider time)
{
    public async Task<Result<CreatedAccessKey>> HandleAsync(CreateAccessKeyCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var input = command with
        {
            Name = (command.Name ?? string.Empty).Trim(),
            ExpiresInDays = command.ExpiresInDays ?? AccessKeyRules.DefaultValidityDays,
        };

        var validation = await validator.ValidateAsync(input, cancellationToken);
        if (!validation.IsValid)
        {
            return Result.Failure<CreatedAccessKey>(ValidationErrors.From(validation));
        }

        var proof = await passwordProof.ConfirmAsync(
            input.Password, input.CaptchaToken, AccessKeyErrors.WrongPassword, cancellationToken);
        if (!proof.IsSuccess)
        {
            return Result.Failure<CreatedAccessKey>(proof.Error!);
        }

        try
        {
            var token = AccessKeyFormat.Generate();
            var lastFour = AccessKeyFormat.LastFour(token);
            var expiresAt = time.GetUtcNow().AddDays(input.ExpiresInDays!.Value);
            var created = await store.CreateAsync(
                new NewAccessKey(input.Name!, AccessKeyFormat.Hash(token), lastFour, expiresAt), cancellationToken);

            return created.IsSuccess
                ? Result.Success(new CreatedAccessKey(created.Value, token, input.Name!, lastFour, expiresAt))
                : Result.Failure<CreatedAccessKey>(created.Error!);
        }
        finally
        {
            // A sessão aberta só para conferir a senha nunca fica viva no GoTrue, dê certo ou não.
            // Sem o token da request: uma aba fechada no meio não pode deixá-la para trás.
            await identity.SignOutAsync(proof.Value.AccessToken, CancellationToken.None);
        }
    }
}
