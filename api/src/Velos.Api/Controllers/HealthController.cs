using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Velos.Application.Abstractions;

namespace Velos.Api.Controllers;

[ApiController]
[Route("api/health")]
[AllowAnonymous]
public sealed class HealthController : ControllerBase
{
    /// <summary>Só confirma que a API está de pé. Não toca no banco nem no Supabase.</summary>
    [HttpGet]
    public IActionResult Get() => Ok(new { status = "ok" });

    /// <summary>
    /// Confirma que o banco responde (monitor.yml). Em 2026-12-10 o /api/health seguiu 200 com o
    /// banco inacessível. Sem detalhes na resposta: o motivo vai para o log.
    /// </summary>
    [HttpGet("ready")]
    public async Task<IActionResult> Ready([FromServices] IDatabaseHealth database, CancellationToken cancellationToken) =>
        await database.CanQueryAsync(cancellationToken)
            ? Ok(new { status = "ok" })
            : StatusCode(StatusCodes.Status503ServiceUnavailable, new { status = "unavailable" });
}
