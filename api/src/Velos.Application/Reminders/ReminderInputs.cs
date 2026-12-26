using System.Globalization;
using FluentValidation;
using Velos.Domain.Reminders;

namespace Velos.Application.Reminders;

/// <summary>
/// Hora em <c>HH:mm</c>, horário de Brasília (RN3). Os avisos das 15h e das 10h (spec 020), o alerta de
/// gasto, os avisos de meta, os resumos (spec 024) e os avisos de limite (spec 029) que não vierem (um app aberto numa versão anterior) ficam
/// como estavam: nunca se religa o que a pessoa desligou.
/// </summary>
public sealed record ReminderSettingsInput(
    bool Enabled, string? Time, bool? MonthEnabled = null, bool? MarketEnabled = null, bool? SpendingEnabled = null,
    bool? GoalEnabled = null, bool? WeekSummaryEnabled = null, bool? MonthSummaryEnabled = null, bool? LimitEnabled = null)
{
    internal const string TimeFormat = "HH:mm";

    internal static bool TryParseTime(string? value, out TimeOnly time) =>
        TimeOnly.TryParseExact(value, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
}

/// <summary>RN3 com a MESMA mensagem do Zod do front (<c>web/src/lib/validations/reminders.ts</c>).</summary>
public sealed class ReminderSettingsInputValidator : AbstractValidator<ReminderSettingsInput>
{
    public const string TimeMessage = "Escolha um horário entre 08:00 e 21:30";

    public ReminderSettingsInputValidator()
    {
        RuleFor(input => input.Time)
            .Must(value => ReminderSettingsInput.TryParseTime(value, out var time) && ReminderRules.IsValidTime(time))
            .WithMessage(TimeMessage);
    }
}

/// <summary>RN9: endereço de serviço de push conhecido e chaves com o tamanho certo.</summary>
public sealed class PushDeviceValidator : AbstractValidator<PushDevice>
{
    public const string UnsupportedMessage = "Este navegador não é suportado para lembretes";

    public PushDeviceValidator()
    {
        RuleFor(device => device.Endpoint).Must(PushEndpoints.IsAllowed).WithMessage(UnsupportedMessage);
        RuleFor(device => device.P256dh).Must(PushEndpoints.IsValidPublicKey).WithMessage(UnsupportedMessage);
        RuleFor(device => device.Auth).Must(PushEndpoints.IsValidAuthSecret).WithMessage(UnsupportedMessage);
    }
}
