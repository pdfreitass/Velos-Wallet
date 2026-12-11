using System.Buffers.Text;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Velos.Application.Abstractions;
using Velos.Application.Reminders;
using Velos.Domain.Reminders;

namespace Velos.Infrastructure.Push;

/// <summary>
/// Envia uma notificação para um aparelho (RFC 8030 + 8291 + 8292). Antes de cada envio confere de
/// novo a lista de serviços (RN9): o banco aceita qualquer <c>https</c>, e a API não segue
/// redirecionamentos, para um serviço não poder mandar o pedido para outro sítio.
/// Nunca lança por resposta do serviço: devolve o <see cref="PushOutcome"/> e regista no log só o
/// nome do serviço (o endereço completo identifica o aparelho).
/// </summary>
internal sealed partial class WebPushSender(
    HttpClient http, VapidKeys keys, TimeProvider time, ILogger<WebPushSender> logger) : IPushSender
{
    /// <summary>Se o aparelho estiver desligado, o serviço guarda a notificação por até 1 hora.</summary>
    private const string TimeToLiveSeconds = "3600";

    public bool IsConfigured => keys.IsConfigured;

    public string? PublicKey => keys.PublicKey;

    public async Task<PushOutcome> SendAsync(PushTarget target, ReminderMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(message);
        if (!keys.IsConfigured) return PushOutcome.Failed;

        // Gravado fora da API (save_push_subscription é chamável pelo navegador) ou chaves estragadas:
        // nunca enviar, e apagar o aparelho.
        if (!PushEndpoints.IsAllowed(target.Endpoint)
            || !PushEndpoints.IsValidPublicKey(target.P256dh)
            || !PushEndpoints.IsValidAuthSecret(target.Auth))
        {
            LogRefused(logger);
            return PushOutcome.Gone;
        }

        var endpoint = new Uri(target.Endpoint);
        var payload = JsonSerializer.SerializeToUtf8Bytes(new { title = message.Title, body = message.Body, url = message.Url });
        var body = WebPushEncryption.Encrypt(payload, Base64Url.DecodeFromChars(target.P256dh), Base64Url.DecodeFromChars(target.Auth));

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.TryAddWithoutValidation("Authorization", keys.AuthorizationFor(endpoint, time.GetUtcNow()));
        request.Headers.Add("TTL", TimeToLiveSeconds);
        request.Headers.Add("Urgency", "normal");
        request.Content = new ByteArrayContent(body);
        request.Content.Headers.ContentType = new("application/octet-stream");
        request.Content.Headers.ContentEncoding.Add("aes128gcm");

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            switch (response.StatusCode)
            {
                case HttpStatusCode.Created or HttpStatusCode.OK or HttpStatusCode.Accepted:
                    return PushOutcome.Delivered;
                case HttpStatusCode.NotFound or HttpStatusCode.Gone:
                    return PushOutcome.Gone;
                default:
                    LogRejected(logger, endpoint.Host, (int)response.StatusCode);
                    return PushOutcome.Failed;
            }
        }
        catch (Exception exception) when (exception is HttpRequestException
                                              || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogUnreachable(logger, endpoint.Host, exception);
            return PushOutcome.Failed;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Push recusado: aparelho com endereço ou chaves inválidos")]
    private static partial void LogRefused(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Serviço de push {Host} respondeu {Status}")]
    private static partial void LogRejected(ILogger logger, string host, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Serviço de push {Host} fora de alcance")]
    private static partial void LogUnreachable(ILogger logger, string host, Exception exception);
}
