using System.Globalization;
using Velos.Domain.Transactions;

namespace Velos.Application.Common;

/// <summary>
/// A semana da tela "Resumo da semana" (spec 024, parte c): a segunda em que começa, em <c>yyyy-MM-dd</c>,
/// vinda da URL. Vazio = a semana passada de São Paulo (decisão 5 do plano). Recusa o que não é segunda,
/// o que vem antes de 2000 e o futuro (depois da semana atual).
/// </summary>
public static class WeekKey
{
    public const string InvalidMessage = "Semana inválida";

    private const string Format = "yyyy-MM-dd";

    /// <summary>A segunda-feira da semana de hoje em São Paulo (a semana vai de segunda a domingo, RN4).</summary>
    public static DateOnly CurrentMonday(TimeProvider time)
    {
        var today = TransactionRules.Today(time);
        return today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
    }

    /// <returns>A segunda de início, ou <c>null</c> se o texto não é uma semana válida.</returns>
    public static DateOnly? Parse(string? start, TimeProvider time)
    {
        var current = CurrentMonday(time);
        if (string.IsNullOrEmpty(start)) return current.AddDays(-7);

        if (!DateOnly.TryParseExact(start, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return null;
        }

        return parsed.DayOfWeek == DayOfWeek.Monday && parsed.Year >= MonthKey.MinYear && parsed <= current ? parsed : null;
    }

    public static string ToText(DateOnly day) => day.ToString(Format, CultureInfo.InvariantCulture);
}
