using Velos.Domain.Categories;

namespace Velos.Application.Limits;

/// <summary>Uma categoria de despesa com o gasto do mês, somado no banco (ADR 0006), e o limite, se houver.</summary>
public sealed record CategoryLimitRow(
    Guid CategoryId, string Name, string Color, string Icon, long? LimitCents, long SpentCents);

/// <summary>O estado do limite no mês (RN3). Só um de <c>RemainingCents</c> e <c>ExcessCents</c> passa de zero.</summary>
public sealed record LimitProgress(long LimitCents, long RemainingCents, long ExcessCents, LimitStatus Status);

/// <summary>Uma categoria de despesa na tela Limites.</summary>
/// <param name="Limit"><c>null</c> quando a categoria não tem limite.</param>
/// <param name="SuggestionCents">RN5: a média dos últimos 3 meses completos; <c>null</c> sem histórico.</param>
public sealed record CategoryLimit(
    Guid CategoryId, string Name, string Color, string Icon, long SpentCents, LimitProgress? Limit, long? SuggestionCents);

/// <param name="Month">O mês corrente em Brasília, "yyyy-MM".</param>
/// <param name="Items">Primeiro as com limite, da mais usada para a menos (RN4); depois as sem limite, por nome.</param>
public sealed record MonthLimits(string Month, IReadOnlyList<CategoryLimit> Items);
