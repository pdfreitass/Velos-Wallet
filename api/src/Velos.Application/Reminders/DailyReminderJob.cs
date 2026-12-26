using Velos.Application.Abstractions;
using Velos.Domain.Reminders;
using Velos.Domain.Transactions;

namespace Velos.Application.Reminders;

/// <summary>
/// Um ciclo do agendador (ADR 0025): para cada aviso (o do mercado e os de <see cref="Notices"/>), o banco
/// marca e devolve quem deve recebê-lo agora (RN1, RN2), e cada aparelho dessas pessoas recebe o texto
/// (RN4–RN6). Um aparelho que falha não para os outros; um que o serviço deu como expirado é apagado (RN8).
/// Se algum deu erro, o ciclo termina com todos tentados e lança um <see cref="AggregateException"/> com os
/// erros.
/// </summary>
public sealed class DailyReminderJob(
    IReminderJobStore store, IPushSender sender, IIndicatorsProvider indicators, TimeProvider time)
{
    /// <summary>
    /// Os avisos que só dependem do banco, na ordem em que são tentados. O alerta de gasto vem antes do das
    /// 15h: quem o recebe sai marcado também para o das 15h (0026).
    /// </summary>
    private static readonly Notice[] Notices =
    [
        new(ReminderKind.Spending, ReminderRules.IsAfternoonWindow, due => ReminderMessages.Spending(due.LocalDate)),
        new(ReminderKind.Month, AnyTime, due => ReminderMessages.Month(due.LocalDate)),
        new(ReminderKind.Goal, ReminderRules.IsLunchWindow, GoalMessage),
        new(ReminderKind.WeekSummary, ReminderRules.IsWeekSummaryTime, due => ReminderMessages.WeekSummary(due.LocalDate)),
        new(ReminderKind.MonthSummary, ReminderRules.IsMonthSummaryTime, due => ReminderMessages.MonthSummary(due.LocalDate)),
        new(ReminderKind.Limit, ReminderRules.IsEveningWindow, LimitMessage),
        new(ReminderKind.Day, AnyTime, due => ReminderMessages.Daily(due.LocalDate, due.EntriesToday)),
    ];

    public async Task<ReminderRunSummary> RunOnceAsync(CancellationToken cancellationToken)
    {
        if (!sender.IsConfigured) return ReminderRunSummary.Empty;

        var now = time.GetUtcNow();
        var local = TimeZoneInfo.ConvertTime(now, TransactionRules.SaoPaulo).DateTime;
        var cycle = new Cycle();
        // Cada aviso à parte: um erro no do mercado (Banco Central, função do banco) não pode deixar
        // ninguém sem o das 15h nem o da noite.
        await IsolatedAsync(() => RunMarketAsync(now, local, cycle, cancellationToken), cycle);
        foreach (var notice in Notices.Where(notice => notice.IsOpen(local)))
        {
            await IsolatedAsync(() => RunAsync(notice.Kind, now, notice.MessageFor, cycle, cancellationToken), cycle);
        }

        return cycle.Finish();
    }

    private static async Task IsolatedAsync(Func<Task> run, Cycle cycle)
    {
        try
        {
            await run();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            cycle.Errors.Add(exception);
        }
    }

    /// <summary>
    /// RN3 da spec 020: sem indicadores, ninguém é marcado (o aviso pode sair no minuto seguinte, se o
    /// Banco Central voltar). Fora da janela, nem se vai ao Banco Central.
    /// </summary>
    private async Task RunMarketAsync(DateTimeOffset now, DateTime local, Cycle cycle, CancellationToken cancellationToken)
    {
        if (!ReminderRules.IsMarketWindow(local)) return;

        var message = ReminderMessages.Market(await indicators.GetAsync(cancellationToken));
        if (message is null) return;
        await RunAsync(ReminderKind.Market, now, _ => message, cycle, cancellationToken);
    }

    /// <summary>A janela destes está só na função do banco: a pergunta é barata.</summary>
    private static bool AnyTime(DateTime local) => true;

    /// <summary>O texto do tipo que o banco escolheu; sem o tipo é um erro, nunca um texto trocado.</summary>
    private static ReminderMessage GoalMessage(DueReminder due) =>
        due.Goal is { } notice
            ? ReminderMessages.Goal(notice, due.LocalDate)
            : throw new InvalidOperationException("Aviso de meta sem o tipo.");

    private static ReminderMessage LimitMessage(DueReminder due) =>
        due.Limit is { } notice
            ? ReminderMessages.Limit(notice, due.LocalDate)
            : throw new InvalidOperationException("Aviso de limite sem o tipo.");

    private async Task RunAsync(
        ReminderKind kind, DateTimeOffset now, Func<DueReminder, ReminderMessage> messageFor, Cycle cycle,
        CancellationToken cancellationToken)
    {
        var due = await store.ClaimDueAsync(kind, now, cancellationToken);
        if (due.Count == 0) return;

        cycle.Users += due.Count;
        var byUser = due.ToDictionary(reminder => reminder.UserId);
        var targets = await store.TargetsAsync(byUser.Keys, cancellationToken);

        foreach (var target in targets)
        {
            if (!byUser.TryGetValue(target.UserId, out var reminder)) continue;

            // Quem foi marcado já não volta hoje (RN1): um erro num aparelho não pode deixar os
            // seguintes sem aviso. Os erros sobem juntos no fim, para o log.
            try
            {
                await SendAsync(target, messageFor(reminder), cycle, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                cycle.Failed++;
                cycle.Errors.Add(exception);
            }
        }
    }

    private async Task SendAsync(PushTarget target, ReminderMessage message, Cycle cycle, CancellationToken cancellationToken)
    {
        switch (await sender.SendAsync(target, message, cancellationToken))
        {
            case PushOutcome.Delivered:
                cycle.Delivered++;
                break;
            case PushOutcome.Gone:
                cycle.Gone++;
                await store.ForgetAsync(target.Endpoint, cancellationToken);
                break;
            default:
                cycle.Failed++;
                break;
        }
    }

    /// <summary>
    /// <see cref="IsOpen"/> repete a janela da função do banco. Quem decide é o banco; isto só evita a chamada
    /// (e as somas) no resto do dia.
    /// </summary>
    private sealed record Notice(ReminderKind Kind, Func<DateTime, bool> IsOpen, Func<DueReminder, ReminderMessage> MessageFor);

    /// <summary>As contas de um ciclo, somadas por todos os avisos.</summary>
    private sealed class Cycle
    {
        public int Users { get; set; }

        public int Delivered { get; set; }

        public int Gone { get; set; }

        public int Failed { get; set; }

        public List<Exception> Errors { get; } = [];

        public ReminderRunSummary Finish()
        {
            var summary = new ReminderRunSummary(Users, Delivered, Gone, Failed);
            if (Errors.Count == 0) return summary;

            throw new AggregateException(
                $"Lembretes: {Users} pessoas, {Delivered} entregues, {Gone} expirados, {Failed} falhas", Errors);
        }
    }
}
