using Velos.Application.Common;

namespace Velos.Application.Reminders;

public static class ReminderErrors
{
    /// <summary>O servidor não tem chave VAPID (ambiente de dev, por exemplo).</summary>
    public static readonly AppError Unavailable = new(
        "push_unavailable", ErrorKind.Conflict, "Lembretes indisponíveis neste servidor.");

    /// <summary>"Enviar teste" sem nenhum aparelho ativado.</summary>
    public static readonly AppError NoDevices = new(
        "push_no_devices", ErrorKind.Conflict, "Ative as notificações neste aparelho primeiro.");

    /// <summary>Nenhum serviço de push aceitou a notificação de teste.</summary>
    public static readonly AppError NotDelivered = new(
        "push_not_delivered", ErrorKind.Unavailable,
        "Não foi possível enviar a notificação agora. Tente de novo em instantes.");
}
