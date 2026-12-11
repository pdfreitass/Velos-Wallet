using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Velos.Domain.Reminders;

namespace Velos.Infrastructure.Push;

/// <summary>
/// Cifra de mensagem do Web Push (RFC 8291) no formato <c>aes128gcm</c> (RFC 8188), com um registo
/// só. Usa apenas a criptografia do .NET (ADR 0025). Testada byte a byte contra o Apêndice A do RFC.
/// </summary>
internal static class WebPushEncryption
{
    /// <summary>Tamanho de registo declarado no cabeçalho. O RFC 8291 manda caber em 4096 octetos.</summary>
    private const int RecordSize = 4096;

    private const int SaltLength = 16;

    private const int TagLength = 16;

    /// <summary>Cabeçalho (86) + delimitador (1) + tag (16): o texto tem de caber no que sobra de 4096.</summary>
    public const int MaxPlaintextLength = RecordSize - 86 - 1 - TagLength;

    /// <summary>
    /// Tamanho a que o texto em claro é preenchido (com o delimitador) antes de cifrar. O serviço de push
    /// (Apple, Google, Mozilla, Microsoft) não decifra, mas vê o tamanho: sem isto, cada tipo de aviso
    /// teria o seu e daria para saber qual saiu. Todo aviso de até 511 octetos sai do mesmo tamanho.
    /// </summary>
    public const int PaddedLength = 512;

    private const byte PaddingDelimiter = 0x02;

    private static readonly byte[] KeyInfoPrefix = Encoding.ASCII.GetBytes("WebPush: info\0");

    private static readonly byte[] CekInfo = Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0");

    private static readonly byte[] NonceInfo = Encoding.ASCII.GetBytes("Content-Encoding: nonce\0");

    /// <summary>Cifra para o navegador dono de <paramref name="uaPublic"/>, com chave efémera e sal aleatórios.</summary>
    public static byte[] Encrypt(byte[] plaintext, byte[] uaPublic, byte[] authSecret)
    {
        using var asKey = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return Encrypt(plaintext, uaPublic, authSecret, asKey, RandomNumberGenerator.GetBytes(SaltLength), PaddedLength);
    }

    /// <summary>
    /// Versão determinística (chave e sal dados): só para os testes. <paramref name="padTo"/> é o tamanho
    /// mínimo do registo antes de cifrar; o teste contra o Apêndice A do RFC passa 0 (sem preenchimento).
    /// </summary>
    internal static byte[] Encrypt(byte[] plaintext, byte[] uaPublic, byte[] authSecret, ECDiffieHellman asKey, byte[] salt, int padTo)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        ArgumentNullException.ThrowIfNull(uaPublic);
        ArgumentNullException.ThrowIfNull(authSecret);
        ArgumentNullException.ThrowIfNull(asKey);
        ArgumentNullException.ThrowIfNull(salt);
        ArgumentOutOfRangeException.ThrowIfNegative(padTo);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(padTo, MaxPlaintextLength + 1);
        if (plaintext.Length > MaxPlaintextLength) throw new ArgumentException("Mensagem grande demais para o Web Push.", nameof(plaintext));
        if (uaPublic.Length != PushEndpoints.PublicKeyLength || uaPublic[0] != 0x04) throw new ArgumentException("Chave do navegador inválida.", nameof(uaPublic));
        if (authSecret.Length != PushEndpoints.AuthSecretLength) throw new ArgumentException("Segredo do navegador inválido.", nameof(authSecret));
        if (salt.Length != SaltLength) throw new ArgumentException("Sal inválido.", nameof(salt));

        var asPublic = ExportUncompressed(asKey);
        using var uaKey = ImportPublic(uaPublic);
        var ecdhSecret = asKey.DeriveRawSecretAgreement(uaKey.PublicKey);

        // IKM = HKDF(salt = auth_secret, ikm = ecdh_secret, info = "WebPush: info" 0x00 ua_public as_public, L = 32)
        var keyInfo = Concat(KeyInfoPrefix, uaPublic, asPublic);
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, ecdhSecret, 32, authSecret, keyInfo);
        var cek = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, salt, CekInfo);
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, salt, NonceInfo);

        // RFC 8188, secção 2: texto || 0x02 (delimitador do último registo) || zeros até padTo.
        // O navegador tira os zeros do fim e depois o delimitador; um texto maior que padTo não é cortado.
        var padded = new byte[Math.Max(plaintext.Length + 1, padTo)];
        plaintext.CopyTo(padded, 0);
        padded[plaintext.Length] = PaddingDelimiter;

        var ciphertext = new byte[padded.Length];
        var tag = new byte[TagLength];
        using (var aes = new AesGcm(cek, TagLength))
        {
            aes.Encrypt(nonce, padded, ciphertext, tag);
        }

        // Cabeçalho: salt (16) || rs (uint32, big endian) || idlen (1) || keyid (a chave pública do servidor).
        var header = new byte[SaltLength + 4 + 1 + asPublic.Length];
        salt.CopyTo(header, 0);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(SaltLength, 4), RecordSize);
        header[SaltLength + 4] = (byte)asPublic.Length;
        asPublic.CopyTo(header, SaltLength + 5);

        return Concat(header, ciphertext, tag);
    }

    /// <summary>Ponto não comprimido da P-256: 0x04 || X || Y (65 octetos).</summary>
    internal static byte[] ExportUncompressed(AsymmetricAlgorithm key)
    {
        var parameters = key switch
        {
            ECDiffieHellman ecdh => ecdh.ExportParameters(includePrivateParameters: false),
            ECDsa ecdsa => ecdsa.ExportParameters(includePrivateParameters: false),
            _ => throw new ArgumentException("Chave não é de curva elíptica.", nameof(key)),
        };
        return Concat([0x04], parameters.Q.X!, parameters.Q.Y!);
    }

    private static ECDiffieHellman ImportPublic(byte[] uncompressed) =>
        ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = uncompressed[1..33], Y = uncompressed[33..65] },
        });

    private static byte[] Concat(params byte[][] parts)
    {
        var result = new byte[parts.Sum(part => part.Length)];
        var offset = 0;
        foreach (var part in parts)
        {
            part.CopyTo(result, offset);
            offset += part.Length;
        }

        return result;
    }
}
