using Velos.Domain.Indicators;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Reminders;
using Velos.Domain.Reminders;

namespace Velos.Application.Tests.Reminders;

internal sealed class FakeReminderStore : IReminderStore
{
    public ReminderSettings? Settings { get; set; }

    public List<PushTarget> Devices { get; } = [];

    public List<string> Removed { get; } = [];

    public Task<Result<ReminderState>> GetAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success(new ReminderState(Settings, Devices.Count(device => device.UserId == userId))));

    public Task<Result<Unit>> SaveSettingsAsync(Guid userId, ReminderSettings settings, CancellationToken cancellationToken)
    {
        Settings = settings;
        return Task.FromResult(Result.Ok());
    }

    public Task<Result<Unit>> SaveDeviceAsync(Guid userId, PushDevice device, CancellationToken cancellationToken)
    {
        Devices.RemoveAll(existing => existing.Endpoint == device.Endpoint);
        Devices.Add(new PushTarget(userId, device.Endpoint, device.P256dh, device.Auth));
        Settings ??= new ReminderSettings(true, ReminderRules.DefaultTime);
        return Task.FromResult(Result.Ok());
    }

    public Task<Result<bool>> RemoveDeviceAsync(Guid userId, string endpoint, CancellationToken cancellationToken)
    {
        Removed.Add(endpoint);
        var removed = Devices.RemoveAll(device => device.UserId == userId && device.Endpoint == endpoint) > 0;
        return Task.FromResult(Result.Success(removed));
    }

    public Task<Result<IReadOnlyList<PushTarget>>> ListDevicesAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success<IReadOnlyList<PushTarget>>(Devices.Where(device => device.UserId == userId).ToList()));
}

internal sealed class FakeReminderJobStore : IReminderJobStore
{
    /// <summary>Quem está para receber o "lançar o dia" (spec 018).</summary>
    public List<DueReminder> Due { get; } = [];

    /// <summary>Spec 020: os avisos das 15h e das 10h.</summary>
    public List<DueReminder> MonthDue { get; } = [];

    public List<DueReminder> MarketDue { get; } = [];

    /// <summary>Spec 024: o alerta de gasto.</summary>
    public List<DueReminder> SpendingDue { get; } = [];

    /// <summary>Spec 024: os avisos de meta.</summary>
    public List<DueReminder> GoalDue { get; } = [];

    /// <summary>Spec 024: os resumos da semana e do mês.</summary>
    public List<DueReminder> WeekSummaryDue { get; } = [];

    public List<DueReminder> MonthSummaryDue { get; } = [];

    /// <summary>Spec 029: os avisos de limite.</summary>
    public List<DueReminder> LimitDue { get; } = [];

    public List<ReminderKind> ClaimedKinds { get; } = [];

    /// <summary>Tipos cuja marcação falha (função em falta, banco fora).</summary>
    public HashSet<ReminderKind> FailingClaims { get; } = [];

    public List<PushTarget> Targets { get; } = [];

    public List<string> Forgotten { get; } = [];

    public DateTimeOffset? ClaimedAt { get; private set; }

    public Task<IReadOnlyList<DueReminder>> ClaimDueAsync(ReminderKind kind, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ClaimedAt = now;
        ClaimedKinds.Add(kind);
        if (FailingClaims.Contains(kind)) throw new InvalidOperationException($"claim {kind} falhou");
        var due = kind switch
        {
            ReminderKind.Month => MonthDue,
            ReminderKind.Market => MarketDue,
            ReminderKind.Spending => SpendingDue,
            ReminderKind.Goal => GoalDue,
            ReminderKind.WeekSummary => WeekSummaryDue,
            ReminderKind.MonthSummary => MonthSummaryDue,
            ReminderKind.Limit => LimitDue,
            _ => Due,
        };
        return Task.FromResult<IReadOnlyList<DueReminder>>(due);
    }

    public Task<IReadOnlyList<PushTarget>> TargetsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PushTarget>>(Targets.Where(target => userIds.Contains(target.UserId)).ToList());

    public Task ForgetAsync(string endpoint, CancellationToken cancellationToken)
    {
        Forgotten.Add(endpoint);
        return Task.CompletedTask;
    }
}

internal sealed class FakePushSender : IPushSender
{
    public bool IsConfigured { get; set; } = true;

    public string? PublicKey => IsConfigured ? "BPUBLICA" : null;

    /// <summary>Resposta por endereço; o padrão é entregue.</summary>
    public Dictionary<string, PushOutcome> Outcomes { get; } = [];

    public List<(PushTarget Target, ReminderMessage Message)> Sent { get; } = [];

    /// <summary>Endereços cujo envio lança uma exceção (falha que o sender não previu).</summary>
    public HashSet<string> Throws { get; } = [];

    public Task<PushOutcome> SendAsync(PushTarget target, ReminderMessage message, CancellationToken cancellationToken)
    {
        Sent.Add((target, message));
        if (Throws.Contains(target.Endpoint)) throw new InvalidOperationException("falha inesperada");
        return Task.FromResult(Outcomes.GetValueOrDefault(target.Endpoint, PushOutcome.Delivered));
    }
}

internal static class PushSamples
{
    public const string AppleEndpoint = "https://web.push.apple.com/QGuQyavXutnMrd2yTkNoLnobO2BJ2tWlU2O7xhBcWpUj";

    public const string ChromeEndpoint = "https://fcm.googleapis.com/fcm/send/dOFHnVjhxi0:APA91bH";

    // As chaves do navegador do exemplo do RFC 8291.
    public const string P256dh = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";

    public const string Auth = "BTBZMqHH6r4Tts7J_aSIgg";

    public static PushDevice Device(string endpoint = AppleEndpoint) => new(endpoint, P256dh, Auth);

    public static PushTarget Target(Guid userId, string endpoint = AppleEndpoint) => new(userId, endpoint, P256dh, Auth);
}

internal sealed class FakeIndicatorsProvider : IIndicatorsProvider
{
    public List<Indicator> Items { get; } = [];

    public int Calls { get; private set; }

    public bool Throws { get; set; }

    public Task<IReadOnlyList<Indicator>> GetAsync(CancellationToken cancellationToken)
    {
        Calls++;
        if (Throws) throw new InvalidOperationException("indicadores falharam");
        return Task.FromResult<IReadOnlyList<Indicator>>(Items);
    }
}
