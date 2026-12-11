using Velos.Application.Indicators;
using Velos.Application.Tests.Reminders;
using Velos.Domain.Indicators;

namespace Velos.Application.Tests.Indicators;

/// <summary>Spec 019: a resposta de <c>GET /api/indicators</c>.</summary>
public class GetIndicatorsHandlerTests
{
    private static readonly DateOnly Day = new(2026, 12, 10);

    [Fact]
    public async Task Returns_what_came_in_a_fixed_order_with_stable_names()
    {
        var provider = new FakeIndicatorsProvider();
        provider.Items.Add(new Indicator(IndicatorKind.Dollar, 5.7344m, Day));
        provider.Items.Add(new Indicator(IndicatorKind.Selic, 13.75m, Day));
        provider.Items.Add(new Indicator(IndicatorKind.Ipca12Months, 4.63m, new DateOnly(2026, 10, 1)));

        var view = await new GetIndicatorsHandler(provider).HandleAsync(default);

        Assert.Equal(["selic", "ipca12m", "dollar"], view.Items.Select(item => item.Kind));
        Assert.Equal(5.7344m, view.Items[2].Value);
        Assert.Equal(Day, view.Items[2].ReferenceDate);
    }

    [Fact]
    public async Task Nothing_available_is_an_empty_list_not_an_error()
    {
        var view = await new GetIndicatorsHandler(new FakeIndicatorsProvider()).HandleAsync(default);

        Assert.Empty(view.Items);
    }
}
