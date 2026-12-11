using Velos.Application.Abstractions;
using Velos.Application.Auth;
using Velos.Application.Auth.SignIn;
using Velos.Application.Common;

namespace Velos.Application.Profiles;

/// <param name="Password">A senha atual: a prova de que é a pessoa (spec 014, RN4).</param>
/// <param name="CaptchaToken">Com o CAPTCHA ligado, o GoTrue o exige para conferir a senha.</param>
public sealed record DeleteMyAccountCommand(string? Password, string? CaptchaToken = null);

/// <summary>
/// Encerrar a própria conta (spec 014, RN3 e RN4; LGPD art. 18, VI). A senha é conferida pelo
/// MESMO caminho do login (<see cref="SignInHandler"/>): bloqueio por tentativas, CAPTCHA e falha
/// fechada valem aqui também, então uma sessão roubada não vira um jeito de adivinhar a senha.
/// </summary>
public sealed class DeleteMyAccountHandler(
    SignInHandler signIn, IUserContext user, IMyAccountStore store, IIdentityProvider identity)
{
    /// <summary>Conta sem senha (entra só com o Google) ou senha errada: a tela explica os dois.</summary>
    public static readonly AppError WrongPassword = new(
        "wrong_password",
        ErrorKind.InvalidCredentials,
        "Senha incorreta. Se você entra só com o Google, crie uma senha em \"Esqueci minha senha\" e volte aqui, ou peça o encerramento pelo email de privacidade.");

    public static readonly AppError NoEmail = new(
        "no_email", ErrorKind.Validation, "Esta conta não tem email para conferir a senha.");

    public async Task<Result<Unit>> HandleAsync(DeleteMyAccountCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (user.Email is not { Length: > 0 } email)
        {
            return Result.Failure<Unit>(NoEmail);
        }

        var proof = await signIn.HandleAsync(
            new SignInCommand(email, command.Password ?? string.Empty, command.CaptchaToken), cancellationToken);
        if (!proof.IsSuccess)
        {
            return Result.Failure<Unit>(
                proof.Error!.Code is AuthErrors.InvalidCredentialsCode or "validation_failed" ? WrongPassword : proof.Error);
        }

        // A senha tem de ser da MESMA pessoa da sessão: o email vem do JWT, mas a conferência é barata.
        if (proof.Value.User.Id != user.UserId)
        {
            await identity.SignOutAsync(proof.Value.AccessToken, cancellationToken);
            return Result.Failure<Unit>(WrongPassword);
        }

        var deleted = await store.DeleteAsync(cancellationToken);
        if (!deleted.IsSuccess)
        {
            // A sessão aberta só para conferir a senha não fica viva, invisível, no GoTrue (escopo local).
            await identity.SignOutAsync(proof.Value.AccessToken, cancellationToken);
        }

        return deleted;
    }
}
