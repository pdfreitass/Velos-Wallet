using System.Net;
using System.Net.Http.Json;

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
}
