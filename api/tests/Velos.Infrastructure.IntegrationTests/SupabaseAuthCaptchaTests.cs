using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Velos.Application.Auth;
using Velos.Infrastructure.Supabase;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// Spec 021 (VW-02): o token do CAPTCHA vai ao GoTrue no formato que o código-fonte do
/// supabase/auth lê (<c>gotrue_meta_security.captcha_token</c>, em <c>internal/api/middleware.go</c>),
/// e o <c>captcha_failed</c> dele vira a nossa mensagem; e o "Sair" com token recusado. Sem banco:
/// o HTTP é falso.
/// </summary>
public sealed class SupabaseAuthCaptchaTests
{
    [Fact]
    public async Task The_captcha_token_goes_inside_gotrue_meta_security()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK, "{}");
        var client = NewClient(handler);

        await client.SendPasswordResetAsync("pessoa@example.com", "desafio", "https://veloswallet.com.br/x", "tok-123", default);

        var body = JsonNode.Parse(handler.Body!)!;
        Assert.Equal("tok-123", (string?)body["gotrue_meta_security"]?["captcha_token"]);
        Assert.Equal("pessoa@example.com", (string?)body["email"]);
    }

    [Fact]
    public async Task Without_a_token_the_body_has_no_captcha_field()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK, "{}");
        var client = NewClient(handler);

        await client.SendSignupConfirmationAsync("pessoa@example.com", "desafio", "https://veloswallet.com.br/x", null, default);

        Assert.Null(JsonNode.Parse(handler.Body!)!["gotrue_meta_security"]);
    }

    [Fact]
    public async Task A_captcha_refused_by_gotrue_becomes_our_captcha_failed()
    {
        var handler = new RecordingHandler(
            HttpStatusCode.BadRequest, """{"code":400,"error_code":"captcha_failed","msg":"captcha protection: request disallowed"}""");
        var client = NewClient(handler);

        var result = await client.SendPasswordResetAsync("pessoa@example.com", "desafio", "https://veloswallet.com.br/x", "vencido", default);

        Assert.False(result.IsSuccess);
        Assert.Equal(AuthErrors.CaptchaFailed.Code, result.Error!.Code);
        Assert.DoesNotContain("captcha protection", result.Error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task A_refused_access_token_on_logout_asks_for_the_refresh_path(HttpStatusCode status)
    {
        // O GoTrue responde 403 bad_jwt a um JWT vencido ou inválido, e 401 sem token: nos dois casos
        // quem chama tenta de novo com o refresh token, senão a sessão não seria revogada.
        var client = NewClient(new RecordingHandler(status, """{"error_code":"bad_jwt"}"""));

        Assert.False(await client.SignOutAsync("at-vencido", default));
    }

    private static SupabaseAuthClient NewClient(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://exemplo.supabase.co/auth/v1/") },
            NullLogger<SupabaseAuthClient>.Instance);

    private sealed class RecordingHandler(HttpStatusCode status, string response) : HttpMessageHandler
    {
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(response, Encoding.UTF8, "application/json") };
        }
    }
}
