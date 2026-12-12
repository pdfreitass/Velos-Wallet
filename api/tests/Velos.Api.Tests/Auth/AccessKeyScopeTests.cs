using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Velos.Api.Auth.AccessKeys;

namespace Velos.Api.Tests.Auth;

/// <summary>
/// O escopo da chave de acesso pessoal (spec 022, RN4; ADR 0031) provado, não só lido: a lista das
/// ações abertas à chave é FIXA aqui. Quem puser [AllowPersonalAccessToken] numa ação nova vê este
/// teste falhar e precisa atualizar a lista de propósito.
/// </summary>
public sealed class AccessKeyScopeTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary>Ler contas, fatura, categorias, painel e movimentações; lançar movimentações. Nada mais.</summary>
    private static readonly string[] ExpectedKeyRoutes =
    [
        "GET api/accounts",
        "GET api/accounts/{id:guid}",
        "GET api/accounts/{id:guid}/invoice",
        "GET api/categories",
        "GET api/categories/{id:guid}",
        "GET api/dashboard",
        "GET api/transactions",
        "GET api/transactions/{id:guid}",
        "POST api/transactions",
    ];

    [Fact]
    public void Actions_open_to_access_keys_are_exactly_the_expected_list()
    {
        var actual = ControllerEndpoints().Where(e => e.AllowsKey).Select(e => e.Name).Order().ToArray();

        Assert.Equal(ExpectedKeyRoutes.Order().ToArray(), actual);
    }

    /// <summary>
    /// Spec 023: a rota do bloco "Faturas" existe e é fechada à chave. Sem isto, o 403 do
    /// AccessKeyApiTests também passaria se a rota tivesse outro nome (o catch-all responde 403).
    /// </summary>
    [Fact]
    public void The_home_invoices_route_exists_and_is_closed_to_keys()
    {
        var route = Assert.Single(ControllerEndpoints(), e => e.Name == "GET api/dashboard/invoices");

        Assert.False(route.AllowsKey);
    }

    /// <summary>Spec 024 (c): a rota do resumo da semana existe e é fechada à chave, como a das faturas.</summary>
    [Fact]
    public void The_week_summary_route_exists_and_is_closed_to_keys()
    {
        var route = Assert.Single(ControllerEndpoints(), e => e.Name == "GET api/dashboard/week");

        Assert.False(route.AllowsKey);
    }

    /// <summary>Spec 027, RN6: a rota do radar de assinaturas existe e é fechada à chave.</summary>
    [Fact]
    public void The_subscription_radar_route_exists_and_is_closed_to_keys()
    {
        var route = Assert.Single(ControllerEndpoints(), e => e.Name == "GET api/subscriptions");

        Assert.False(route.AllowsKey);
    }

    private List<RouteInfo> ControllerEndpoints() =>
        [.. factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["?"])
                .Select(method => new RouteInfo(
                    $"{method} {e.RoutePattern.RawText!.TrimStart('/')}",
                    e.Metadata.GetMetadata<AllowPersonalAccessTokenAttribute>() is not null)))];

    private sealed record RouteInfo(string Name, bool AllowsKey);
}
