using Velos.Application.Reminders;
using Velos.Domain.Reminders;

namespace Velos.Application.Abstractions;

/// <summary>
/// O agendador (ADR 0025), pelo papel <c>velos_jobs</c>: só as funções que decidem e marcam cada aviso, nunca as tabelas.
/// Falha de banco lança: o ciclo é registado e o seguinte tenta de novo.
/// </summary>
public interface IReminderJobStore
{
    /// <summary>RN1: quem volta já está marcado como enviado hoje, para este tipo de aviso.</summary>
    Task<IReadOnlyList<DueReminder>> ClaimDueAsync(ReminderKind kind, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<PushTarget>> TargetsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>RN8: o serviço de push deu a inscrição como expirada.</summary>
    Task ForgetAsync(string endpoint, CancellationToken cancellationToken);
}
