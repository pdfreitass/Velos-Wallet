using System.Net;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging.Abstractions;
using Velos.Application.Reminders;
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

    public void Dispose()
    {
        _http.Dispose();
        _handler.Dispose();
        _keys.Dispose();
        _key.Dispose();
    }

    private sealed record SeenRequest(HttpMethod Method, string Uri, string? Ttl, string? ContentEncoding, string? Authorization, int BodyLength);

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
                request.Content.Headers.ContentEncoding.SingleOrDefault(),
                request.Headers.TryGetValues("Authorization", out var auth) ? auth.Single() : null,
                body.Length));
            return new HttpResponseMessage(Status);
        }
    }
}
