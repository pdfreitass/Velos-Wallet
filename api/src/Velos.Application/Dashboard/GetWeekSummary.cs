using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Domain.Transactions;

namespace Velos.Application.Dashboard;

/// <summary>
/// Receitas, despesas e resultado da semana, somados no banco (transferência fora), e as despesas da semana
/// anterior: <c>null</c> quando ela não teve receita nem despesa (RN7: sem comparação).
/// </summary>
public sealed record WeekTotals(long IncomeCents, long ExpenseCents, long NetCents, bool HasEntries, long? PreviousExpenseCents);

/// <summary>A tela "Resumo da semana" (spec 024, parte c). Todos os números vieram somados do banco.</summary>
public sealed record WeekSummary(
    string Start,
    string End,
    bool IsCurrentWeek,
    long IncomeCents,
    long ExpenseCents,
    long NetCents,
    bool HasEntries,
    IReadOnlyList<CategorySpending> Categories,
    long? PreviousExpenseCents);

public sealed class GetWeekSummaryHandler(IUserContext user, IDashboardStore dashboard, TimeProvider time)
{
    /// <summary>As categorias com mais gasto na tela (spec 024, "as 3 categorias").</summary>
    public const int TopCategories = 3;

    public async Task<Result<WeekSummary>> HandleAsync(string? start, CancellationToken cancellationToken)
    {
        if (WeekKey.Parse(start, time) is not { } monday)
        {
            return Result.Failure<WeekSummary>(ValidationErrors.Field("start", WeekKey.InvalidMessage));
        }

        // "Esta semana (até hoje)": uma parcela com data de sábado ou domingo ainda não entra.
        var isCurrent = monday == WeekKey.CurrentMonday(time);
        var until = isCurrent ? TransactionRules.Today(time) : monday.AddDays(6);
        var userId = user.UserId;
        var totals = await dashboard.GetWeekTotalsAsync(userId, monday, until, cancellationToken);
        if (!totals.IsSuccess) return Result.Failure<WeekSummary>(totals.Error!);

        IReadOnlyList<CategorySpending> categories = [];
        if (totals.Value.HasEntries)
        {
            var top = await dashboard.GetWeekTopCategoriesAsync(userId, monday, until, TopCategories, cancellationToken);
            if (!top.IsSuccess) return Result.Failure<WeekSummary>(top.Error!);
            categories = top.Value;
        }

        var t = totals.Value;
        return Result.Success(new WeekSummary(
            WeekKey.ToText(monday),
            WeekKey.ToText(monday.AddDays(6)),
            isCurrent,
            t.IncomeCents, t.ExpenseCents, t.NetCents, t.HasEntries,
            categories,
            t.PreviousExpenseCents));
    }
}
