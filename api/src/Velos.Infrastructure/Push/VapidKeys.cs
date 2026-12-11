using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Velos.Infrastructure.Push;

/// <summary>
/// A identidade do servidor perante os serviços de push (VAPID, RFC 8292). A chave privada vem de
/// <c>Push:PrivateKey</c>: DER SEC1 (<c>openssl ec -outform DER</c>) ou PKCS#8, em base64, só no
/// <c>.env</c> da VPS. A pública é derivada dela. Sem chave, os lembretes ficam indisponíveis.
/// </summary>
public sealed class VapidKeys : IDisposable
{
    /// <summary>RFC 8292: o "exp" não pode passar de 24 horas. 12 dá folga para relógios tortos.</summary>
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(12);

    private readonly ECDsa? _key;

    private VapidKeys(ECDsa? key, string subject)
    {
        _key = key;
        Subject = subject;
        PublicKey = key is null ? null : Base64Url.EncodeToString(WebPushEncryption.ExportUncompressed(key));
    }

    public bool IsConfigured => _key is not null;

    /// <summary>Chave pública em base64url (o <c>applicationServerKey</c> do navegador).</summary>
    public string? PublicKey { get; }

    /// <summary>O contacto do servidor no JWT (<c>sub</c>): a origem pública do app.</summary>
    public string Subject { get; }

    /// <param name="privateKeyBase64">DER em base64; vazio ou nulo = sem push.</param>
    /// <param name="subject">URL <c>https</c> ou <c>mailto:</c> (RFC 8292, secção 2.1).</param>
    public static VapidKeys Create(string? privateKeyBase64, string subject)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        if (string.IsNullOrWhiteSpace(privateKeyBase64)) return new VapidKeys(null, subject);
        // A Apple recusa o JWT sem um contato válido: falhar no arranque, não no primeiro envio.
        if (!subject.StartsWith("https://", StringComparison.Ordinal) && !subject.StartsWith("mailto:", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Com Push:PrivateKey, App:PublicOrigin tem de ser https (contato do VAPID).");
        }

        byte[] der;
        try
        {
            der = Convert.FromBase64String(privateKeyBase64.Trim());
        }
        catch (FormatException exception)
        {
            throw new InvalidOperationException("Push:PrivateKey não é base64.", exception);
        }

        var key = ECDsa.Create();
        try
        {
            try
            {
                key.ImportECPrivateKey(der, out _);
            }
            catch (CryptographicException)
            {
                key.ImportPkcs8PrivateKey(der, out _);
            }

            if (key.KeySize != 256)
            {
                key.Dispose();
                throw new InvalidOperationException("Push:PrivateKey tem de ser uma chave P-256.");
            }

            return new VapidKeys(key, subject);
        }
        catch (CryptographicException exception)
        {
            key.Dispose();
            throw new InvalidOperationException("Push:PrivateKey não é uma chave EC válida.", exception);
        }
    }

    /// <summary>Cabeçalho <c>Authorization: vapid t=…, k=…</c> para o serviço de push de <paramref name="endpoint"/>.</summary>
    public string AuthorizationFor(Uri endpoint, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        if (_key is null) throw new InvalidOperationException("Sem chave VAPID.");

        return string.Create(CultureInfo.InvariantCulture, $"vapid t={CreateToken(endpoint, now)}, k={PublicKey}");
    }

    /// <summary>JWT ES256 com <c>aud</c> = origem do serviço de push, <c>exp</c> e <c>sub</c> (RFC 8292, secção 2).</summary>
    internal string CreateToken(Uri endpoint, DateTimeOffset now)
    {
        if (_key is null) throw new InvalidOperationException("Sem chave VAPID.");

        var header = JsonSerializer.SerializeToUtf8Bytes(new { typ = "JWT", alg = "ES256" });
        var payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            aud = endpoint.GetLeftPart(UriPartial.Authority),
            exp = now.Add(TokenLifetime).ToUnixTimeSeconds(),
            sub = Subject,
        });

        var signingInput = $"{Base64Url.EncodeToString(header)}.{Base64Url.EncodeToString(payload)}";
        // ES256 no JWT = r || s (IEEE P1363), que é o formato padrão do SignData do .NET.
        var signature = _key.SignData(Encoding.ASCII.GetBytes(signingInput), HashAlgorithmName.SHA256);
        return $"{signingInput}.{Base64Url.EncodeToString(signature)}";
    }

    public void Dispose() => _key?.Dispose();
}
