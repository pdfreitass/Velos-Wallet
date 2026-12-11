using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Velos.Api.Configuration;
using Velos.Api.Http;
using Velos.Application.Statements;
using Velos.Domain.Transactions;

namespace Velos.Api.Controllers;

/// <param name="ContentBase64">O arquivo do banco em base64 (até 1 MB). Não é guardado (RN8).</param>
public sealed record PreviewImportRequest(Guid? AccountId, string? ContentBase64, bool PositiveIsExpense);

public sealed record ImportLineRequest(
    string? ImportId, DateOnly? Date, long AmountCents, string? Type, string? Description, Guid? CategoryId);

public sealed record ConfirmImportRequest(Guid? AccountId, IReadOnlyList<ImportLineRequest>? Lines)
{
    internal ConfirmImportCommand ToCommand() => new(
        AccountId,
        Lines?.Select(line => new ImportLineInput(
            line.ImportId, line.Date, line.AmountCents, ApiEnums.Parse<TransactionType>(line.Type),
            line.Description, line.CategoryId)).ToList());
}

/// <summary>
/// Importação de extrato (spec 015, fase 1). Privado pela FallbackPolicy; as duas rotas são POST e
/// exigem o header CSRF. A pré-visualização não grava nada; a importação grava tudo ou nada.
/// </summary>
[ApiController]
[Route("api/imports")]
[EnableRateLimiting(RateLimitingSetup.Import)]
public sealed class StatementImportsController : ControllerBase
{
    /// <summary>1 MB de arquivo vira ~1,4 MB em base64; o resto é folga para o JSON.</summary>
    private const long MaxPreviewBodyBytes = 2 * 1024 * 1024;

    /// <summary>500 linhas com descrição de 100 caracteres cabem com folga.</summary>
    private const long MaxConfirmBodyBytes = 512 * 1024;

    [HttpPost("preview")]
    [RequestSizeLimit(MaxPreviewBodyBytes)]
    public async Task<IActionResult> Preview(
        PreviewImportRequest request, [FromServices] PreviewImportHandler handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await handler.HandleAsync(
            new PreviewImportCommand(request.AccountId, request.ContentBase64, request.PositiveIsExpense), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    [HttpPost]
    [RequestSizeLimit(MaxConfirmBodyBytes)]
    public async Task<IActionResult> Import(
        ConfirmImportRequest request, [FromServices] ConfirmImportHandler handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await handler.HandleAsync(request.ToCommand(), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }
}
