using Velos.Application.Abstractions;
using Velos.Domain.Indicators;

namespace Velos.Application.Indicators;

/// <summary>
/// Um indicador para a tela. <see cref="Kind"/>: <c>selic</c>, <c>cdi</c>, <c>ipca12m</c> ou
/// <c>dollar</c>. <see cref="ReferenceDate"/> é o dia do valor (o 1.º do mês, no IPCA).
/// </summary>
public sealed record IndicatorView(string Kind, decimal Value, DateOnly ReferenceDate);

/// <summary>A resposta de <c>GET /api/indicators</c>: só os indicadores disponíveis (RN da spec 019).</summary>
public sealed record IndicatorsView(IReadOnlyList<IndicatorView> Items);

/// <summary>O bloco "Indicadores" do Início (spec 019).</summary>
public sealed class GetIndicatorsHandler(IIndicatorsProvider provider)
{
    public async Task<IndicatorsView> HandleAsync(CancellationToken cancellationToken)
    {
        var indicators = await provider.GetAsync(cancellationToken);
        return new IndicatorsView(indicators
            .OrderBy(indicator => indicator.Kind)
            .Select(indicator => new IndicatorView(Name(indicator.Kind), indicator.Value, indicator.ReferenceDate))
            .ToList());
    }

    private static string Name(IndicatorKind kind) => kind switch
    {
        IndicatorKind.Selic => "selic",
        IndicatorKind.Cdi => "cdi",
        IndicatorKind.Ipca12Months => "ipca12m",
        IndicatorKind.Dollar => "dollar",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
