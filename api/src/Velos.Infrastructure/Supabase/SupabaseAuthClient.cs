using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Velos.Application.Abstractions;
using Velos.Application.Auth;
using Velos.Application.Common;
using Velos.Domain.Auth;

namespace Velos.Infrastructure.Supabase;

/// <summary>
/// Supabase Auth (GoTrue) pela REST, servidor a servidor. Traduz todo erro para <see cref="AuthErrors"/>:
/// mensagem do Supabase nunca sobe. Nunca loga email, senha ou token.
/// </summary>
internal sealed partial class SupabaseAuthClient(HttpClient http, ILogger<SupabaseAuthClient> logger) : IIdentityProvider
{
    public Task<Result<AuthSession>> SignInWithPasswordAsync(
        string email, string password, string? captchaToken, CancellationToken cancellationToken) =>
        RequestSessionAsync(
            "token?grant_type=password", WithCaptcha(new { email, password }, captchaToken), isSignUp: false, cancellationToken);

    public Task<Result<AuthSession>> SignUpAsync(
        string name, string email, string password, string? codeChallenge, string? redirectTo, string? captchaToken,
        CancellationToken cancellationToken)
    {
        // full_name vira o nome do perfil pelo trigger handle_new_user (RN9).
        // redirect_to vai na QUERY (é assim que o GoTrue lê), como no recover.
        var path = string.IsNullOrEmpty(redirectTo)
            ? "signup"
            : $"signup?redirect_to={Uri.EscapeDataString(redirectTo)}";

        // Sem challenge (dev com a confirmação desligada), o corpo é o de sempre; com ele, o link
        // do email volta com ?code= no redirectTo (PKCE, spec 013).
        object body = codeChallenge is null
            ? new { email, password, data = new { full_name = name } }
            : new
            {
                email,
                password,
                data = new { full_name = name },
                code_challenge = codeChallenge,
                code_challenge_method = PkcePair.Method,
            };

        return RequestSessionAsync(path, WithCaptcha(body, captchaToken), isSignUp: true, cancellationToken);
    }

    public Task<Result<AuthSession>> RefreshAsync(string refreshToken, CancellationToken cancellationToken) =>
        RequestSessionAsync(
            "token?grant_type=refresh_token", new { refresh_token = refreshToken }, isSignUp: false, cancellationToken, isRefresh: true);

    public async Task<bool> SignOutAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "logout?scope=local");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            // Token recusado: o GoTrue responde 401 sem token e 403 (bad_jwt) com um JWT vencido ou
            // inválido. Nos dois casos quem chama tenta de novo com o refresh token (spec 021).
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return false;
            }

            if (!response.IsSuccessStatusCode)
            {
                LogSignOutRejected(logger, (int)response.StatusCode);
            }
        }
        catch (Exception exception) when (IsTransient(exception, cancellationToken))
        {
            LogUnavailable(logger, "logout", exception);
        }

        return true;
    }

    public Uri BuildGoogleAuthorizeUrl(string codeChallenge, string redirectTo)
    {
        var query = $"authorize?provider=google&redirect_to={Uri.EscapeDataString(redirectTo)}"
            + $"&code_challenge={Uri.EscapeDataString(codeChallenge)}&code_challenge_method={PkcePair.Method}";

        // BaseAddress é a URL do Supabase com /auth/v1/ (ver DependencyInjection).
        return new Uri(http.BaseAddress!, query);
    }

    public async Task<Result<Unit>> SendPasswordResetAsync(
        string email, string codeChallenge, string redirectTo, string? captchaToken, CancellationToken cancellationToken)
    {
        // redirect_to vai na QUERY (é assim que o GoTrue lê) e precisa estar nas Redirect URLs (C2).
        var path = $"recover?redirect_to={Uri.EscapeDataString(redirectTo)}";
        var body = new { email, code_challenge = codeChallenge, code_challenge_method = PkcePair.Method };
        return await PostAsync("recover", path, WithCaptcha(body, captchaToken), cancellationToken);
    }

    public async Task<Result<Unit>> SendSignupConfirmationAsync(
        string email, string codeChallenge, string redirectTo, string? captchaToken, CancellationToken cancellationToken)
    {
        // O resend do GoTrue leva o redirect no corpo (email_redirect_to) e aceita o challenge no
        // mesmo formato do signup: o link volta igual ao do cadastro (spec 013, RN4).
        var body = new
        {
            type = "signup",
            email,
            code_challenge = codeChallenge,
            code_challenge_method = PkcePair.Method,
            email_redirect_to = redirectTo,
        };
        return await PostAsync("resend", "resend", WithCaptcha(body, captchaToken), cancellationToken);
    }

    /// <summary>
    /// Acrescenta o token do CAPTCHA no formato que o GoTrue lê:
    /// <c>{"gotrue_meta_security": {"captcha_token": "..."}}</c> no corpo (struct
    /// <c>captchaRequest</c> em <c>internal/api/middleware.go</c> do supabase/auth, o mesmo que o
    /// supabase-js envia). Sem token, o corpo fica como sempre foi.
    /// </summary>
    private static object WithCaptcha(object body, string? captchaToken)
    {
        if (string.IsNullOrEmpty(captchaToken))
        {
            return body;
        }

        var json = JsonSerializer.SerializeToNode(body)!.AsObject();
        json["gotrue_meta_security"] = new JsonObject { ["captcha_token"] = captchaToken };
        return json;
    }

    public Task<Result<AuthSession>> ExchangeCodeAsync(string code, string codeVerifier, CancellationToken cancellationToken) =>
        RequestSessionAsync(
            "token?grant_type=pkce", new { auth_code = code, code_verifier = codeVerifier }, isSignUp: false, cancellationToken);

    public async Task<Result<Unit>> UpdatePasswordAsync(string accessToken, string newPassword, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, "user")
        {
            Content = JsonContent.Create(new { password = newPassword }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await SendAsync("user", request, cancellationToken);
    }

    private async Task<Result<Unit>> PostAsync(
        string endpoint, string path, object body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        return await SendAsync(endpoint, request, cancellationToken);
    }

    private async Task<Result<Unit>> SendAsync(
        string endpoint, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return Result.Ok();
            }

            var code = await ReadErrorCodeAsync(response, cancellationToken) ?? "?";
            LogRejected(logger, endpoint, (int)response.StatusCode, code);
            return Result.Failure<Unit>(MapError(code, response.StatusCode));
        }
        catch (Exception exception) when (IsTransient(exception, cancellationToken))
        {
            LogUnavailable(logger, endpoint, exception);
            return Result.Failure<Unit>(AuthErrors.Unavailable);
        }
    }

    private async Task<Result<AuthSession>> RequestSessionAsync(
        string path, object body, bool isSignUp, CancellationToken cancellationToken, bool isRefresh = false)
    {
        var endpoint = path.Split('?')[0]; // só o endpoint vai para o log, sem query string
        try
        {
            using var response = await http.PostAsJsonAsync(path, body, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var session = await response.Content.ReadFromJsonAsync<GoTrueSession>(cancellationToken);
                if (session is { AccessToken.Length: > 0, RefreshToken.Length: > 0, User: { } user })
                {
                    return Result.Success(new AuthSession(
                        session.AccessToken, session.RefreshToken, session.ExpiresIn, new UserIdentity(user.Id, user.Email)));
                }

                // Cadastro aceito sem sessão: o projeto voltou a exigir confirmação de email.
                return Result.Failure<AuthSession>(isSignUp ? AuthErrors.ConfirmationRequired : AuthErrors.Unavailable);
            }

            var code = await ReadErrorCodeAsync(response, cancellationToken) ?? "?";
            LogRejected(logger, endpoint, (int)response.StatusCode, code);
            // Refresh recusado com 4xx (token inventado, vencido, revogado: o GoTrue responde até
            // "validation_failed") é sessão encerrada, para o middleware apagar o cookie e não tentar
            // de novo a cada request (achado SEC-001 da T15). 429 e 5xx seguem passageiros.
            var refreshRejected = isRefresh && (int)response.StatusCode is >= 400 and < 500
                && response.StatusCode != HttpStatusCode.TooManyRequests;
            return Result.Failure<AuthSession>(refreshRejected ? AuthErrors.SessionExpired : MapError(code, response.StatusCode));
        }
        catch (Exception exception) when (IsTransient(exception, cancellationToken))
        {
            LogUnavailable(logger, endpoint, exception);
            return Result.Failure<AuthSession>(AuthErrors.Unavailable);
        }
    }

    private static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var error = await response.Content.ReadFromJsonAsync<GoTrueError>(cancellationToken);
            return error?.Resolve();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static AppError MapError(string? code, HttpStatusCode status) => code switch
    {
        "invalid_credentials" or "invalid_grant" => AuthErrors.InvalidCredentials(null),
        "user_already_exists" or "email_exists" => AuthErrors.EmailTaken,
        "weak_password" => AuthErrors.WeakPassword,
        "email_not_confirmed" => AuthErrors.EmailNotConfirmed,
        "email_address_invalid" => AuthErrors.EmailNotAccepted,
        "captcha_failed" => AuthErrors.CaptchaFailed,
        "over_request_rate_limit" or "over_email_send_rate_limit" => AuthErrors.RateLimited,
        "refresh_token_not_found" or "refresh_token_already_used" or "session_expired"
            or "session_not_found" or "user_not_found" or "bad_jwt" => AuthErrors.SessionExpired,
        _ when status == HttpStatusCode.TooManyRequests => AuthErrors.RateLimited,
        _ => AuthErrors.Unavailable,
    };

    /// <summary>Rede fora, timeout ou resposta ilegível. Cancelamento pedido pelo cliente não entra.</summary>
    private static bool IsTransient(Exception exception, CancellationToken cancellationToken) =>
        exception is HttpRequestException or JsonException
        || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested);

    [LoggerMessage(Level = LogLevel.Information, Message = "Supabase Auth recusou {Endpoint}: HTTP {Status}, código {Code}")]
    private static partial void LogRejected(ILogger logger, string endpoint, int status, string code);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Supabase Auth indisponível em {Endpoint}")]
    private static partial void LogUnavailable(ILogger logger, string endpoint, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Supabase Auth recusou o logout: HTTP {Status}")]
    private static partial void LogSignOutRejected(ILogger logger, int status);
}
