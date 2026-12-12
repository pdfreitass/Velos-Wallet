using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Dashboard;

namespace Velos.Application.Tests.Dashboard;

/// <summary>Início (spec 005): mês padrão em São Paulo, mês inválido e repasse dos números do store.</summary>
public class GetDashboardHandlerTests
{
    // 10/12/2026 (quinta), 12h em São Paulo.
    private static readonly DateTimeOffset Thursday = new(2026, 12, 10, 15, 0, 0, TimeSpan.Zero);

    private readonly FakeDashboardStore _store = new();

    private GetDashboardHandler Handler(DateTimeOffset now) => new(new FakeUserContext(), _store, new FixedTimeProvider(now));

    [Fact]
    public async Task Without_month_uses_the_current_month_in_sao_paulo_and_passes_the_numbers_through()
    {
        _store.Balances = new BalanceTotals(2, 1, 1_250_000, 64_090);
        _store.Month = new MonthResult(300_000, 25_580, 274_420);
        _store.Spending = [new CategorySpending(null, null, null, null, 12_000)];

        // 01/11 às 02:00 UTC = 31/10 às 23:00 em São Paulo.
        var result = await Handler(new DateTimeOffset(2026, 11, 1, 2, 0, 0, TimeSpan.Zero)).HandleAsync(null, default);

        Assert.Equal(
            new DashboardSummary("2026-10", 2, 1, 1_250_000, 64_090, 300_000, 25_580, 274_420, _store.Spending),
            result.Value);
        Assert.Equal(["balances", "month:2026-10-01", "spending:2026-10-01"], _store.Calls);
        Assert.All(_store.UserIds, id => Assert.Equal(FakeUserContext.DefaultUserId, id));
    }

    /// <summary>Spec 024 (c), RN7: num mês que já fechou, as despesas do mês anterior, para a comparação.</summary>
    [Fact]
    public async Task A_closed_month_brings_the_expenses_of_the_month_before()
    {
        _store.MonthExpenses[new DateOnly(2026, 10, 1)] = 180_000;

        var result = await Handler(Thursday).HandleAsync("2026-11", default);

        Assert.Equal(new PreviousMonth("2026-10", 180_000), result.Value!.PreviousMonth);
        Assert.Contains("month-expense:2026-10-01", _store.Calls);
    }

    /// <summary>RN7: sem lançamento no mês anterior, não há comparação.</summary>
    [Fact]
    public async Task Without_entries_in_the_month_before_there_is_no_comparison()
    {
        var result = await Handler(Thursday).HandleAsync("2026-11", default);

        Assert.Null(result.Value!.PreviousMonth);
    }

    /// <summary>Decisão 2 do plano: o mês corrente (e um futuro) não compara; nem se pergunta ao banco.</summary>
    [Theory]
    [InlineData("2026-12")]
    [InlineData("2027-01")]
    public async Task The_current_month_has_no_comparison(string month)
    {
        _store.MonthExpenses[new DateOnly(2026, 11, 1)] = 180_000;

        var result = await Handler(Thursday).HandleAsync(month, default);

        Assert.Null(result.Value!.PreviousMonth);
        Assert.DoesNotContain(_store.Calls, call => call.StartsWith("month-expense", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("2026-13")]
    [InlineData("10-2026")]
    [InlineData("2101-01")]
    public async Task Invalid_month_is_refused_without_touching_the_database(string month)
    {
        var result = await Handler(DateTimeOffset.UtcNow).HandleAsync(month, default);

        Assert.Equal("validation_failed", result.Error!.Code);
        Assert.Empty(_store.Calls);
    }

    [Fact]
    public async Task Database_failure_is_passed_through()
    {
        _store.Failure = CommonErrors.DatabaseUnavailable;

        var result = await Handler(DateTimeOffset.UtcNow).HandleAsync("2026-10", default);

        Assert.Equal(CommonErrors.DatabaseUnavailable, result.Error);
    }
}
