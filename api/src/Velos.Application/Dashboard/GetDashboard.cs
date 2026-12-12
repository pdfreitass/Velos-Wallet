using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Domain.Transactions;

namespace Velos.Application.Dashboard;

/// <summary>Saldos de hoje (RN1, RN2 da spec 005). Somados no banco sobre a view account_balances.</summary>
public sealed record BalanceTotals(int AccountCount, int CreditCardCount, long TotalBalanceCents, long CreditCardDebtCents);

/// <summary>Receitas, despesas e resultado do mês (RN3), da view monthly_summary.</summary>
public sealed record MonthResult(long IncomeCents, long ExpenseCents, long NetCents);

/// <summary>Gasto de uma categoria no mês (RN4). Sem id = "Sem categoria" (a categoria foi excluída).</summary>
public sealed record CategorySpending(Guid? CategoryId, string? Name, string? Color, string? Icon, long AmountCents);

/// <summary>
/// As despesas do mês anterior, para a comparação do resumo do mês (spec 024, parte c, RN7). Só num mês que
/// já fechou e quando o anterior teve receita ou despesa (decisão 2 do plano).
/// </summary>
public sealed record PreviousMonth(string Month, long ExpenseCents);

/// <summary>O Início (spec 005). Todos os números vieram somados do banco (RN5).</summary>
public sealed record DashboardSummary(
    string Month,
    int AccountCount,
    int CreditCardCount,
    long TotalBalanceCents,
    long CreditCardDebtCents,
    long IncomeCents,
    long ExpenseCents,
    long NetCents,
    IReadOnlyList<CategorySpending> Categories,
    PreviousMonth? PreviousMonth = null);

public sealed class GetDashboardHandler(IUserContext user, IDashboardStore dashboard, TimeProvider time)
{
    public async Task<Result<DashboardSummary>> HandleAsync(string? month, CancellationToken cancellationToken)
    {
        if (MonthKey.Parse(month, time) is not { } monthStart)
        {
            return Result.Failure<DashboardSummary>(ValidationErrors.Field("month", MonthKey.InvalidMessage));
        }

        var userId = user.UserId;
        var balances = await dashboard.GetBalancesAsync(userId, cancellationToken);
        if (!balances.IsSuccess) return Result.Failure<DashboardSummary>(balances.Error!);

        var result = await dashboard.GetMonthResultAsync(userId, monthStart, cancellationToken);
        if (!result.IsSuccess) return Result.Failure<DashboardSummary>(result.Error!);

        var categories = await dashboard.GetCategorySpendingAsync(userId, monthStart, cancellationToken);
        if (!categories.IsSuccess) return Result.Failure<DashboardSummary>(categories.Error!);

        var previous = await PreviousAsync(userId, monthStart, cancellationToken);
        if (!previous.IsSuccess) return Result.Failure<DashboardSummary>(previous.Error!);

        var b = balances.Value;
        var r = result.Value;
        return Result.Success(new DashboardSummary(
            MonthKey.Format(monthStart),
            b.AccountCount, b.CreditCardCount, b.TotalBalanceCents, b.CreditCardDebtCents,
            r.IncomeCents, r.ExpenseCents, r.NetCents,
            categories.Value,
            previous.Value));
    }

    /// <summary>O mês corrente (e um futuro) não compara: nem pergunta ao banco.</summary>
    private async Task<Result<PreviousMonth?>> PreviousAsync(Guid userId, DateOnly monthStart, CancellationToken cancellationToken)
    {
        var today = TransactionRules.Today(time);
        if (monthStart >= new DateOnly(today.Year, today.Month, 1)) return Result.Success<PreviousMonth?>(null);

        var before = monthStart.AddMonths(-1);
        var expense = await dashboard.GetMonthExpenseAsync(userId, before, cancellationToken);
        if (!expense.IsSuccess) return Result.Failure<PreviousMonth?>(expense.Error!);

        return Result.Success(expense.Value is { } cents ? new PreviousMonth(MonthKey.Format(before), cents) : null);
    }
}
