using Velos.Application.Common;
using Velos.Application.Dashboard;

namespace Velos.Application.Tests.Dashboard;

/// <summary>
/// A tela "Resumo da semana" (spec 024, parte c: RN4, RN7, CA3): a semana padrão, a validação do início
/// e o repasse dos números somados no banco.
/// </summary>
public class GetWeekSummaryHandlerTests
{
    // 10/12/2026 (quinta), 12h em São Paulo: a semana atual começa em 07/12, a passada em 30/11.
    private static readonly DateTimeOffset Thursday = new(2026, 12, 10, 15, 0, 0, TimeSpan.Zero);

    private readonly FakeDashboardStore _store = new();

    private GetWeekSummaryHandler Handler(DateTimeOffset now) => new(new FakeUserContext(), _store, new FixedTimeProvider(now));

    /// <summary>Decisão 5 do plano: sem início, a semana passada (a mesma da notificação).</summary>
    [Fact]
    public async Task Without_start_it_is_last_week_with_the_numbers_from_the_database()
    {
        _store.Week = new WeekTotals(300_000, 25_580, 274_420, HasEntries: true, PreviousExpenseCents: 30_000);
        _store.WeekCategories = [new CategorySpending(null, null, null, null, 12_000)];

        var result = await Handler(Thursday).HandleAsync(null, default);

        Assert.Equal(
            new WeekSummary("2026-11-30", "2026-12-06", IsCurrentWeek: false, 300_000, 25_580, 274_420, HasEntries: true,
                _store.WeekCategories, PreviousExpenseCents: 30_000),
            result.Value);
        Assert.Equal(["week:2026-11-30..2026-12-06", "week-categories:2026-11-30..2026-12-06:3"], _store.Calls);
        Assert.All(_store.UserIds, id => Assert.Equal(FakeUserContext.DefaultUserId, id));
    }

    /// <summary>Segunda 01:00 UTC ainda é domingo em São Paulo: a semana atual é a que começou 6 dias antes.</summary>
    [Fact]
    public async Task The_week_is_the_one_of_sao_paulo()
    {
        var sundayNightInSaoPaulo = new DateTimeOffset(2026, 12, 14, 1, 0, 0, TimeSpan.Zero);

        await Handler(sundayNightInSaoPaulo).HandleAsync(null, default);

        Assert.Equal("week:2026-11-30..2026-12-06", _store.Calls[0]);
    }

    /// <summary>"Esta semana (até hoje)": uma parcela de sábado ou domingo ainda não entra na conta.</summary>
    [Fact]
    public async Task The_current_week_is_allowed_marked_as_such_and_summed_only_up_to_today()
    {
        var result = await Handler(Thursday).HandleAsync("2026-12-07", default);

        Assert.True(result.Value!.IsCurrentWeek);
        Assert.Equal("2026-12-13", result.Value.End);
        Assert.Equal("week:2026-12-07..2026-12-10", _store.Calls[0]);
    }

    /// <summary>Semana sem lançamento: nem se pedem as categorias.</summary>
    [Fact]
    public async Task A_week_without_entries_does_not_ask_for_the_categories()
    {
        var result = await Handler(Thursday).HandleAsync("2026-11-23", default);

        Assert.False(result.Value!.HasEntries);
        Assert.Empty(result.Value.Categories);
        Assert.Equal(["week:2026-11-23..2026-11-29"], _store.Calls);
    }

    [Theory]
    [InlineData("2026-12-08")]   // terça
    [InlineData("2026-12-14")]   // a próxima segunda: futuro
    [InlineData("1999-12-27")]   // antes de 2000
    [InlineData("30/11/2026")]
    [InlineData("2026-11-30T00:00")]
    public async Task An_invalid_start_is_refused_without_touching_the_database(string start)
    {
        var result = await Handler(Thursday).HandleAsync(start, default);

        Assert.Equal("validation_failed", result.Error!.Code);
        Assert.Empty(_store.Calls);
    }

    [Fact]
    public async Task Database_failure_is_passed_through()
    {
        _store.Failure = CommonErrors.DatabaseUnavailable;

        var result = await Handler(Thursday).HandleAsync(null, default);

        Assert.Equal(CommonErrors.DatabaseUnavailable, result.Error);
    }
}
