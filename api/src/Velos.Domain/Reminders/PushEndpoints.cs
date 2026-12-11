using System.Buffers.Text;

namespace Velos.Domain.Reminders;

/// <summary>
/// RN9 da spec 018 (ADR 0025): o endereço de push vem do navegador, e o servidor faz um POST para
/// ele. Sem esta lista a API faria pedidos para onde o usuário quisesse (SSRF), inclusive para a
/// rede interna da VPS. Só <c>https</c>, porta padrão, nome DNS (nunca IP) e só os serviços de push
/// dos navegadores: Google (Chrome, Edge no Android, Samsung), Mozilla, Apple (Safari e iPhone) e
/// Microsoft (Edge no Windows).
/// </summary>
public static class PushEndpoints
{
    public const int MaxLength = 2048;

    /// <summary>Ponto não comprimido da P-256 (0x04 + X + Y) e segredo de autenticação (RFC 8291).</summary>
    public const int PublicKeyLength = 65;

    public const int AuthSecretLength = 16;

    private static readonly string[] ExactHosts = ["fcm.googleapis.com", "updates.push.services.mozilla.com"];

    private static readonly string[] HostSuffixes = [".push.apple.com", ".notify.windows.com"];

    public static bool IsAllowed(string? endpoint)
    {
        if (string.IsNullOrEmpty(endpoint) || endpoint.Length > MaxLength) return false;
        // A check da 0017 também exige o prefixo exato, em minúsculas.
        if (!endpoint.StartsWith("https://", StringComparison.Ordinal)) return false;
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)) return false;
        if (uri.HostNameType != UriHostNameType.Dns || !uri.IsDefaultPort || uri.UserInfo.Length > 0) return false;

        var host = uri.IdnHost.ToLowerInvariant();
        return ExactHosts.Contains(host, StringComparer.Ordinal)
            || HostSuffixes.Any(suffix => host.Length > suffix.Length && host.EndsWith(suffix, StringComparison.Ordinal));
    }

    /// <summary>A chave pública do navegador (<c>p256dh</c>), em base64url.</summary>
    public static bool IsValidPublicKey(string? p256dh) =>
        TryDecode(p256dh, out var bytes) && bytes.Length == PublicKeyLength && bytes[0] == 0x04;

    /// <summary>O segredo de autenticação do navegador (<c>auth</c>), em base64url.</summary>
    public static bool IsValidAuthSecret(string? auth) => TryDecode(auth, out var bytes) && bytes.Length == AuthSecretLength;

    private static bool TryDecode(string? value, out byte[] bytes)
    {
        bytes = [];
        if (string.IsNullOrEmpty(value) || value.Length > 128 || !Base64Url.IsValid(value)) return false;
        bytes = Base64Url.DecodeFromChars(value);
        return true;
    }
}
