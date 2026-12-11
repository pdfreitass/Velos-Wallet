using Microsoft.AspNetCore.Mvc;
using Velos.Application.Indicators;

namespace Velos.Api.Controllers;

/// <summary>
/// Indicadores públicos do mercado (spec 019): Selic, CDI, IPCA 12 meses e dólar, do Banco Central.
/// Privado pela FallbackPolicy, como o resto. Nunca falha por causa do BCB: o que não veio só falta.
/// </summary>
[ApiController]
[Route("api/indicators")]
public sealed class IndicatorsController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IndicatorsView>> Get(
        [FromServices] GetIndicatorsHandler handler, CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(cancellationToken));
}
