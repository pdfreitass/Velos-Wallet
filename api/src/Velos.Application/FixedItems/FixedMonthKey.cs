using Velos.Application.Common;
using Velos.Domain.FixedItems;
using Velos.Domain.Transactions;

namespace Velos.Application.FixedItems;

/// <summary>Só o mês atual e o anterior se mexem: são os que a tela mostra (RN9).</summary>
internal static class FixedMonthKey
{
    public static readonly AppError Invalid = ValidationErrors.Field("month", MonthKey.InvalidMessage);

    /// <returns>O dia 1 do mês, ou <c>null</c> se não é o atual nem o anterior em São Paulo.</returns>
    public static DateOnly? Parse(string? month, TimeProvider time)
    {
        if (string.IsNullOrEmpty(month) || MonthKey.Parse(month, time) is not { } parsed) return null;
        var current = FixedItemRules.MonthOf(TransactionRules.Today(time));
        return parsed == current || parsed == current.AddMonths(-1) ? parsed : null;
    }
}
