using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Velos.Api.Configuration;
using Velos.Api.Http;
using Velos.Application.Common;
using Velos.Application.FixedItems;
using Velos.Domain.Transactions;

namespace Velos.Api.Controllers;

/// <summary>Valor em centavos, sempre positivo. <c>StartsOn</c> ("yyyy-MM") só ao cadastrar; o tipo não muda na edição.</summary>
public sealed record SaveFixedItemRequest(
    string? Type, string? Name, long AmountCents, int DueDay, Guid? AccountId, Guid? CategoryId, string? StartsOn = null)
{
    internal SaveFixedItemCommand ToCommand() =>
        new(ApiEnums.Parse<TransactionType>(Type), Name, AmountCents, DueDay, AccountId, CategoryId, StartsOn);
}

public sealed record PauseFixedItemRequest(bool Paused);

public sealed record SettleFixedItemRequest(long AmountCents, DateOnly? Date);

public sealed record LinkFixedItemRequest(Guid TransactionId);

/// <summary>
/// Contas fixas (spec 030). Privado pela FallbackPolicy; mutações exigem o header CSRF. O dono é sempre o usuário
/// do JWT. Sem [AllowPersonalAccessToken]: a chave de acesso recebe 403. O mês é "yyyy-MM", o atual ou o anterior.
/// </summary>
[ApiController]
[Route("api/fixed-items")]
public sealed class FixedItemsController : ControllerBase
{
    [HttpGet]
    [EnableRateLimiting(RateLimitingSetup.FixedItems)]
    public async Task<IActionResult> Month([FromServices] GetFixedMonthHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, [FromServices] GetFixedItemHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        SaveFixedItemRequest request, [FromServices] CreateFixedItemHandler handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await handler.HandleAsync(request.ToCommand(), cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value }, new { id = result.Value })
            : this.ToProblem(result.Error!);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id, SaveFixedItemRequest request, [FromServices] UpdateFixedItemHandler handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Reply(await handler.HandleAsync(id, request.ToCommand(), cancellationToken));
    }

    [HttpPut("{id:guid}/paused")]
    public async Task<IActionResult> Pause(
        Guid id, PauseFixedItemRequest request, [FromServices] PauseFixedItemHandler handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Reply(await handler.HandleAsync(id, request.Paused, cancellationToken));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id, [FromServices] DeleteFixedItemHandler handler, CancellationToken cancellationToken) =>
        Reply(await handler.HandleAsync(id, cancellationToken));

    [HttpGet("{id:guid}/months/{month}/candidates")]
    [EnableRateLimiting(RateLimitingSetup.FixedItems)]
    public async Task<IActionResult> Candidates(
        Guid id, string month, [FromServices] ListFixedItemCandidatesHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, month, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    /// <summary>"Paguei" / "Recebi": cria o lançamento.</summary>
    [HttpPost("{id:guid}/months/{month}/payment")]
    public async Task<IActionResult> Settle(
        Guid id, string month, SettleFixedItemRequest request, [FromServices] ChangeFixedMonthHandler handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Reply(await handler.SettleAsync(id, month, request.AmountCents, request.Date, cancellationToken));
    }

    /// <summary>"Já lancei": liga um lançamento que existe.</summary>
    [HttpPut("{id:guid}/months/{month}/transaction")]
    public async Task<IActionResult> Link(
        Guid id, string month, LinkFixedItemRequest request, [FromServices] ChangeFixedMonthHandler handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Reply(await handler.LinkAsync(id, month, request.TransactionId, cancellationToken));
    }

    [HttpPut("{id:guid}/months/{month}/skipped")]
    public async Task<IActionResult> Skip(
        Guid id, string month, [FromServices] ChangeFixedMonthHandler handler, CancellationToken cancellationToken) =>
        Reply(await handler.SkipAsync(id, month, cancellationToken));

    /// <summary>Volta para "falta". O lançamento, se houver, continua em Transações.</summary>
    [HttpDelete("{id:guid}/months/{month}")]
    public async Task<IActionResult> Undo(
        Guid id, string month, [FromServices] ChangeFixedMonthHandler handler, CancellationToken cancellationToken) =>
        Reply(await handler.UndoAsync(id, month, cancellationToken));

    private IActionResult Reply(Result<Unit> result) => result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
}
