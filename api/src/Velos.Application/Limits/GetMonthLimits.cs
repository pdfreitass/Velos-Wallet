using System.Globalization;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Simulation;
using Velos.Domain.Categories;
using Velos.Domain.Transactions;

namespace Velos.Application.Limits;

/// <summary>
/// A tela Limites e o bloco do Início (spec 029). Sempre o mês corrente: não há histórico de limites, e
/// o de hoje podia não valer num mês passado. A sugestão (RN5) usa a mesma janela e a mesma média da
/// simulação de corte (spec 012).
/// </summary>
public sealed class GetMonthLimitsHandler(
    IUserContext user, ICategoryLimitStore limits, ISimulationStore averages, TimeProvider time)
{
    public async Task<Result<MonthLimits>> HandleAsync(CancellationToken cancellationToken)
    {
        var today = TransactionRules.Today(time);
        var monthStart = new DateOnly(today.Year, today.Month, 1);

        // Uma consulta de cada vez: os stores partilham a conexão do pedido.
        var rows = await limits.ListAsync(user.UserId, monthStart, cancellationToken);
        if (!rows.IsSuccess) return Result.Failure<MonthLimits>(rows.Error!);

        var windowStart = monthStart.AddMonths(-GetSimulationBaseHandler.WindowMonths);
        var averaged = await averages.GetAveragesAsync(user.UserId, windowStart, monthStart, cancellationToken);
        if (!averaged.IsSuccess) return Result.Failure<MonthLimits>(averaged.Error!);

        var suggestions = averaged.Value!
            .Where(average => average.CategoryId is not null)
            .ToDictionary(average => average.CategoryId!.Value, average => Math.Min(average.AverageCents, LimitRules.MaxLimitCents));

        var items = rows.Value!
            .Select(row => new CategoryLimit(
                row.CategoryId, row.Name, row.Color, row.Icon, row.SpentCents, ProgressOf(row),
                suggestions.TryGetValue(row.CategoryId, out var average) ? average : null))
            .ToList();

        return Result.Success(new MonthLimits(monthStart.ToString("yyyy-MM", CultureInfo.InvariantCulture), items));
    }

    private static LimitProgress? ProgressOf(CategoryLimitRow row) =>
        row.LimitCents is { } limit
            ? new LimitProgress(
                limit,
                Math.Max(limit - row.SpentCents, 0),
                Math.Max(row.SpentCents - limit, 0),
                LimitRules.StatusOf(row.SpentCents, limit))
            : null;
}
