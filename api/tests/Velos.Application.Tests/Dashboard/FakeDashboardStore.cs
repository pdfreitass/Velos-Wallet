using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Dashboard;

namespace Velos.Application.Tests.Dashboard;

/// <summary>O <see cref="IDashboardStore"/> em memória: grava cada chamada e o userId que recebeu.</summary>
internal sealed class FakeDashboardStore : IDashboardStore
{
    public BalanceTotals Balances { get; set; } = new(0, 0, 0, 0);

    public MonthResult Month { get; set; } = new(0, 0, 0);

    public IReadOnlyList<CategorySpending> Spending { get; set; } = [];

    /// <summary>Spec 024 (c): as despesas de cada mês com lançamento; um mês fora daqui não teve nenhum.</summary>
    public Dictionary<DateOnly, long> MonthExpenses { get; } = [];

    public WeekTotals Week { get; set; } = new(0, 0, 0, HasEntries: false, PreviousExpenseCents: null);

    public IReadOnlyList<CategorySpending> WeekCategories { get; set; } = [];

    public AppError? Failure { get; set; }

    public List<string> Calls { get; } = [];

    public List<Guid> UserIds { get; } = [];

    public Task<Result<BalanceTotals>> GetBalancesAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Track(userId, "balances", Balances));

    public Task<Result<MonthResult>> GetMonthResultAsync(Guid userId, DateOnly monthStart, CancellationToken cancellationToken) =>
        Task.FromResult(Track(userId, $"month:{monthStart:yyyy-MM-dd}", Month));

    public Task<Result<IReadOnlyList<CategorySpending>>> GetCategorySpendingAsync(
        Guid userId, DateOnly monthStart, CancellationToken cancellationToken) =>
        Task.FromResult(Track(userId, $"spending:{monthStart:yyyy-MM-dd}", Spending));

    public Task<Result<long?>> GetMonthExpenseAsync(Guid userId, DateOnly monthStart, CancellationToken cancellationToken) =>
        Task.FromResult(Track(userId, $"month-expense:{monthStart:yyyy-MM-dd}",
            MonthExpenses.TryGetValue(monthStart, out var cents) ? cents : (long?)null));

    public Task<Result<WeekTotals>> GetWeekTotalsAsync(
        Guid userId, DateOnly weekStart, DateOnly until, CancellationToken cancellationToken) =>
        Task.FromResult(Track(userId, $"week:{weekStart:yyyy-MM-dd}..{until:yyyy-MM-dd}", Week));

    public Task<Result<IReadOnlyList<CategorySpending>>> GetWeekTopCategoriesAsync(
        Guid userId, DateOnly weekStart, DateOnly until, int limit, CancellationToken cancellationToken) =>
        Task.FromResult(Track(userId, $"week-categories:{weekStart:yyyy-MM-dd}..{until:yyyy-MM-dd}:{limit}", WeekCategories));

    private Result<T> Track<T>(Guid userId, string call, T value)
    {
        UserIds.Add(userId);
        Calls.Add(call);
        return Failure is null ? Result.Success(value) : Result.Failure<T>(Failure);
    }
}
