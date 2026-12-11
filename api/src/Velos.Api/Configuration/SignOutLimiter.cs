using System.Threading.RateLimiting;

namespace Velos.Api.Configuration;

/// <summary>
/// Limite das chamadas ao Supabase no "Sair" (spec 021): 20 por minuto por IP. Fica fora do
/// middleware de rate limiting de propósito, porque ali um 429 recusaria o pedido inteiro e os
/// cookies não seriam apagados. Aqui, acima do limite, só não se revoga no Supabase.
/// Um por API (singleton), para que cada instância (e cada teste) tenha a sua contagem.
/// </summary>
public sealed class SignOutLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<HttpContext> _limiter = RateLimitingSetup.CreateSignOutLimiter();

    public RateLimitLease Acquire(HttpContext context) => _limiter.AttemptAcquire(context);

    public void Dispose() => _limiter.Dispose();
}
