using Velos.Application.Abstractions;
using Velos.Application.Auth;
using Velos.Application.Common;

namespace Velos.Application.Tests;

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

internal sealed class FakeIdentityProvider : IIdentityProvider
{
    public Result<AuthSession> NextResult { get; set; } = Result.Success(Sessions.Valid);

    public List<string> Calls { get; } = [];

    public Task<Result<AuthSession>> SignInWithPasswordAsync(
        string email, string password, string? captchaToken, CancellationToken cancellationToken)
    {
        Calls.Add($"sign-in:{email}{Captcha(captchaToken)}");
        return Task.FromResult(NextResult);
    }

    public Task<Result<AuthSession>> SignUpAsync(
        string name, string email, string password, string? codeChallenge, string? redirectTo, string? captchaToken,
        CancellationToken cancellationToken)
    {
        Calls.Add($"sign-up:{name}|{email}|{codeChallenge ?? "sem-challenge"}|{redirectTo ?? "sem-redirect"}{Captcha(captchaToken)}");
        return Task.FromResult(NextResult);
    }

    public Task<Result<Unit>> SendSignupConfirmationAsync(
        string email, string codeChallenge, string redirectTo, string? captchaToken, CancellationToken cancellationToken)
    {
        Calls.Add($"signup-resend:{email}|{codeChallenge}|{redirectTo}{Captcha(captchaToken)}");
        return Task.FromResult(NextUnitResult);
    }

    public Task<Result<AuthSession>> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        Calls.Add($"refresh:{refreshToken}");
        return Task.FromResult(NextResult);
    }

    /// <summary>Access tokens que o "Supabase" recusa no logout (vencidos), para testar a renovação.</summary>
    public HashSet<string> RejectedAccessTokens { get; } = [];

    public Task<bool> SignOutAsync(string accessToken, CancellationToken cancellationToken)
    {
        Calls.Add($"sign-out:{accessToken}");
        return Task.FromResult(!RejectedAccessTokens.Contains(accessToken));
    }

    /// <summary>O token do CAPTCHA entra no registro só quando veio: as asserções antigas seguem iguais.</summary>
    private static string Captcha(string? token) => token is null ? "" : $"|captcha:{token}";

    /// <summary>Resultado dos métodos que só dizem sim ou não (envio do email, troca de senha).</summary>
    public Result<Unit> NextUnitResult { get; set; } = Result.Ok();

    public Task<Result<Unit>> SendPasswordResetAsync(
        string email, string codeChallenge, string redirectTo, string? captchaToken, CancellationToken cancellationToken)
    {
        Calls.Add($"recover:{email}|{codeChallenge}|{redirectTo}{Captcha(captchaToken)}");
        return Task.FromResult(NextUnitResult);
    }

    public Task<Result<AuthSession>> ExchangeCodeAsync(string code, string codeVerifier, CancellationToken cancellationToken)
    {
        Calls.Add($"exchange:{code}|{codeVerifier}");
        return Task.FromResult(NextResult);
    }

    public Task<Result<Unit>> UpdatePasswordAsync(string accessToken, string newPassword, CancellationToken cancellationToken)
    {
        // A senha NÃO entra no registro: nem num dublê de teste ela deve ficar guardada.
        Calls.Add("update-password");
        return Task.FromResult(NextUnitResult);
    }

    public Uri BuildGoogleAuthorizeUrl(string codeChallenge, string redirectTo)
    {
        Calls.Add($"authorize:{codeChallenge}|{redirectTo}");
        return new Uri(
            $"https://projeto.supabase.co/auth/v1/authorize?provider=google"
            + $"&redirect_to={Uri.EscapeDataString(redirectTo)}&code_challenge={codeChallenge}");
    }
}

internal sealed class FakeLoginLockout : ILoginLockout
{
    /// <summary>Padrão: tentativa liberada, primeira falha da sequência.</summary>
    public Result<LockoutReservation> Reservation { get; set; } =
        Result.Success(new LockoutReservation(true, new LockoutState(1, null)));

    public List<string> Calls { get; } = [];

    public Task<Result<LockoutReservation>> ReserveAttemptAsync(string email, CancellationToken cancellationToken)
    {
        Calls.Add($"reserve:{email}");
        return Task.FromResult(Reservation);
    }

    public Task<Result<Unit>> ReleaseAttemptAsync(string email, CancellationToken cancellationToken)
    {
        Calls.Add($"release:{email}");
        return Task.FromResult(Result.Ok());
    }

    public Task<Result<Unit>> ClearAsync(UserIdentity user, CancellationToken cancellationToken)
    {
        Calls.Add($"clear:{user.Email}");
        return Task.FromResult(Result.Ok());
    }
}

/// <summary>Usuário do JWT. Os handlers de dados só podem usar ESTE id (RN12 da spec 002).</summary>
internal sealed class FakeUserContext : IUserContext
{
    public static readonly Guid DefaultUserId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    public bool IsAuthenticated => true;

    public Guid UserId { get; init; } = DefaultUserId;

    public string? Email => "pedro@example.com";

    public string? SessionId => "33333333-3333-3333-3333-333333333333";
}

internal static class Sessions
{
    public static readonly AuthSession Valid = new(
        "access-token-secreto", "refresh-token-secreto", 3600,
        new UserIdentity(Guid.Parse("11111111-1111-1111-1111-111111111111"), "pedro@example.com"));
}
