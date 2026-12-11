using System.Net;
using System.Net.Http.Json;
using Velos.Api.Http;

namespace Velos.Api.Tests;

/// <summary>
/// O /api/health só diz que o processo está de pé. Em 2026-12-10 o banco ficou inacessível na VPS e
/// o health seguiu 200. O /api/health/ready prova o banco: no ApiFactory a connection string aponta
/// para um Postgres que não existe, então tem de responder 503, sem vazar o motivo.
/// </summary>
public sealed class ReadinessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Sem_banco_responde_503_sem_detalhes()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/health/ready");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal("""{"status":"unavailable"}""", body);
        Assert.DoesNotContain("Npgsql", body);
    }

    [Fact]
    public async Task Health_continua_200_sem_banco()
    {
        using var client = factory.CreateClient();

        var body = await client.GetFromJsonAsync<Dictionary<string, string>>("/api/health");

        Assert.Equal("ok", body!["status"]);
    }

    [Fact]
    public async Task Ready_consulta_o_banco_no_maximo_uma_vez_a_cada_10_segundos()
    {
        // Spec 021 (VW-37): a rota é anônima; sem o cache, cada chamada era uma consulta ao banco.
        var clock = new ManualClock();
        using var cache = new ReadinessCache(clock);
        var checks = 0;
        Task<bool> Check(CancellationToken _) { checks++; return Task.FromResult(true); }

        await cache.IsReadyAsync(Check, default);
        await cache.IsReadyAsync(Check, default);
        clock.Advance(ReadinessCache.Lifetime - TimeSpan.FromSeconds(1));
        await cache.IsReadyAsync(Check, default);
        Assert.Equal(1, checks);

        clock.Advance(TimeSpan.FromSeconds(1));
        await cache.IsReadyAsync(Check, default);
        Assert.Equal(2, checks);
    }

    [Fact]
    public async Task Ready_fora_do_ar_fica_em_cache_por_menos_tempo()
    {
        var clock = new ManualClock();
        using var cache = new ReadinessCache(clock);
        var checks = 0;
        Task<bool> Check(CancellationToken _) { checks++; return Task.FromResult(false); }

        Assert.False(await cache.IsReadyAsync(Check, default));
        clock.Advance(ReadinessCache.UnavailableLifetime);
        Assert.False(await cache.IsReadyAsync(Check, default));

        Assert.Equal(2, checks);
    }

    [Fact]
    public async Task Ready_faz_uma_consulta_so_com_chamadas_simultaneas()
    {
        using var cache = new ReadinessCache(TimeProvider.System);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var checks = 0;
        Task<bool> Check(CancellationToken _) { Interlocked.Increment(ref checks); return release.Task; }

        var calls = Enumerable.Range(0, 8).Select(_ => cache.IsReadyAsync(Check, default)).ToArray();
        release.SetResult(true);
        var results = await Task.WhenAll(calls);

        Assert.All(results, Assert.True);
        Assert.Equal(1, checks);
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
