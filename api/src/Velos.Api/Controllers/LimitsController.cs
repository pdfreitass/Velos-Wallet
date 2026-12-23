using Microsoft.AspNetCore.Mvc;
using Velos.Api.Http;
using Velos.Application.Limits;

namespace Velos.Api.Controllers;

/// <summary>Valor em centavos.</summary>
public sealed record SaveCategoryLimitRequest(long LimitCents);

/// <summary>
/// Limites de gasto por categoria (spec 029). Privado pela FallbackPolicy; mutações exigem o header CSRF.
/// Sem [AllowPersonalAccessToken]: a chave de acesso recebe 403. O limite tem rota própria, fora do PUT
/// da categoria, para um app antigo ainda aberto não o apagar ao editar o nome (CA9).
/// </summary>
[ApiController]
public sealed class LimitsController : ControllerBase
{
    [HttpGet("api/limits")]
    public async Task<IActionResult> Get([FromServices] GetMonthLimitsHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    [HttpPut("api/categories/{id:guid}/limit")]
    public async Task<IActionResult> Set(
        Guid id, SaveCategoryLimitRequest request, [FromServices] SetCategoryLimitHandler handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await handler.HandleAsync(id, request.LimitCents, cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
    }

    [HttpDelete("api/categories/{id:guid}/limit")]
    public async Task<IActionResult> Remove(
        Guid id, [FromServices] RemoveCategoryLimitHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
    }
}
