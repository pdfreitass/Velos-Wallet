using Velos.Application.Abstractions;
using Velos.Domain.Reminders;
using Velos.Domain.Transactions;

namespace Velos.Application.Reminders;

/// <summary>
/// Um ciclo do agendador (ADR 0025): para cada aviso (spec 020: mercado, mês, lançar o dia; spec 024: o
/// alerta de gasto, antes do aviso do mês, os de meta, ao meio-dia, e os resumos da semana e do mês, às
/// 8h), o banco marca e devolve quem deve
/// recebê-lo agora (RN1, RN2), e cada aparelho dessas pessoas recebe o texto (RN4–RN6). Um aparelho que falha
/// não para os outros; um que o serviço deu como expirado é apagado (RN8). Se algum deu erro, o ciclo termina
/// com todos tentados e lança um <see cref="AggregateException"/> com os erros.
/// </summary>
public sealed class DailyReminderJob(
    IReminderJobStore store, IPushSender sender, IIndicatorsProvider indicators, TimeProvider time)
{
    public async Task<ReminderRunSummary> RunOnceAsync(CancellationToken cancellationToken)
    {
        if (!sender.IsConfigured) return ReminderRunSummary.Empty;

        var now = time.GetUtcNow();
        var cycle = new Cycle();
        // Cada aviso à parte: um erro no do mercado (Banco Central, função do banco) não pode deixar
        // ninguém sem o das 15h nem o da noite.
        await IsolatedAsync(() => RunMarketAsync(now, cycle, cancellationToken), cycle);
        // Spec 024, RN2: antes do das 15h. Quem recebe o alerta sai marcado também para o das 15h (0026).
        await IsolatedAsync(() => RunSpendingAsync(now, cycle, cancellationToken), cycle);
        await IsolatedAsync(() => RunAsync(
            ReminderKind.Month, now, due => ReminderMessages.Month(due.LocalDate), cycle, cancellationToken), cycle);
        await IsolatedAsync(() => RunGoalAsync(now, cycle, cancellationToken), cycle);
        await IsolatedAsync(() => RunWeekSummaryAsync(now, cycle, cancellationToken), cycle);
        await IsolatedAsync(() => RunMonthSummaryAsync(now, cycle, cancellationToken), cycle);
        await IsolatedAsync(() => RunAsync(
            ReminderKind.Day, now, due => ReminderMessages.Daily(due.LocalDate, due.EntriesToday), cycle, cancellationToken), cycle);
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
    private async Task RunMarketAsync(DateTimeOffset now, Cycle cycle, CancellationToken cancellationToken)
    {
        if (!ReminderRules.IsMarketWindow(TimeZoneInfo.ConvertTime(now, TransactionRules.SaoPaulo).DateTime)) return;

        var message = ReminderMessages.Market(await indicators.GetAsync(cancellationToken));
        if (message is null) return;
        await RunAsync(ReminderKind.Market, now, _ => message, cycle, cancellationToken);
    }

    /// <summary>Fora das 15h–18h nem vai ao banco: o claim soma as despesas de quem pode receber.</summary>
    private Task RunSpendingAsync(DateTimeOffset now, Cycle cycle, CancellationToken cancellationToken) =>
        ReminderRules.IsAfternoonWindow(TimeZoneInfo.ConvertTime(now, TransactionRules.SaoPaulo).DateTime)
            ? RunAsync(ReminderKind.Spending, now, due => ReminderMessages.Spending(due.LocalDate), cycle, cancellationToken)
            : Task.CompletedTask;

    /// <summary>Spec 024, RN3: fora das 12h–14h nem vai ao banco (o claim soma os aportes).</summary>
    private Task RunGoalAsync(DateTimeOffset now, Cycle cycle, CancellationToken cancellationToken) =>
        ReminderRules.IsLunchWindow(TimeZoneInfo.ConvertTime(now, TransactionRules.SaoPaulo).DateTime)
            ? RunAsync(ReminderKind.Goal, now, GoalMessage, cycle, cancellationToken)
            : Task.CompletedTask;

    /// <summary>Spec 024, RN4: só na segunda, das 8h às 10h; nos outros minutos nem vai ao banco.</summary>
    private Task RunWeekSummaryAsync(DateTimeOffset now, Cycle cycle, CancellationToken cancellationToken) =>
        ReminderRules.IsWeekSummaryTime(TimeZoneInfo.ConvertTime(now, TransactionRules.SaoPaulo).DateTime)
            ? RunAsync(ReminderKind.WeekSummary, now, due => ReminderMessages.WeekSummary(due.LocalDate), cycle, cancellationToken)
            : Task.CompletedTask;

    /// <summary>Spec 024, RN5: só no dia 1, das 8h às 10h.</summary>
    private Task RunMonthSummaryAsync(DateTimeOffset now, Cycle cycle, CancellationToken cancellationToken) =>
        ReminderRules.IsMonthSummaryTime(TimeZoneInfo.ConvertTime(now, TransactionRules.SaoPaulo).DateTime)
            ? RunAsync(ReminderKind.MonthSummary, now, due => ReminderMessages.MonthSummary(due.LocalDate), cycle, cancellationToken)
            : Task.CompletedTask;

    /// <summary>O texto do tipo que o banco escolheu; sem o tipo é um erro, nunca um texto trocado.</summary>
    private static ReminderMessage GoalMessage(DueReminder due) =>
        due.Goal is { } notice
            ? ReminderMessages.Goal(notice, due.LocalDate)
            : throw new InvalidOperationException("Aviso de meta sem o tipo.");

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

    /// <summary>As contas de um ciclo, somadas pelos três avisos.</summary>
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
