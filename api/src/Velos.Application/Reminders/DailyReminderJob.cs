using Velos.Application.Abstractions;
using Velos.Domain.Reminders;

namespace Velos.Application.Reminders;

/// <summary>
/// Um ciclo do agendador (ADR 0025): o banco marca e devolve quem deve receber o lembrete agora
/// (RN1, RN2), e cada aparelho dessas pessoas recebe a frase do dia (RN4–RN6). Um aparelho que
/// falha não para os outros; um que o serviço deu como expirado é apagado (RN8).
/// </summary>
public sealed class DailyReminderJob(IReminderJobStore store, IPushSender sender, TimeProvider time)
{
    public async Task<ReminderRunSummary> RunOnceAsync(CancellationToken cancellationToken)
    {
        if (!sender.IsConfigured) return ReminderRunSummary.Empty;

        var due = await store.ClaimDueAsync(time.GetUtcNow(), cancellationToken);
        if (due.Count == 0) return ReminderRunSummary.Empty;

        var byUser = due.ToDictionary(reminder => reminder.UserId);
        var targets = await store.TargetsAsync(byUser.Keys, cancellationToken);

        int delivered = 0, gone = 0, failed = 0;
        List<Exception>? errors = null;
        foreach (var target in targets)
        {
            if (!byUser.TryGetValue(target.UserId, out var reminder)) continue;

            // Quem foi marcado já não volta hoje (RN1): um erro num aparelho não pode deixar os
            // seguintes sem lembrete. Os erros sobem juntos no fim, para o log.
            try
            {
                var message = ReminderMessages.Daily(reminder.LocalDate, reminder.EntriesToday);
                switch (await sender.SendAsync(target, message, cancellationToken))
                {
                    case PushOutcome.Delivered:
                        delivered++;
                        break;
                    case PushOutcome.Gone:
                        gone++;
                        await store.ForgetAsync(target.Endpoint, cancellationToken);
                        break;
                    default:
                        failed++;
                        break;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failed++;
                (errors ??= []).Add(exception);
            }
        }

        var summary = new ReminderRunSummary(due.Count, delivered, gone, failed);
        if (errors is not null)
        {
            throw new AggregateException(
                $"Lembretes: {summary.Users} pessoas, {delivered} entregues, {gone} expirados, {failed} falhas", errors);
        }

        return summary;
    }
}
