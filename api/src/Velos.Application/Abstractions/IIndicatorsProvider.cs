using Velos.Domain.Indicators;

namespace Velos.Application.Abstractions;

/// <summary>
/// Os indicadores públicos do mercado (spec 019, ADR 0026). Nunca lança por falha da fonte: um
/// indicador que não veio só falta na lista. Não depende de usuário nem de pedido HTTP: o agendador
/// (aviso das 10h, spec 020) usa-o num escopo próprio.
/// </summary>
public interface IIndicatorsProvider
{
    Task<IReadOnlyList<Indicator>> GetAsync(CancellationToken cancellationToken);
}
