namespace Velos.Api.Http;

/// <summary>
/// Guarda por <see cref="Lifetime"/> a resposta do <c>/api/health/ready</c> (spec 021, achado
/// VW-37). A rota é anônima e consulta o banco: sem o cache, quem a chamasse em massa gerava uma
/// consulta por chamada. Com ele, no máximo uma a cada 10 s, por mais chamadas que cheguem — e só
/// uma de cada vez, mesmo quando o cache vence no meio de várias.
/// </summary>
public sealed class ReadinessCache(TimeProvider time) : IDisposable
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(10);

    /// <summary>"Fora do ar" vale menos: o monitor vê a volta do banco logo que ela acontece.</summary>
    public static readonly TimeSpan UnavailableLifetime = TimeSpan.FromSeconds(2);

    private readonly SemaphoreSlim _gate = new(1, 1);

    // Referência, não struct: lida fora do semáforo, nunca mistura o resultado de uma consulta com
    // a hora de outra.
    private volatile Check? _last;

    public async Task<bool> IsReadyAsync(Func<CancellationToken, Task<bool>> check, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(check);
        if (Fresh() is { } cached)
        {
            return cached;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            // Quem esperou na fila aproveita a consulta de quem entrou antes.
            if (Fresh() is { } again)
            {
                return again;
            }

            var ready = await check(cancellationToken);
            _last = new Check(ready, time.GetUtcNow());
            return ready;
        }
        finally
        {
            _gate.Release();
        }
    }

    private bool? Fresh()
    {
        var last = _last;
        if (last is null)
        {
            return null;
        }

        var lifetime = last.Ready ? Lifetime : UnavailableLifetime;
        return time.GetUtcNow() - last.CheckedAt < lifetime ? last.Ready : null;
    }

    private sealed record Check(bool Ready, DateTimeOffset CheckedAt);

    public void Dispose() => _gate.Dispose();
}
