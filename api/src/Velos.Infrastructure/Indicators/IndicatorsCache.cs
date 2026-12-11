using System.Collections.Concurrent;
using Velos.Domain.Indicators;

namespace Velos.Infrastructure.Indicators;

/// <summary>
/// A memória dos indicadores, uma por processo (singleton; ADR 0026). Um valor bom vale uma hora (as
/// séries mudam no máximo uma vez por dia). Depois de uma falha, espera 5 minutos antes de voltar ao
/// Banco Central, e até lá devolve o último valor bom: um BCB fora do ar não deixa cada pedido à espera
/// do timeout. O último valor bom só vale 24 horas: com o BCB fora mais tempo do que isso, o indicador
/// some em vez de mostrar um número velho.
/// </summary>
internal sealed class IndicatorsCache(TimeProvider time)
{
    public static readonly TimeSpan FreshFor = TimeSpan.FromHours(1);

    public static readonly TimeSpan RetryAfterFailure = TimeSpan.FromMinutes(5);

    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);

    private readonly ConcurrentDictionary<IndicatorKind, Entry> _entries = new();

    private readonly ConcurrentDictionary<IndicatorKind, SemaphoreSlim> _gates = new();

    /// <summary>
    /// Uma ida ao BCB por indicador de cada vez (spec 021, achado VW-43): quando o valor vence com
    /// várias telas abertas, só a primeira request consulta; as outras esperam e leem o resultado.
    /// </summary>
    public async Task<IDisposable> LockAsync(IndicatorKind kind, CancellationToken cancellationToken)
    {
        var gate = _gates.GetOrAdd(kind, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        return new Release(gate);
    }

    /// <summary>Verdadeiro se ainda não é hora de ir ao BCB; <paramref name="last"/> é o último valor bom (ou nada).</summary>
    public bool TryGetCurrent(IndicatorKind kind, out Indicator? last)
    {
        var now = time.GetUtcNow();
        if (_entries.TryGetValue(kind, out var entry) && now < entry.NextCheck)
        {
            last = entry.LastIfFresh(now);
            return true;
        }

        last = null;
        return false;
    }

    public Indicator Succeeded(Indicator indicator)
    {
        ArgumentNullException.ThrowIfNull(indicator);
        var now = time.GetUtcNow();
        _entries[indicator.Kind] = new Entry(indicator, FetchedAt: now, NextCheck: now + FreshFor);
        return indicator;
    }

    /// <summary>Guarda a falha e devolve o último valor bom, se houver.</summary>
    public Indicator? Failed(IndicatorKind kind)
    {
        var now = time.GetUtcNow();
        var previous = _entries.TryGetValue(kind, out var entry) ? entry : null;
        var last = previous?.LastIfFresh(now);
        _entries[kind] = new Entry(last, previous?.FetchedAt ?? now, NextCheck: now + RetryAfterFailure);
        return last;
    }

    private sealed class Release(SemaphoreSlim gate) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                gate.Release();
            }
        }
    }

    private sealed record Entry(Indicator? Last, DateTimeOffset FetchedAt, DateTimeOffset NextCheck)
    {
        public Indicator? LastIfFresh(DateTimeOffset now) => now - FetchedAt <= MaxAge ? Last : null;
    }
}
