using Microsoft.AspNetCore.Mvc;
using Velos.Api.Auth.AccessKeys;
using Velos.Api.Http;
using Velos.Application.Cards;
using Velos.Application.Dashboard;

namespace Velos.Api.Controllers;

/// <summary>O Início (spec 005). Só leitura; privado pela FallbackPolicy.</summary>
[ApiController]
[Route("api/dashboard")]
public sealed class DashboardController : ControllerBase
{
    /// <param name="month">Mês em <c>yyyy-MM</c>; sem ele, o mês atual de São Paulo.</param>
    [AllowPersonalAccessToken]
    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] string? month, [FromServices] GetDashboardHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(month, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    /// <summary>
    /// A tela "Resumo da semana" (spec 024, parte c). Sem [AllowPersonalAccessToken]: a chave de acesso
    /// recebe 403, como no bloco "Faturas".
    /// </summary>
    /// <param name="start">A segunda de início em <c>yyyy-MM-dd</c>; sem ela, a semana passada de São Paulo.</param>
    [HttpGet("week")]
    public async Task<IActionResult> Week(
        [FromQuery] string? start, [FromServices] GetWeekSummaryHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(start, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    /// <summary>
    /// O bloco "Faturas" do Início (spec 023): a próxima fatura de cada cartão. Sem
    /// [AllowPersonalAccessToken]: a chave de acesso recebe 403 (CA-seg).
    /// </summary>
    [HttpGet("invoices")]
    public async Task<IActionResult> Invoices([FromServices] ListNextInvoicesHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }
}
