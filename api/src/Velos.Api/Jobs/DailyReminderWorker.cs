using Velos.Application.Reminders;
using Velos.Infrastructure.Push;

namespace Velos.Api.Jobs;

/// <summary>
/// O agendador do lembrete diário (spec 018, ADR 0025): a cada minuto, um ciclo do
/// <see cref="DailyReminderJob"/> num escopo novo. Um erro num ciclo é registado e o seguinte tenta
/// de novo; quem já foi marcado como enviado hoje não volta (RN1). Erros de aparelhos chegam juntos,
/// num <see cref="AggregateException"/>, depois de todos tentados. Sem chave VAPID, não corre.
/// </summary>
internal sealed partial class DailyReminderWorker(
    IServiceScopeFactory scopes, VapidKeys vapid, ILogger<DailyReminderWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // As chaves (singleton), não o IPushSender: este é um HttpClient tipado, que não deve viver
        // preso a um serviço que dura o processo inteiro.
        if (!vapid.IsConfigured)
        {
            LogDisabled(logger);
            return;
        }

        using var timer = new PeriodicTimer(Interval);
        do
        {
            await RunCycleAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunCycleAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var job = scope.ServiceProvider.GetRequiredService<DailyReminderJob>();
            var summary = await job.RunOnceAsync(stoppingToken);
            if (summary.Users > 0)
            {
                LogCycle(logger, summary.Users, summary.Delivered, summary.Gone, summary.Failed);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // A API está a parar.
        }
#pragma warning disable CA1031 // Qualquer falha de um ciclo é registada; o próximo tenta de novo.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailed(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Lembretes desligados: sem Push:PrivateKey")]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Lembretes: {Users} pessoas, {Delivered} entregues, {Gone} aparelhos expirados, {Failed} falhas")]
    private static partial void LogCycle(ILogger logger, int users, int delivered, int gone, int failed);

    [LoggerMessage(Level = LogLevel.Error, Message = "Ciclo dos lembretes falhou")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
