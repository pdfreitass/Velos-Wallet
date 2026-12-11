using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Velos.Infrastructure.Push;

namespace Velos.Infrastructure.IntegrationTests.Push;

/// <summary>A identidade VAPID do servidor (RFC 8292).</summary>
public class VapidKeysTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 0, 0, 0, TimeSpan.Zero);
    private static readonly Uri Endpoint = new("https://web.push.apple.com/QGuQyavXutnMrd2yTkNoLnobO2BJ2tWlU2O7xhBcWpUj");

    [Fact]
    public void Without_a_private_key_push_is_off()
    {
        using var keys = VapidKeys.Create(null, "https://veloswallet.com.br");

        Assert.False(keys.IsConfigured);
        Assert.Null(keys.PublicKey);
    }

    [Theory]
    [InlineData("não é base64")]
    [InlineData("AAAA")]
    public void A_broken_private_key_stops_the_startup(string value) =>
        Assert.Throws<InvalidOperationException>(() => VapidKeys.Create(value, "https://veloswallet.com.br"));

    [Fact]
    public void The_public_key_comes_from_the_sec1_private_key()
    {
        using var original = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        using var keys = VapidKeys.Create(Convert.ToBase64String(original.ExportECPrivateKey()), "https://veloswallet.com.br");

        var expected = original.ExportParameters(false);
        var publicKey = Base64Url.DecodeFromChars(keys.PublicKey!);
        Assert.Equal(65, publicKey.Length);
        Assert.Equal(expected.Q.X, publicKey[1..33]);
        Assert.Equal(expected.Q.Y, publicKey[33..]);
    }

    [Fact]
    public void Pkcs8_is_also_accepted()
    {
        using var original = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        using var keys = VapidKeys.Create(Convert.ToBase64String(original.ExportPkcs8PrivateKey()), "https://veloswallet.com.br");

        Assert.True(keys.IsConfigured);
    }

    [Fact]
    public void The_token_is_an_es256_jwt_for_the_push_service_origin_valid_for_less_than_a_day()
    {
        using var original = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var keys = VapidKeys.Create(Convert.ToBase64String(original.ExportECPrivateKey()), "https://veloswallet.com.br");

        var token = keys.CreateToken(Endpoint, Now);

        var parts = token.Split('.');
        Assert.Equal(3, parts.Length);
        using var header = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[0]));
        using var payload = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[1]));
        Assert.Equal("ES256", header.RootElement.GetProperty("alg").GetString());
        Assert.Equal("https://web.push.apple.com", payload.RootElement.GetProperty("aud").GetString());
        Assert.Equal("https://veloswallet.com.br", payload.RootElement.GetProperty("sub").GetString());
        var expiry = DateTimeOffset.FromUnixTimeSeconds(payload.RootElement.GetProperty("exp").GetInt64());
        Assert.InRange(expiry, Now.AddHours(1), Now.AddHours(24));
        Assert.True(original.VerifyData(
            Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), Base64Url.DecodeFromChars(parts[2]), HashAlgorithmName.SHA256));
    }

    [Fact]
    public void The_authorization_header_carries_token_and_public_key()
    {
        using var original = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var keys = VapidKeys.Create(Convert.ToBase64String(original.ExportECPrivateKey()), "https://veloswallet.com.br");

        var header = keys.AuthorizationFor(Endpoint, Now);

        Assert.StartsWith("vapid t=", header, StringComparison.Ordinal);
        Assert.EndsWith($", k={keys.PublicKey}", header, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("http://localhost:3000")]
    [InlineData("veloswallet.com.br")]
    public void With_a_key_the_subject_must_be_https_or_mailto(string subject)
    {
        using var original = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var key = Convert.ToBase64String(original.ExportECPrivateKey());

        Assert.Throws<InvalidOperationException>(() => VapidKeys.Create(key, subject));
        using var mail = VapidKeys.Create(key, "mailto:contato@example.com");
        Assert.True(mail.IsConfigured);
    }
}
