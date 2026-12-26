using Velos.Domain.Reminders;
using Velos.Infrastructure.Persistence;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>O <see cref="ReminderJobStore"/> no banco real, no papel <c>velos_jobs</c> (ADR 0025).</summary>
public class ReminderJobStoreTests
{
    /// <summary>
    /// Um aviso novo sem função, com o nome errado ou sem permissão para o agendador falha aqui, e não na hora
    /// do aviso em produção. De madrugada nenhuma janela está aberta, então ninguém é marcado.
    /// </summary>
    [DatabaseFact]
    public async Task Every_kind_runs_its_function_and_nobody_is_due_before_dawn()
    {
        await using var db = TestDatabase.CreateContext();
        var store = new ReminderJobStore(new JobDbSession(db));
        var threeInTheMorning = new DateTimeOffset(2026, 12, 14, 6, 0, 0, TimeSpan.Zero);

        foreach (var kind in Enum.GetValues<ReminderKind>())
        {
            Assert.Empty(await store.ClaimDueAsync(kind, threeInTheMorning, default));
        }
    }
}
