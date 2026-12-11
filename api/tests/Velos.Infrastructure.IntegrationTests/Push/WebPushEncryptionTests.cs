using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Velos.Infrastructure.Push;

namespace Velos.Infrastructure.IntegrationTests.Push;

/// <summary>A cifra do Web Push contra o exemplo da secção 5 e do Apêndice A do RFC 8291 (ADR 0025).</summary>
public class WebPushEncryptionTests
{
    private const string Plaintext = "When I grow up, I want to be a watermelon";
    private const string AsPublic = "BP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8";
    private const string AsPrivate = "yfWPiYE-n46HLnH0KqZOF1fJJU3MYrct3AELtAQ-oRw";
    private const string UaPublic = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private const string UaPrivate = "q1dXpw3UpT5VOmu_cf_v6ih07Aems3njxI-JWgLcM94";
    private const string Salt = "DGv6ra1nlYgDCS1FRnbzlw";
    private const string AuthSecret = "BTBZMqHH6r4Tts7J_aSIgg";

    /// <summary>O corpo do pedido da secção 5 do RFC 8291.</summary>
    private const string ExpectedBody =
        "DGv6ra1nlYgDCS1FRnbzlwAAEABBBP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27ml" +
        "mlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A_yl95bQpu6cVPT" +
        "pK4Mqgkf1CXztLVBSt2Ks3oZwbuwXPXLWyouBWLVWGNWQexSgSxsj_Qulcy4a-fN";

    /// <summary>Cabeçalho do <c>aes128gcm</c> com a chave do servidor: sal (16) + rs (4) + idlen (1) + chave (65).</summary>
    private const int HeaderLength = 86;

    private const int TagLength = 16;

    [Fact]
    public void Matches_the_rfc_8291_example_byte_for_byte()
    {
        using var asKey = Import(AsPrivate, AsPublic);

        var body = WebPushEncryption.Encrypt(
            Encoding.ASCII.GetBytes(Plaintext), Decode(UaPublic), Decode(AuthSecret), asKey, Decode(Salt), padTo: 0);

        Assert.Equal(ExpectedBody, Base64Url.EncodeToString(body));
    }

    /// <summary>
    /// O serviço de push vê o tamanho do corpo cifrado. Preenchido até <see cref="WebPushEncryption.PaddedLength"/>,
    /// todo aviso sai com o mesmo tamanho e o serviço não distingue um do outro (RFC 8188, secção 2).
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(57)]
    [InlineData(WebPushEncryption.PaddedLength - 1)]
    public void Any_message_up_to_the_padded_length_leaves_with_the_same_size(int length)
    {
        var message = RandomNumberGenerator.GetBytes(length);

        var body = WebPushEncryption.Encrypt(message, Decode(UaPublic), Decode(AuthSecret));

        Assert.Equal(HeaderLength + WebPushEncryption.PaddedLength + TagLength, body.Length);
        Assert.Equal(message, DecryptAsBrowser(body));
    }

    [Theory]
    [InlineData(WebPushEncryption.PaddedLength)]
    [InlineData(1000)]
    [InlineData(WebPushEncryption.MaxPlaintextLength)]
    public void A_message_longer_than_the_padded_length_is_not_truncated(int length)
    {
        var message = RandomNumberGenerator.GetBytes(length);

        var body = WebPushEncryption.Encrypt(message, Decode(UaPublic), Decode(AuthSecret));

        Assert.Equal(HeaderLength + length + 1 + TagLength, body.Length);
        Assert.Equal(message, DecryptAsBrowser(body));
    }

    /// <summary>Um texto que já termina em zeros, ou num 0x02 seguido de zero, volta inteiro.</summary>
    [Theory]
    [InlineData(new byte[] { 0x41, 0x00, 0x00 })]
    [InlineData(new byte[] { 0x41, 0x02, 0x00 })]
    public void A_message_that_looks_like_padding_at_the_end_comes_back_whole(byte[] message)
    {
        var body = WebPushEncryption.Encrypt(message, Decode(UaPublic), Decode(AuthSecret));

        Assert.Equal(message, DecryptAsBrowser(body));
    }

    [Fact]
    public void The_largest_padding_fills_exactly_one_record()
    {
        using var asKey = Import(AsPrivate, AsPublic);

        var body = WebPushEncryption.Encrypt(
            [0x41], Decode(UaPublic), Decode(AuthSecret), asKey, Decode(Salt), WebPushEncryption.MaxPlaintextLength + 1);

        Assert.Equal(4096, body.Length);
        Assert.Equal([0x41], DecryptAsBrowser(body));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(WebPushEncryption.MaxPlaintextLength + 2)]
    public void A_padding_that_does_not_fit_one_record_is_refused(int padTo)
    {
        using var asKey = Import(AsPrivate, AsPublic);

        Assert.Throws<ArgumentOutOfRangeException>(() => WebPushEncryption.Encrypt(
            [0x41], Decode(UaPublic), Decode(AuthSecret), asKey, Decode(Salt), padTo));
    }

    [Fact]
    public void With_a_random_key_and_salt_the_browser_can_decrypt_it()
    {
        var message = Encoding.UTF8.GetBytes("""{"title":"Velos Wallet","body":"Já anotou os gastos de hoje?"}""");

        var first = WebPushEncryption.Encrypt(message, Decode(UaPublic), Decode(AuthSecret));
        var second = WebPushEncryption.Encrypt(message, Decode(UaPublic), Decode(AuthSecret));

        Assert.Equal(message, DecryptAsBrowser(first));
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void A_message_too_big_for_one_record_is_refused() =>
        Assert.Throws<ArgumentException>(() => WebPushEncryption.Encrypt(
            new byte[WebPushEncryption.MaxPlaintextLength + 1], Decode(UaPublic), Decode(AuthSecret)));

    /// <summary>
    /// O lado do navegador (RFC 8291, secção 3.4), para provar a ida e volta. Tira o preenchimento como
    /// manda o RFC 8188, secção 2: os zeros do fim e, antes deles, o delimitador 0x02 do último registo.
    /// </summary>
    private static byte[] DecryptAsBrowser(byte[] body)
    {
        var salt = body[..16];
        var idLength = body[20];
        var asPublic = body[21..(21 + idLength)];
        var payload = body[(21 + idLength)..];

        using var ua = Import(UaPrivate, UaPublic);
        using var sender = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = asPublic[1..33], Y = asPublic[33..65] },
        });
        var ecdh = ua.DeriveRawSecretAgreement(sender.PublicKey);
        var keyInfo = Encoding.ASCII.GetBytes("WebPush: info\0").Concat(Decode(UaPublic)).Concat(asPublic).ToArray();
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, ecdh, 32, Decode(AuthSecret), keyInfo);
        var cek = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 16, salt, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"));
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 12, salt, Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"));

        var record = new byte[payload.Length - 16];
        using var aes = new AesGcm(cek, 16);
        aes.Decrypt(nonce, payload[..^16], payload[^16..], record);

        var delimiter = Array.FindLastIndex(record, octet => octet != 0x00);
        Assert.True(delimiter >= 0, "O registo não tem delimitador.");
        Assert.Equal(0x02, record[delimiter]);
        return record[..delimiter];
    }

    private static ECDiffieHellman Import(string privateKey, string publicKey)
    {
        var point = Decode(publicKey);
        return ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = Decode(privateKey),
            Q = new ECPoint { X = point[1..33], Y = point[33..65] },
        });
    }

    private static byte[] Decode(string value) => Base64Url.DecodeFromChars(value);
}
