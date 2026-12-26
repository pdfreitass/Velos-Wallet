using System.Globalization;
using FluentValidation;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Domain.Reminders;

namespace Velos.Application.Reminders;

/// <summary>A página Lembretes: preferências (ou o padrão), aparelhos e a chave pública VAPID.</summary>
public sealed class GetReminderSettingsHandler(IUserContext user, IReminderStore store, IPushSender sender)
{
    public async Task<Result<ReminderSettingsView>> HandleAsync(CancellationToken cancellationToken)
    {
        var state = await store.GetAsync(user.UserId, cancellationToken);
        if (!state.IsSuccess) return Result.Failure<ReminderSettingsView>(state.Error!);

        var settings = state.Value.Settings ?? new ReminderSettings(Enabled: true, ReminderRules.DefaultTime);
        return Result.Success(new ReminderSettingsView(
            settings.Enabled,
            settings.Time.ToString(ReminderSettingsInput.TimeFormat, CultureInfo.InvariantCulture),
            settings.MonthEnabled,
            settings.MarketEnabled,
            settings.SpendingEnabled,
            settings.GoalEnabled,
            settings.WeekSummaryEnabled,
            settings.MonthSummaryEnabled,
            settings.LimitEnabled,
            state.Value.Devices,
            sender.IsConfigured ? sender.PublicKey : null));
    }
}

/// <summary>Ligar e desligar cada aviso e mudar a hora do "lançar o dia" (vale para todos os aparelhos).</summary>
public sealed class SaveReminderSettingsHandler(
    IValidator<ReminderSettingsInput> validator, IUserContext user, IReminderStore store)
{
    public async Task<Result<Unit>> HandleAsync(ReminderSettingsInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);

        var validation = await validator.ValidateAsync(input, cancellationToken);
        if (!validation.IsValid || !ReminderSettingsInput.TryParseTime(input.Time, out var time))
        {
            return Result.Failure<Unit>(ValidationErrors.From(validation));
        }

        var current = await CurrentAsync(input, cancellationToken);
        if (!current.IsSuccess) return Result.Failure<Unit>(current.Error!);

        var settings = new ReminderSettings(
            input.Enabled,
            time,
            input.MonthEnabled ?? current.Value?.MonthEnabled ?? true,
            input.MarketEnabled ?? current.Value?.MarketEnabled ?? true,
            input.SpendingEnabled ?? current.Value?.SpendingEnabled ?? true,
            input.GoalEnabled ?? current.Value?.GoalEnabled ?? true,
            input.WeekSummaryEnabled ?? current.Value?.WeekSummaryEnabled ?? true,
            input.MonthSummaryEnabled ?? current.Value?.MonthSummaryEnabled ?? true,
            input.LimitEnabled ?? current.Value?.LimitEnabled ?? true);
        return await store.SaveSettingsAsync(user.UserId, settings, cancellationToken);
    }

    /// <summary>Só lê o que está gravado se faltar algum aviso no pedido.</summary>
    private async Task<Result<ReminderSettings?>> CurrentAsync(ReminderSettingsInput input, CancellationToken cancellationToken)
    {
        if (input is
            {
                MonthEnabled: not null, MarketEnabled: not null, SpendingEnabled: not null, GoalEnabled: not null,
                WeekSummaryEnabled: not null, MonthSummaryEnabled: not null, LimitEnabled: not null,
            })
        {
            return Result.Success<ReminderSettings?>(null);
        }

        var state = await store.GetAsync(user.UserId, cancellationToken);
        return state.IsSuccess
            ? Result.Success(state.Value.Settings)
            : Result.Failure<ReminderSettings?>(state.Error!);
    }
}

/// <summary>"Ativar neste aparelho": grava a inscrição que o navegador criou (RN7, RN9).</summary>
public sealed class SavePushDeviceHandler(
    IValidator<PushDevice> validator, IUserContext user, IReminderStore store, IPushSender sender)
{
    public async Task<Result<Unit>> HandleAsync(PushDevice device, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (!sender.IsConfigured) return Result.Failure<Unit>(ReminderErrors.Unavailable);

        var validation = await validator.ValidateAsync(device, cancellationToken);
        if (!validation.IsValid) return Result.Failure<Unit>(ValidationErrors.From(validation));

        return await store.SaveDeviceAsync(user.UserId, device, cancellationToken);
    }
}

/// <summary>"Desativar neste aparelho". Idempotente: aparelho que já não existia também é sucesso.</summary>
public sealed class RemovePushDeviceHandler(IUserContext user, IReminderStore store)
{
    public async Task<Result<Unit>> HandleAsync(string? endpoint, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(endpoint) || endpoint.Length > PushEndpoints.MaxLength)
        {
            return Result.Failure<Unit>(ValidationErrors.Field("endpoint", PushDeviceValidator.UnsupportedMessage));
        }

        var removed = await store.RemoveDeviceAsync(user.UserId, endpoint, cancellationToken);
        return removed.IsSuccess ? Result.Ok() : Result.Failure<Unit>(removed.Error!);
    }
}

/// <summary>"Enviar teste" (CA6): manda já para todos os aparelhos da pessoa. Devolve quantos aceitaram.</summary>
public sealed class SendTestPushHandler(IUserContext user, IReminderStore store, IPushSender sender)
{
    public async Task<Result<int>> HandleAsync(CancellationToken cancellationToken)
    {
        if (!sender.IsConfigured) return Result.Failure<int>(ReminderErrors.Unavailable);

        var userId = user.UserId;
        var devices = await store.ListDevicesAsync(userId, cancellationToken);
        if (!devices.IsSuccess) return Result.Failure<int>(devices.Error!);
        if (devices.Value.Count == 0) return Result.Failure<int>(ReminderErrors.NoDevices);

        var message = ReminderMessages.Test();
        var delivered = 0;
        foreach (var device in devices.Value)
        {
            var outcome = await sender.SendAsync(device, message, cancellationToken);
            if (outcome == PushOutcome.Delivered) delivered++;
            // RN8: o serviço de push disse que este aparelho desistiu.
            if (outcome == PushOutcome.Gone) await store.RemoveDeviceAsync(userId, device.Endpoint, cancellationToken);
        }

        return delivered > 0 ? Result.Success(delivered) : Result.Failure<int>(ReminderErrors.NotDelivered);
    }
}
