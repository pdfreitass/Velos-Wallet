using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Velos.Domain.Indicators;
using Velos.Infrastructure.Indicators;

namespace Velos.Infrastructure.IntegrationTests.Indicators;

/// <summary>
/// Spec 019 e ADR 0026: leitura do SGS do Banco Central e a memória. Sem rede: respostas falsas com o
/// formato real (conferido na API em 2026-12-11).
/// </summary>
public sealed class BcbIndicatorsProviderTests : IDisposable
{
    // 11/12/2026, 10h em São Paulo.
    private readonly MovableClock _clock = new(new DateTimeOffset(2026, 12, 11, 13, 0, 0, TimeSpan.Zero));
    private readonly FakeHandler _handler = new();
    private readonly HttpClient _http;
    private readonly IndicatorsCache _cache;

    public BcbIndicatorsProviderTests()
    {
        _http = new HttpClient(_handler) { BaseAddress = new Uri(BcbSgsClient.BaseAddress) };
        _cache = new IndicatorsCache(_clock);
    }

    private BcbIndicatorsProvider Provider =>
        new(new BcbSgsClient(_http, NullLogger<BcbSgsClient>.Instance), _cache, _clock);

    [Fact]
    public async Task Reads_the_four_series_with_date_filters_up_to_today()
    {
        _handler.Respond(432, """[{"data":"10/12/2026","valor":"13.75"},{"data":"11/12/2026","valor":"13.75"},{"data":"27/01/2027","valor":"12.00"}]""");
        _handler.Respond(4389, """[{"data":"09/12/2026","valor":"13.65"}]""");
        _handler.Respond(13522, """[{"data":"01/09/2026","valor":"4.80"},{"data":"01/10/2026","valor":"4.63"}]""");
        _handler.Respond(1, """[{"data":"09/12/2026","valor":"5.6853"},{"data":"10/12/2026","valor":"5.7344"}]""");

        var indicators = await Provider.GetAsync(default);

        Assert.Equal(new Indicator(IndicatorKind.Selic, 13.75m, new DateOnly(2026, 12, 11)), Find(indicators, IndicatorKind.Selic));
        Assert.Equal(new Indicator(IndicatorKind.Cdi, 13.65m, new DateOnly(2026, 12, 9)), Find(indicators, IndicatorKind.Cdi));
        Assert.Equal(new Indicator(IndicatorKind.Ipca12Months, 4.63m, new DateOnly(2026, 10, 1)), Find(indicators, IndicatorKind.Ipca12Months));
        Assert.Equal(new Indicator(IndicatorKind.Dollar, 5.7344m, new DateOnly(2026, 12, 10)), Find(indicators, IndicatorKind.Dollar));
        Assert.Contains(_handler.Requests, uri => uri.EndsWith(
            "/dados/serie/bcdata.sgs.432/dados?formato=json&dataInicial=26/11/2026&dataFinal=11/12/2026", StringComparison.Ordinal));
        Assert.All(_handler.Requests, uri => Assert.StartsWith("https://api.bcb.gov.br/", uri, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_failing_series_only_goes_missing_and_is_not_asked_again_for_five_minutes()
    {
        _handler.Respond(432, """[{"data":"11/12/2026","valor":"13.75"}]""");
        _handler.Fail(4389, HttpStatusCode.InternalServerError);
        _handler.Throw(13522);
        _handler.Respond(1, "<html>manutenção</html>");

        var indicators = await Provider.GetAsync(default);
        var asked = _handler.Requests.Count;
        await Provider.GetAsync(default);

        Assert.Equal([IndicatorKind.Selic], indicators.Select(indicator => indicator.Kind));
        Assert.Equal(asked, _handler.Requests.Count);
    }

    [Fact]
    public async Task A_good_value_lasts_an_hour_and_survives_a_later_failure()
    {
        _handler.Respond(432, """[{"data":"11/12/2026","valor":"13.75"}]""");
        await Provider.GetAsync(default);

        _clock.Advance(TimeSpan.FromMinutes(59));
        await Provider.GetAsync(default);
        Assert.Equal(1, _handler.RequestsFor(432));

        _clock.Advance(TimeSpan.FromMinutes(2));
        _handler.Fail(432, HttpStatusCode.ServiceUnavailable);
        var indicators = await Provider.GetAsync(default);

        Assert.Equal(2, _handler.RequestsFor(432));
        Assert.Equal(13.75m, Find(indicators, IndicatorKind.Selic)?.Value);
    }

    [Fact]
    public async Task A_maintenance_page_with_status_200_is_a_failure_not_an_error()
    {
        _handler.RespondHtml(1);

        var indicators = await Provider.GetAsync(default);
        await Provider.GetAsync(default);

        Assert.Empty(indicators);
        Assert.Equal(1, _handler.RequestsFor(1));   // a falha também espera 5 minutos
    }

    [Fact]
    public async Task The_last_good_value_is_dropped_after_a_day_of_failures()
    {
        _handler.Respond(432, """[{"data":"11/12/2026","valor":"13.75"}]""");
        await Provider.GetAsync(default);
        _handler.Fail(432, HttpStatusCode.ServiceUnavailable);

        _clock.Advance(TimeSpan.FromHours(23));
        Assert.Equal(13.75m, Find(await Provider.GetAsync(default), IndicatorKind.Selic)?.Value);

        _clock.Advance(TimeSpan.FromHours(2));
        Assert.Null(Find(await Provider.GetAsync(default), IndicatorKind.Selic));
    }

    [Theory]
    [InlineData("""[{"data":"10/12/2026","valor":"5,7344"}]""")]   // vírgula: nunca vira 57344
    [InlineData("""[{"data":"2026-12-10","valor":"5.7344"}]""")]
    [InlineData("""[{"data":"10/12/2026","valor":null}]""")]
    [InlineData("[]")]
    public void Rows_that_do_not_read_are_ignored(string json)
    {
        var rows = System.Text.Json.JsonSerializer.Deserialize<SgsRow[]>(json, System.Text.Json.JsonSerializerOptions.Web);

        Assert.Null(BcbSgsClient.Latest(rows, new DateOnly(2026, 12, 11)));
    }

    [Fact]
    public void Negative_values_are_read()
    {
        var point = BcbSgsClient.Latest([new SgsRow("01/10/2026", "-0.21")], new DateOnly(2026, 12, 11));

        Assert.Equal(-0.21m, point?.Value);
    }

    public void Dispose()
    {
        _http.Dispose();
        _handler.Dispose();
    }

    private static Indicator? Find(IReadOnlyList<Indicator> indicators, IndicatorKind kind) =>
        indicators.SingleOrDefault(indicator => indicator.Kind == kind);

    private sealed class MovableClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Dictionary<int, Func<HttpResponseMessage>> _answers = [];

        public List<string> Requests { get; } = [];

        public int RequestsFor(int series) =>
            Requests.Count(uri => uri.Contains(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"bcdata.sgs.{series}/"), StringComparison.Ordinal));

        public void Respond(int series, string json) =>
            _answers[series] = () => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };

        public void RespondHtml(int series) =>
            _answers[series] = () => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<html>manutenção</html>", Encoding.UTF8, "text/html"),
            };

        public void Fail(int series, HttpStatusCode status) => _answers[series] = () => new HttpResponseMessage(status);

        public void Throw(int series) => _answers[series] = () => throw new HttpRequestException("sem rede");

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!.ToString();
            lock (Requests) Requests.Add(uri);
            var series = int.Parse(uri.Split("bcdata.sgs.")[1].Split('/')[0], System.Globalization.CultureInfo.InvariantCulture);
            return Task.FromResult(_answers.TryGetValue(series, out var answer)
                ? answer()
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
