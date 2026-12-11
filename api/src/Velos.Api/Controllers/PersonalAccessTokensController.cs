using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Velos.Api.Configuration;
using Velos.Api.Http;
using Velos.Application.AccessKeys;

namespace Velos.Api.Controllers;

/// <summary>
/// Gerar, listar e revogar chaves de acesso pessoais (spec 022). Só com a sessão do navegador: as
/// ações NÃO têm <c>[AllowPersonalAccessToken]</c>, então uma chave nunca cria nem revoga chaves (RN8).
/// </summary>
[ApiController]
[Route("api/personal-access-tokens")]
public sealed class PersonalAccessTokensController : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromServices] ListAccessKeysHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    /// <summary>
    /// Gera a chave (RN1, RN8). A senha vai no CORPO, nunca na URL, e o limite é o do login, por IP.
    /// A resposta é a única vez em que a chave em claro sai daqui: nenhum cache a guarda.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting(RateLimitingSetup.Auth)]
    public async Task<IActionResult> Create(
        CreateAccessKeyRequest request, [FromServices] CreateAccessKeyHandler handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await handler.HandleAsync(
            new CreateAccessKeyCommand(
                request.Name, request.ExpiresInDays, request.Password, CaptchaSettings.Clean(request.CaptchaToken)),
            cancellationToken);
        if (!result.IsSuccess)
        {
            return this.ToProblem(result.Error!);
        }

        Response.Headers.CacheControl = "no-store";
        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Revoke(Guid id, [FromServices] RevokeAccessKeyHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
    }
}

public sealed record CreateAccessKeyRequest(string? Name, int? ExpiresInDays, string? Password, string? CaptchaToken);
