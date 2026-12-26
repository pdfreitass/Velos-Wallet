using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Velos.Api.Configuration;
using Velos.Api.Http;
using Velos.Application.Reminders;

namespace Velos.Api.Controllers;

/// <summary>
/// "Lançar o dia" ligado e a hora em <c>HH:mm</c> (horário de Brasília, spec 018), os avisos das 15h e
/// das 10h (spec 020), o alerta de gasto, os avisos de meta e os resumos (spec 024) e os avisos de limite
/// (spec 029). Todos menos o primeiro, se não vierem, ficam como estavam.
/// </summary>
public sealed record SaveReminderSettingsRequest(
    bool Enabled, string? Time, bool? MonthEnabled = null, bool? MarketEnabled = null, bool? SpendingEnabled = null,
    bool? GoalEnabled = null, bool? WeekSummaryEnabled = null, bool? MonthSummaryEnabled = null, bool? LimitEnabled = null)
{
    internal ReminderSettingsInput ToInput() =>
        new(Enabled, Time, MonthEnabled, MarketEnabled, SpendingEnabled, GoalEnabled, WeekSummaryEnabled, MonthSummaryEnabled,
            LimitEnabled);
}

/// <summary>A inscrição do navegador (<c>PushSubscription</c>): endereço e as chaves em base64url.</summary>
public sealed record SavePushDeviceRequest(string? Endpoint, string? P256dh, string? Auth)
{
    internal PushDevice ToDevice() => new(Endpoint ?? string.Empty, P256dh ?? string.Empty, Auth ?? string.Empty);
}

public sealed record RemovePushDeviceRequest(string? Endpoint);

/// <summary>
/// Lembrete diário (spec 018). Privado pela FallbackPolicy; mutações exigem o header CSRF. O dono é
/// sempre o usuário do JWT.
/// </summary>
[ApiController]
[Route("api/reminders")]
public sealed class RemindersController : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromServices] GetReminderSettingsHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    [HttpPut]
    public async Task<IActionResult> Save(
        SaveReminderSettingsRequest request, [FromServices] SaveReminderSettingsHandler handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await handler.HandleAsync(request.ToInput(), cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
    }

    [HttpPut("devices")]
    public async Task<IActionResult> SaveDevice(
        SavePushDeviceRequest request, [FromServices] SavePushDeviceHandler handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await handler.HandleAsync(request.ToDevice(), cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
    }

    [HttpDelete("devices")]
    public async Task<IActionResult> RemoveDevice(
        RemovePushDeviceRequest request, [FromServices] RemovePushDeviceHandler handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await handler.HandleAsync(request.Endpoint, cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
    }

    /// <summary>RN10: no máximo 5 a cada 15 minutos por pessoa.</summary>
    [HttpPost("test")]
    [EnableRateLimiting(RateLimitingSetup.PushTest)]
    public async Task<IActionResult> SendTest([FromServices] SendTestPushHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(cancellationToken);
        return result.IsSuccess ? Ok(new { delivered = result.Value }) : this.ToProblem(result.Error!);
    }
}
