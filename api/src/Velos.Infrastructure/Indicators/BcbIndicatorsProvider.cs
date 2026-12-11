using Velos.Application.Abstractions;
using Velos.Domain.Indicators;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.Indicators;

/// <summary>
/// Os quatro indicadores do Início e do aviso das 10h (specs 019 e 020), do SGS do Banco Central. Os
/// códigos foram conferidos nos metadados oficiais do SGS em 2026-12-11 (ADR 0026).
/// </summary>
internal sealed class BcbIndicatorsProvider(BcbSgsClient client, IndicatorsCache cache, TimeProvider time) : IIndicatorsProvider
{
    /// <summary>
    /// Série e quantos dias para trás pedir: as diárias têm valor todo dia útil (15 dias cobrem
    /// feriados emendados); o IPCA é mensal e sai com cerca de dois meses de atraso.
    /// </summary>
    private static readonly SeriesSpec[] Series =
    [
        new(IndicatorKind.Selic, Code: 432, LookbackDays: 15),         // Meta Selic definida pelo Copom, % a.a.
        new(IndicatorKind.Cdi, Code: 4389, LookbackDays: 15),          // CDI anualizada base 252, % a.a.
        new(IndicatorKind.Ipca12Months, Code: 13522, LookbackDays: 180), // IPCA em 12 meses, %, mensal (IBGE)
        new(IndicatorKind.Dollar, Code: 1, LookbackDays: 15),          // Dólar americano (venda), PTAX
    ];

    public async Task<IReadOnlyList<Indicator>> GetAsync(CancellationToken cancellationToken)
    {
        var today = TransactionRules.Today(time);
        var results = await Task.WhenAll(Series.Select(spec => GetOneAsync(spec, today, cancellationToken)));
        return results.OfType<Indicator>().ToList();
    }

    private async Task<Indicator?> GetOneAsync(SeriesSpec spec, DateOnly today, CancellationToken cancellationToken)
    {
        if (cache.TryGetCurrent(spec.Kind, out var current)) return current;

        using var turn = await cache.LockAsync(spec.Kind, cancellationToken);
        // Quem esperou na fila lê o que a request da frente acabou de buscar.
        if (cache.TryGetCurrent(spec.Kind, out current)) return current;

        var point = await client.LatestAsync(spec.Code, today.AddDays(-spec.LookbackDays), today, cancellationToken);
        return point is { } found
            ? cache.Succeeded(new Indicator(spec.Kind, found.Value, found.Date))
            : cache.Failed(spec.Kind);
    }

    private sealed record SeriesSpec(IndicatorKind Kind, int Code, int LookbackDays);
}
