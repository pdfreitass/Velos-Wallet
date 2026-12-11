using Velos.Application.Auth;
using Velos.Application.Auth.SignOut;
using Velos.Application.Auth.SignUp;
using Velos.Application.Common;

namespace Velos.Application.Tests.Auth;

/// <summary>Spec 021: saída que revoga mesmo sem access token (VW-05) e CAPTCHA recusado (VW-02).</summary>
public class SecurityHardeningHandlerTests
{
    private readonly FakeIdentityProvider _identity = new();

    [Fact]
    public async Task Sign_out_with_a_valid_access_token_does_not_touch_the_refresh_token()
    {
        await new SignOutHandler(_identity).HandleAsync("at", "rt", default);

        Assert.Equal("sign-out:at", string.Join(" | ", _identity.Calls));
    }

    [Fact]
    public async Task Sign_out_without_access_token_renews_only_to_revoke()
    {
        await new SignOutHandler(_identity).HandleAsync(null, "rt", default);

        Assert.Equal(new[] { "refresh:rt", $"sign-out:{Sessions.Valid.AccessToken}" }, _identity.Calls);
    }

    [Fact]
    public async Task Sign_out_retries_with_the_refresh_token_when_the_access_token_is_refused()
    {
        _identity.RejectedAccessTokens.Add("vencido");

        await new SignOutHandler(_identity).HandleAsync("vencido", "rt", default);

        Assert.Equal(new[] { "sign-out:vencido", "refresh:rt", $"sign-out:{Sessions.Valid.AccessToken}" }, _identity.Calls);
    }

    [Fact]
    public async Task Sign_out_with_a_dead_refresh_token_just_ends_without_error()
    {
        _identity.NextResult = Result.Failure<AuthSession>(AuthErrors.SessionExpired);

        await new SignOutHandler(_identity).HandleAsync(null, "rt-morto", default);

        Assert.Equal("refresh:rt-morto", string.Join(" | ", _identity.Calls));
    }

    [Fact]
    public async Task Sign_out_with_nothing_calls_nobody()
    {
        await new SignOutHandler(_identity).HandleAsync(null, null, default);

        Assert.Empty(_identity.Calls);
    }

    [Fact]
    public async Task A_refused_captcha_is_not_hidden_behind_the_neutral_resend_answer()
    {
        _identity.NextUnitResult = Result.Failure<Unit>(AuthErrors.CaptchaFailed);
        var handler = new RequestSignUpConfirmationHandler(new RequestSignUpConfirmationValidator(), _identity);

        var result = await handler.HandleAsync(
            new RequestSignUpConfirmationCommand("pedro@example.com", "token"), "http://localhost/x", default);

        Assert.Equal("captcha_failed", result.Error!.Code);
        Assert.EndsWith("|captcha:token", Assert.Single(_identity.Calls), StringComparison.Ordinal);
    }
}
