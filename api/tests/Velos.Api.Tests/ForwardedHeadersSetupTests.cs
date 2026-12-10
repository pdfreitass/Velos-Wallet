using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Velos.Api.Configuration;

namespace Velos.Api.Tests;

/// <summary>
/// RN4: os cabeçalhos de proxy só valem vindos da rede do proxy. O padrão é a rede do Fly; atrás de
/// outro proxy (Caddy na VPS) a rede vem de <c>ForwardedHeaders:KnownNetworks</c>.
/// </summary>
public class ForwardedHeadersSetupTests
{
    private static ForwardedHeadersOptions Resolve(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddVelosForwardedHeaders(configuration);
        return services.BuildServiceProvider().GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
    }

    [Fact]
    public void Sem_configuracao_confia_so_na_rede_do_fly()
    {
        var options = Resolve([]);

        var network = Assert.Single(options.KnownIPNetworks);
        Assert.Equal(System.Net.IPNetwork.Parse("fdaa::/16"), network);
        Assert.Empty(options.KnownProxies);
    }

    [Fact]
    public void Com_configuracao_confia_so_nas_redes_indicadas()
    {
        var options = Resolve(new() { ["ForwardedHeaders:KnownNetworks"] = "172.30.50.0/24, fd00::/8" });

        Assert.Equal(
            [System.Net.IPNetwork.Parse("172.30.50.0/24"), System.Net.IPNetwork.Parse("fd00::/8")],
            options.KnownIPNetworks);
    }

    [Fact]
    public void Rede_invalida_falha_ao_arrancar()
    {
        Assert.ThrowsAny<FormatException>(() =>
            Resolve(new() { ["ForwardedHeaders:KnownNetworks"] = "isto-nao-e-rede" }));
    }
}
