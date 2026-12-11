using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Net.Http.Headers;

namespace Velos.Api.Tests.Auth;

/// <summary>
/// Spec 021 (auditoria de 2026-12-11): cookies com prefixo e a transição dos nomes antigos (VW-23),
/// "Sair" que revoga mesmo sem access token (VW-05), CAPTCHA repassado ao Supabase (VW-02), verifier
/// do PKCE consumido só com código (VW-21) e uma renovação só por refresh token (VW-22).
/// </summary>
public sealed class SecurityHardeningApiTests
{
    private const string AccessToken = "__Host-velos_at";
    private const string RefreshToken = "__Secure-velos_rt";
    private const string LegacyAccessToken = "velos_at";
    private const string LegacyRefreshToken = "velos_rt";
    private const string ResetVerifier = "__Host-velos_pkce";
    private const string OAuthVerifier = "__Host-velos_oauth";
    private const string SignOutPath = "/api/auth/sign-out";

    [Fact]
    public async Task Session_cookies_carry_the_host_and_secure_prefixes()
    {
        using var app = new AuthTestApp();

        // Cadastro com a confirmação desligada (dev): sessão direta, sem depender do banco.
        using var response = await app.PostJsonAsync("/api/auth/sign-up", new
        {
            name = "Pedro", email = "pedro@example.com", password = "Pedro10@", confirmPassword = "Pedro10@",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var access = AuthTestApp.Cookie(response, AccessToken);
        var refresh = AuthTestApp.Cookie(response, RefreshToken);
        Assert.NotNull(access);
        Assert.NotNull(refresh);
        // __Host- só vale com Secure, Path=/ e sem Domain; __Secure- só com Secure.
        Assert.True(access!.Secure);
        Assert.Equal("/", access.Path.Value);
        Assert.True(access.Domain.HasValue is false);
        Assert.True(refresh!.Secure);
        Assert.Equal("/api", refresh.Path.Value);
        Assert.Empty(AuthTestApp.Cookies(response, LegacyAccessToken));
    }

    [Fact]
    public async Task Old_cookie_names_still_sign_out_and_are_then_removed()
    {
        using var app = new AuthTestApp();

        using var response = await app.PostWithCookiesAsync(
            SignOutPath, $"{LegacyAccessToken}=at-antigo; {LegacyRefreshToken}=rt-antigo");

        // O access token antigo não é lido (fixação de sessão); o refresh antigo ainda revoga.
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("refresh:rt-antigo | sign-out:access-token-de-teste", string.Join(" | ", app.Factory.Identity.Calls));
        AuthTestApp.AssertExpired(AuthTestApp.Cookie(response, LegacyAccessToken));
        AuthTestApp.AssertExpired(AuthTestApp.Cookie(response, LegacyRefreshToken));
    }

    [Fact]
    public async Task The_old_access_token_cookie_is_no_longer_trusted()
    {
        using var app = new AuthTestApp();

        // Um velos_at plantado por um subdomínio (Domain=), ainda "válido" por mais uma hora: com ele
        // lido, a API não renovaria e usaria a sessão plantada. Sem ele, renova pelo refresh do dono.
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/me");
        request.Headers.Add("Cookie", $"{LegacyAccessToken}={UnsignedJwt(DateTimeOffset.UtcNow.AddHours(1))}; {RefreshToken}=rt-do-dono");
        using var response = await app.Client.SendAsync(request);

        Assert.Contains("refresh:rt-do-dono", app.Factory.Identity.Calls);
    }

    [Fact]
    public async Task Sign_out_over_the_limit_still_removes_the_cookies()
    {
        using var app = new AuthTestApp();
        for (var i = 0; i < 20; i++)
        {
            using var allowed = await app.PostWithCookiesAsync(SignOutPath, $"{AccessToken}=at-{i}");
            Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
        }

        using var response = await app.PostWithCookiesAsync(SignOutPath, $"{AccessToken}=at-21");

        // Acima de 20 por minuto não revoga no Supabase, mas "Sair" nunca é recusado (RN12).
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        AuthTestApp.AssertExpired(AuthTestApp.Cookie(response, AccessToken));
        Assert.DoesNotContain("sign-out:at-21", app.Factory.Identity.Calls);
    }

    [Fact]
    public async Task Sign_out_without_access_token_revokes_through_the_refresh_token()
    {
        using var app = new AuthTestApp();

        // Uma hora parado: o cookie do access token já sumiu, só o refresh token chega.
        using var response = await app.PostWithCookiesAsync(SignOutPath, $"{RefreshToken}=rt-1");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("refresh:rt-1 | sign-out:access-token-de-teste", string.Join(" | ", app.Factory.Identity.Calls));
        AuthTestApp.AssertExpired(AuthTestApp.Cookie(response, RefreshToken));
    }

    [Fact]
    public async Task Sign_out_renews_and_retries_when_the_access_token_is_refused()
    {
        using var app = new AuthTestApp();
        app.Factory.Identity.RejectedAccessTokens.Add("at-vencido");

        using var response = await app.PostWithCookiesAsync(
            SignOutPath, $"{AccessToken}=at-vencido; {RefreshToken}=rt-2");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("sign-out:at-vencido | refresh:rt-2 | sign-out:access-token-de-teste", string.Join(" | ", app.Factory.Identity.Calls));
    }

    [Fact]
    public async Task Captcha_token_from_the_screen_reaches_the_identity_provider()
    {
        using var app = new AuthTestApp();

        using var response = await app.PostJsonAsync(
            "/api/auth/password-reset", new { email = "pedro@example.com", captchaToken = "token-do-turnstile" });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var call = Assert.Single(app.Factory.Identity.Calls);
        Assert.EndsWith("|captcha:token-do-turnstile", call, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Captcha_config_is_empty_and_the_csp_closed_until_a_site_key_is_set()
    {
        using var app = new AuthTestApp();

        using var response = await app.Client.GetAsync("/api/auth/captcha");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, body.GetProperty("siteKey").ValueKind);
        Assert.DoesNotContain(
            "challenges.cloudflare.com",
            Assert.Single(response.Headers.GetValues("Content-Security-Policy")),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task With_a_site_key_the_captcha_is_announced_and_the_csp_allows_turnstile()
    {
        using var app = new AuthTestApp(new Dictionary<string, string> { ["Captcha:TurnstileSiteKey"] = "0x4AAAAAAA-teste" });

        using var response = await app.Client.GetAsync("/api/auth/captcha");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("0x4AAAAAAA-teste", body.GetProperty("siteKey").GetString());
        var csp = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("frame-src https://challenges.cloudflare.com", csp, StringComparison.Ordinal);
        Assert.Contains("https://challenges.cloudflare.com", csp.Split("; ").Single(d => d.StartsWith("script-src", StringComparison.Ordinal)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_link_without_code_does_not_cancel_the_password_reset_in_progress()
    {
        using var app = new AuthTestApp();

        using var request = AuthTestApp.GetWithCookie("/auth/confirm", ResetVerifier, "qualquer-valor");
        using var response = await app.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Empty(AuthTestApp.Cookies(response, ResetVerifier));
    }

    [Fact]
    public async Task A_link_without_code_or_error_does_not_cancel_the_google_sign_in()
    {
        using var app = new AuthTestApp();

        using var request = AuthTestApp.GetWithCookie("/auth/callback", OAuthVerifier, "qualquer-valor");
        using var response = await app.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Empty(AuthTestApp.Cookies(response, OAuthVerifier));
    }

    [Fact]
    public async Task A_link_with_an_error_does_not_cancel_the_google_sign_in()
    {
        using var app = new AuthTestApp();

        using var request = AuthTestApp.GetWithCookie("/auth/callback?error=access_denied", OAuthVerifier, "qualquer-valor");
        using var response = await app.Client.SendAsync(request);

        AuthTestApp.AssertRedirect(response, "/auth/erro?motivo=google");
        Assert.Empty(AuthTestApp.Cookies(response, OAuthVerifier));
    }

    [Fact]
    public async Task A_link_with_a_wrong_code_does_not_cancel_the_password_reset()
    {
        using var app = new AuthTestApp();

        using var request = AuthTestApp.GetWithCookie("/auth/confirm?code=codigo-de-outro-site", ResetVerifier, "qualquer-valor");
        using var response = await app.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Empty(AuthTestApp.Cookies(response, ResetVerifier));
    }

    [Fact]
    public async Task The_same_refresh_token_is_renewed_only_once_in_a_short_window()
    {
        using var app = new AuthTestApp();

        // Duas requests do painel com o token já vencido e o mesmo refresh token.
        for (var i = 0; i < 2; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/me");
            request.Headers.Add("Cookie", $"{RefreshToken}=rt-compartilhado");
            using var response = await app.Client.SendAsync(request);
            Assert.NotNull(AuthTestApp.Cookie(response, AccessToken));
        }

        Assert.Single(app.Factory.Identity.Calls, call => call == "refresh:rt-compartilhado");
    }

    /// <summary>JWT sem assinatura, só com a validade: o formato que o middleware lê antes de validar.</summary>
    private static string UnsignedJwt(DateTimeOffset expires)
    {
        static string Part(string json) =>
            Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        return $"{Part("""{"alg":"none","typ":"JWT"}""")}.{Part($$"""{"exp":{{expires.ToUnixTimeSeconds()}}}""")}.";
    }
}
