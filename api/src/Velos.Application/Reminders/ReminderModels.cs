using Velos.Domain.Reminders;

namespace Velos.Application.Reminders;

/// <summary>
/// Preferências gravadas. Sem linha no banco, valem as do <see cref="Velos.Domain.Reminders.ReminderRules"/>.
/// <see cref="Enabled"/> e <see cref="Time"/> são do aviso "lançar o dia" (spec 018); <see cref="MonthEnabled"/>
/// e <see cref="MarketEnabled"/>, dos avisos das 15h e das 10h (spec 020); <see cref="SpendingEnabled"/> e
/// <see cref="GoalEnabled"/>, do alerta de gasto e dos avisos de meta, e <see cref="WeekSummaryEnabled"/> e
/// <see cref="MonthSummaryEnabled"/>, dos resumos (spec 024); <see cref="LimitEnabled"/>, dos avisos de limite
/// (spec 029). Todos menos o primeiro ligados por padrão.
/// </summary>
public sealed record ReminderSettings(
    bool Enabled, TimeOnly Time, bool MonthEnabled = true, bool MarketEnabled = true, bool SpendingEnabled = true,
    bool GoalEnabled = true, bool WeekSummaryEnabled = true, bool MonthSummaryEnabled = true, bool LimitEnabled = true);

/// <summary>Preferências e quantos aparelhos recebem (<see cref="Devices"/>).</summary>
public sealed record ReminderState(ReminderSettings? Settings, int Devices);

/// <summary>
/// O que a página Lembretes recebe. <see cref="Time"/> em <c>HH:mm</c>. <see cref="PublicKey"/> é a
/// chave pública VAPID em base64url (o navegador precisa dela para se inscrever); <c>null</c> quando o
/// servidor não tem chave configurada (os lembretes ficam indisponíveis).
/// </summary>
public sealed record ReminderSettingsView(
    bool Enabled, string Time, bool MonthEnabled, bool MarketEnabled, bool SpendingEnabled, bool GoalEnabled,
    bool WeekSummaryEnabled, bool MonthSummaryEnabled, bool LimitEnabled, int Devices, string? PublicKey);

/// <summary>A inscrição de push de um navegador (RFC 8030/8291): endereço e as duas chaves em base64url.</summary>
public sealed record PushDevice(string Endpoint, string P256dh, string Auth);

/// <summary>Um aparelho a receber uma notificação.</summary>
public sealed record PushTarget(Guid UserId, string Endpoint, string P256dh, string Auth);

/// <summary>
/// Quem o banco marcou para receber um aviso hoje (RN1) e quantos lançamentos fez hoje (RN5; só no
/// aviso "lançar o dia", 0 nos outros). <see cref="Goal"/>: qual aviso de meta o banco escolheu (spec 024,
/// RN3; só no <see cref="Velos.Domain.Reminders.ReminderKind.Goal"/>). <see cref="Limit"/>: perto ou passou
/// (spec 029, RN6; só no <see cref="Velos.Domain.Reminders.ReminderKind.Limit"/>).
/// </summary>
public sealed record DueReminder(Guid UserId, DateOnly LocalDate, int EntriesToday, GoalNotice? Goal = null, LimitNotice? Limit = null);

/// <summary>O que o serviço de push respondeu.</summary>
public enum PushOutcome
{
    /// <summary>Aceite pelo serviço (201).</summary>
    Delivered,

    /// <summary>A inscrição não existe mais (404/410): apagar o aparelho (RN8).</summary>
    Gone,

    /// <summary>Qualquer outra falha: registada no log, tenta-se no próximo envio.</summary>
    Failed,
}

/// <summary>Resumo de um ciclo do agendador, para o log.</summary>
public sealed record ReminderRunSummary(int Users, int Delivered, int Gone, int Failed)
{
    public static readonly ReminderRunSummary Empty = new(0, 0, 0, 0);
}
