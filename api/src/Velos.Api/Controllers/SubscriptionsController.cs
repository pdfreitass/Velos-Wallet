using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Velos.Api.Configuration;
using Velos.Api.Http;
using Velos.Application.Subscriptions;

namespace Velos.Api.Controllers;

/// <summary>
/// O radar de assinaturas (spec 027). Só leitura; privado pela FallbackPolicy. Sem
/// [AllowPersonalAccessToken]: a chave de acesso recebe 403 (RN6), como no resumo da semana.
/// </summary>
[ApiController]
[Route("api/subscriptions")]
public sealed class SubscriptionsController : ControllerBase
{
    [HttpGet]
    [EnableRateLimiting(RateLimitingSetup.Radar)]
    public async Task<IActionResult> Get([FromServices] GetSubscriptionRadarHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }
}
