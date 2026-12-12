using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Subscriptions;

namespace Velos.Application.Tests.Subscriptions;

/// <summary>Spec 027: a janela pedida ao banco (RN1, RN2, RN7) e a próxima cobrança (RN4).</summary>
public class GetSubscriptionRadarHandlerTests
{
    // 12/12/2026 ao meio-dia em São Paulo.
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 15, 0, 0, TimeSpan.Zero);

    private readonly FakeRadarStore _store = new();

    private GetSubscriptionRadarHandler HandlerOn(DateTimeOffset now) =>
        new(new FakeUserContext(), _store, new FixedTimeProvider(now));

    [Fact]
    public async Task Rn1_asks_the_last_six_months_of_the_user_from_the_jwt()
    {
        var result = await HandlerOn(Now).HandleAsync(default);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            (FakeUserContext.DefaultUserId, new RecurringWindow(new DateOnly(2026, 7, 1), new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 12)), 50),
            _store.Asked);
        Assert.Equal((6, new DateOnly(2026, 7, 1), new DateOnly(2026, 12, 12)), (result.Value.WindowMonths, result.Value.From, result.Value.Until));
    }

    [Fact]
    public async Task Today_is_the_day_in_sao_paulo()
    {
        // 01/01/2027 01:00 UTC ainda é 31/12/2026 em São Paulo.
        await HandlerOn(new DateTimeOffset(2027, 1, 1, 1, 0, 0, TimeSpan.Zero)).HandleAsync(default);

        Assert.Equal(new DateOnly(2026, 12, 31), _store.Asked!.Value.Window.Until);
        Assert.Equal(new DateOnly(2026, 7, 1), _store.Asked!.Value.Window.From);
    }

    [Theory]
    [InlineData("2026-11-05", "2026-12-05", true)]
    [InlineData("2026-11-12", "2026-12-12", false)]
    [InlineData("2026-11-20", "2026-12-20", false)]
    [InlineData("2026-10-31", "2026-11-30", true)]
    public async Task Rn4_the_next_charge_is_late_only_after_its_day(string last, string next, bool late)
    {
        _store.Result = Result.Success(new RecurringExpenses(
            [new RecurringExpense("Spotify", "Lazer", "Cartão", 2_190, 26_280, Day(last), 4)], 1, 2_190, 26_280));

        var item = Assert.Single((await HandlerOn(Now).HandleAsync(default)).Value.Items);

        Assert.Equal((Day(next), late), (item.NextChargeDate, item.IsLate));
        Assert.Equal(("Spotify", "Lazer", "Cartão", 2_190L, 26_280L, 4), (item.Description, item.CategoryName, item.AccountName, item.AmountCents, item.YearlyCents, item.Months));
    }

    [Fact]
    public async Task Rn3_the_totals_come_from_the_database_as_they_are()
    {
        _store.Result = Result.Success(new RecurringExpenses([], 60, 12_670, 152_040));

        var view = (await HandlerOn(Now).HandleAsync(default)).Value;

        Assert.Equal((60, 12_670L, 152_040L), (view.TotalCount, view.MonthlyTotalCents, view.YearlyTotalCents));
    }

    [Fact]
    public async Task A_database_failure_is_returned_as_is()
    {
        _store.Result = Result.Failure<RecurringExpenses>(new AppError("db_down", ErrorKind.Unavailable, "Fora do ar."));

        var result = await HandlerOn(Now).HandleAsync(default);

        Assert.False(result.IsSuccess);
        Assert.Equal("db_down", result.Error!.Code);
    }

    private static DateOnly Day(string text) =>
        DateOnly.ParseExact(text, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private sealed class FakeRadarStore : ISubscriptionRadarStore
    {
        public (Guid UserId, RecurringWindow Window, int MaxItems)? Asked { get; private set; }

        public Result<RecurringExpenses> Result { get; set; } = Velos.Application.Common.Result.Success(new RecurringExpenses([], 0, 0, 0));

        public Task<Result<RecurringExpenses>> FindRecurringAsync(
            Guid userId, RecurringWindow window, int maxItems, CancellationToken cancellationToken)
        {
            Asked = (userId, window, maxItems);
            return Task.FromResult(Result);
        }
    }
}
