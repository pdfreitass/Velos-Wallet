using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Velos.Api.Auth;
using Velos.Api.Configuration;
using Velos.Api.Http;
using Velos.Application.Profiles;

namespace Velos.Api.Controllers;

/// <summary>
/// Usuário logado (privado pela FallbackPolicy: sem sessão, 401). Também os direitos do titular que
/// o app atende sozinho (spec 014, LGPD art. 18): corrigir o nome, levar os dados e encerrar a conta.
/// </summary>
[ApiController]
[Route("api/me")]
public sealed class MeController : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromServices] GetCurrentProfileHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    [HttpPut]
    public async Task<IActionResult> Update(
        UpdateProfileRequest request, [FromServices] UpdateProfileHandler handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await handler.HandleAsync(new UpdateProfileCommand(request.Name), cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
    }

    /// <summary>Baixa os dados: <c>?formato=json</c> (tudo) ou <c>?formato=csv</c> (movimentações).</summary>
    [HttpGet("exportar")]
    [EnableRateLimiting(RateLimitingSetup.Export)]
    public async Task<IActionResult> Export(
        [FromQuery(Name = "formato")] string? format, [FromServices] ExportMyDataHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(format, cancellationToken);
        if (!result.IsSuccess)
        {
            return this.ToProblem(result.Error!);
        }

        // Dado pessoal: nenhum cache (navegador, proxy) guarda uma cópia.
        Response.Headers.CacheControl = "no-store";
        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    /// <summary>
    /// Encerra a conta (RN3, RN4). A senha vai no CORPO, nunca na URL; o limite é o do login, por IP,
    /// e o bloqueio por email do login vale aqui também. Depois de apagar, nenhum cookie sobra.
    /// </summary>
    [HttpDelete]
    [EnableRateLimiting(RateLimitingSetup.Auth)]
    public async Task<IActionResult> Delete(
        DeleteAccountRequest request,
        [FromServices] DeleteMyAccountHandler handler,
        [FromServices] AuthFlowCookies cookies,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await handler.HandleAsync(
            new DeleteMyAccountCommand(request.Password, CaptchaSettings.Clean(request.CaptchaToken)), cancellationToken);
        if (!result.IsSuccess)
        {
            return this.ToProblem(result.Error!);
        }

        SessionCookies.Clear(HttpContext);
        cookies.ClearTicket(HttpContext);
        cookies.ClearResetVerifier(HttpContext);
        cookies.ClearOAuthVerifier(HttpContext);
        cookies.ClearSignupVerifier(HttpContext);
        return NoContent();
    }
}

public sealed record UpdateProfileRequest(string? Name);

public sealed record DeleteAccountRequest(string? Password, string? CaptchaToken = null);
