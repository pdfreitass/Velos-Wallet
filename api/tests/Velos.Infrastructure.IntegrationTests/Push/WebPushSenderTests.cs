using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging.Abstractions;
using Velos.Application.Reminders;
using Velos.Domain.Indicators;
using Velos.Domain.Reminders;
using Velos.Infrastructure.Push;

namespace Velos.Infrastructure.IntegrationTests.Push;

/// <summary>O envio para o serviço de push: RN8, RN9 e CA8 da spec 018.</summary>
public sealed class WebPushSenderTests : IDisposable
{
    private const string Endpoint = "https://web.push.apple.com/QGuQyavXutnMrd2yTkNoLnobO2BJ2tWlU2O7xhBcWpUj";
    private const string P256dh = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private const string Auth = "BTBZMqHH6r4Tts7J_aSIgg";

    private static readonly PushTarget Target = new(Guid.NewGuid(), Endpoint, P256dh, Auth);
    private static readonly ReminderMessage Message = ReminderMessages.Test();

    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly VapidKeys _keys;
    private readonly FakeHandler _handler = new();
    private readonly HttpClient _http;

    public WebPushSenderTests()
    {
        _keys = VapidKeys.Create(Convert.ToBase64String(_key.ExportECPrivateKey()), "https://veloswallet.com.br");
        _http = new HttpClient(_handler);
    }

    private WebPushSender Sender => new(_http, _keys, TimeProvider.System, NullLogger<WebPushSender>.Instance);

    [Fact]
    public async Task A_created_response_is_delivered_and_the_request_follows_rfc_8030()
    {
        _handler.Status = HttpStatusCode.Created;

        var outcome = await Sender.SendAsync(Target, Message, default);

        Assert.Equal(PushOutcome.Delivered, outcome);
        var request = Assert.Single(_handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(Endpoint, request.Uri);
        Assert.Equal("3600", request.Ttl);
        Assert.Equal("aes128gcm", request.ContentEncoding);
        Assert.StartsWith("vapid t=", request.Authorization, StringComparison.Ordinal);
        Assert.InRange(request.BodyLength, 86 + 17, 4096);
    }

    /// <summary>
    /// O serviço de push não decifra, mas vê o tamanho do corpo. Se cada aviso tivesse um tamanho, saberia
    /// que "o gasto da pessoa passou da média" sem ler nada. Por isso todos saem com o mesmo tamanho.
    /// </summary>
    [Fact]
    public async Task Every_kind_of_notification_leaves_with_the_same_size()
    {
        foreach (var message in AllNotifications().Distinct())
        {
            await Sender.SendAsync(Target, message, default);
        }

        var size = Assert.Single(_handler.Requests.Select(request => request.BodyLength).Distinct());
        Assert.Equal(86 + WebPushEncryption.PaddedLength + 16, size);

        // Os cabeçalhos também não podem separar um aviso do outro.
        Assert.Single(_handler.Requests.Select(request => (request.Ttl, request.Urgency)).Distinct());
        Assert.All(_handler.Requests, request => Assert.False(request.HasTopic));
    }

    /// <summary>
    /// Guarda do teste acima: um aviso novo em <see cref="ReminderMessages"/> tem de entrar em
    /// <see cref="AllNotifications"/>, senão um texto grande demais voltaria a ter tamanho próprio sem ninguém ver.
    /// </summary>
    [Fact]
    public void The_size_test_covers_every_kind_of_notification()
    {
        var kinds = typeof(ReminderMessages)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.ReturnType == typeof(ReminderMessage))
            .Select(method => method.Name)
            .Order(StringComparer.Ordinal);

        Assert.Equal(["Daily", "Goal", "Limit", "Market", "Month", "MonthSummary", "Spending", "Test", "WeekSummary"], kinds);
    }

    [Theory]
    [InlineData(HttpStatusCode.Gone)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task An_expired_subscription_is_gone(HttpStatusCode status)
    {
        _handler.Status = status;

        Assert.Equal(PushOutcome.Gone, await Sender.SendAsync(Target, Message, default));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.MovedPermanently)]
    public async Task Any_other_answer_is_a_failure(HttpStatusCode status)
    {
        _handler.Status = status;

        Assert.Equal(PushOutcome.Failed, await Sender.SendAsync(Target, Message, default));
    }

    [Fact]
    public async Task An_unreachable_service_is_a_failure()
    {
        _handler.Throw = true;

        Assert.Equal(PushOutcome.Failed, await Sender.SendAsync(Target, Message, default));
    }

    [Theory]
    [InlineData("https://exemplo.com/push")]
    [InlineData("https://10.0.0.5/push")]
    [InlineData("http://web.push.apple.com/x")]
    public async Task A_device_saved_outside_the_api_with_an_unknown_service_is_never_called(string endpoint)
    {
        var outcome = await Sender.SendAsync(Target with { Endpoint = endpoint }, Message, default);

        Assert.Equal(PushOutcome.Gone, outcome);
        Assert.Empty(_handler.Requests);
    }

    [Fact]
    public async Task Without_vapid_key_nothing_is_sent()
    {
        using var noKeys = VapidKeys.Create(null, "https://veloswallet.com.br");
        var sender = new WebPushSender(_http, noKeys, TimeProvider.System, NullLogger<WebPushSender>.Instance);

        Assert.Equal(PushOutcome.Failed, await sender.SendAsync(Target, Message, default));
        Assert.Empty(_handler.Requests);
    }

    /// <summary>
    /// Todos os textos de <see cref="ReminderMessages"/>: os 7 primeiros dias de cada mês passam por todos os
    /// meses, por todas as variações da frase (o dia do ano) e por um domingo.
    /// </summary>
    private static IEnumerable<ReminderMessage> AllNotifications()
    {
        for (var month = 1; month <= 12; month++)
        {
            for (var dayOfMonth = 1; dayOfMonth <= 7; dayOfMonth++)
            {
                var day = new DateOnly(2026, month, dayOfMonth);
                yield return ReminderMessages.Daily(day, 0);
                yield return ReminderMessages.Daily(day, 1);
                yield return ReminderMessages.Daily(day, int.MaxValue);
                yield return ReminderMessages.Month(day);
                yield return ReminderMessages.Spending(day);
                foreach (var notice in Enum.GetValues<GoalNotice>()) yield return ReminderMessages.Goal(notice, day);
                foreach (var notice in Enum.GetValues<LimitNotice>()) yield return ReminderMessages.Limit(notice, day);
            }

            yield return ReminderMessages.MonthSummary(new DateOnly(2026, month, 1));
        }

        // As segundas de dezembro passam pelas três frases do resumo da semana.
        for (var monday = new DateOnly(2026, 12, 7); monday.Month == 12; monday = monday.AddDays(7))
        {
            yield return ReminderMessages.WeekSummary(monday);
        }

        // O pior caso do mercado: os três indicadores com o número mais comprido do decimal (o mínimo, com sinal).
        var reference = new DateOnly(2026, 12, 10);
        yield return ReminderMessages.Market(
        [
            new Indicator(IndicatorKind.Dollar, decimal.MinValue, reference),
            new Indicator(IndicatorKind.Selic, decimal.MinValue, reference),
            new Indicator(IndicatorKind.Ipca12Months, decimal.MinValue, reference),
        ])!;
        yield return ReminderMessages.Market(
        [
            new Indicator(IndicatorKind.Dollar, 5.4321m, reference),
            new Indicator(IndicatorKind.Selic, 15m, reference),
            new Indicator(IndicatorKind.Ipca12Months, 4.68m, reference),
        ])!;
        yield return ReminderMessages.Market([new Indicator(IndicatorKind.Selic, 15m, reference)])!;
        yield return ReminderMessages.Test();
    }

    public void Dispose()
    {
        _http.Dispose();
        _handler.Dispose();
        _keys.Dispose();
        _key.Dispose();
    }

    private sealed record SeenRequest(
        HttpMethod Method, string Uri, string? Ttl, string? Urgency, bool HasTopic, string? ContentEncoding, string? Authorization, int BodyLength);

    private sealed class FakeHandler : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.Created;

        public bool Throw { get; set; }

        public List<SeenRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Throw) throw new HttpRequestException("sem rede");

            var body = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            Requests.Add(new SeenRequest(
                request.Method,
                request.RequestUri!.ToString(),
                request.Headers.TryGetValues("TTL", out var ttl) ? ttl.Single() : null,
                request.Headers.TryGetValues("Urgency", out var urgency) ? urgency.Single() : null,
                request.Headers.Contains("Topic"),
                request.Content.Headers.ContentEncoding.SingleOrDefault(),
                request.Headers.TryGetValues("Authorization", out var auth) ? auth.Single() : null,
                body.Length));
            return new HttpResponseMessage(Status);
        }
    }
}
