using Velos.Application.Abstractions;
using Velos.Application.Auth.SignIn;
using Velos.Application.Common;

namespace Velos.Application.Auth;

/// <summary>
/// Reconfere a senha da pessoa da sessão antes de uma ação sensível: encerrar a conta (spec 014) e
/// gerar uma chave de acesso (spec 022). Vai pelo MESMO caminho do login (<see cref="SignInHandler"/>):
/// bloqueio por tentativas, CAPTCHA e falha fechada valem aqui também, então uma sessão roubada não
/// vira um jeito de adivinhar a senha.
/// </summary>
public sealed class PasswordProof(SignInHandler signIn, IUserContext user, IIdentityProvider identity)
{
    public static readonly AppError NoEmail = new(
        "no_email", ErrorKind.Validation, "Esta conta não tem email para conferir a senha.");

    /// <summary>
    /// Sucesso devolve a sessão aberta no GoTrue só para a prova: o chamador decide quando
    /// encerrá-la. Senha errada, ou conta sem senha (só Google), vira <paramref name="wrongPassword"/>.
    /// </summary>
    public async Task<Result<AuthSession>> ConfirmAsync(
        string? password, string? captchaToken, AppError wrongPassword, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(wrongPassword);
        if (user.Email is not { Length: > 0 } email)
        {
            return Result.Failure<AuthSession>(NoEmail);
        }

        var proof = await signIn.HandleAsync(
            new SignInCommand(email, password ?? string.Empty, captchaToken), cancellationToken);
        if (!proof.IsSuccess)
        {
            return Result.Failure<AuthSession>(
                proof.Error!.Code is AuthErrors.InvalidCredentialsCode or "validation_failed" ? wrongPassword : proof.Error);
        }

        // A senha tem de ser da MESMA pessoa da sessão: o email vem do JWT, mas a conferência é barata.
        if (proof.Value.User.Id != user.UserId)
        {
            await identity.SignOutAsync(proof.Value.AccessToken, cancellationToken);
            return Result.Failure<AuthSession>(wrongPassword);
        }

        return proof;
    }
}
