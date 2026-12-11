using System.Buffers.Text;
using Velos.Domain.AccessKeys;

namespace Velos.Domain.Tests.AccessKeys;

/// <summary>Spec 022, RN1 a RN3: formato, hash, final e validade da chave de acesso pessoal.</summary>
public class AccessKeyRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_generated_key_has_the_prefix_50_characters_and_256_random_bits()
    {
        var key = AccessKeyFormat.Generate();

        Assert.StartsWith("vw_pat_", key, StringComparison.Ordinal);
        Assert.Equal(50, key.Length);
        Assert.True(AccessKeyFormat.IsWellFormed(key));
        Assert.Equal(32, Base64Url.DecodeFromChars(key.AsSpan(7)).Length);
    }

    [Fact]
    public void Two_generated_keys_are_never_the_same()
    {
        var keys = Enumerable.Range(0, 100).Select(_ => AccessKeyFormat.Generate()).ToHashSet();

        Assert.Equal(100, keys.Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("vw_pat_")]
    [InlineData("vw_PAT_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")] // prefixo com outra caixa
    [InlineData("xx_pat_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("vw_pat_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]   // 49 caracteres
    [InlineData("vw_pat_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")] // 51 caracteres
    [InlineData("vw_pat_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa+")]  // base64 comum, não url
    [InlineData("vw_pat_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa=")]
    [InlineData("vw_pat_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa ")]
    [InlineData("vw_pat_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaç")]
    public void A_key_outside_the_format_is_refused_without_reaching_the_database(string? key) =>
        Assert.False(AccessKeyFormat.IsWellFormed(key));

    [Fact]
    public void The_database_keeps_the_sha256_of_the_whole_key()
    {
        // Vetor oficial do SHA-256 (FIPS 180-2): "abc".
        Assert.Equal(
            "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            Convert.ToHexStringLower(AccessKeyFormat.Hash("abc")));
        var key = AccessKeyFormat.Generate();
        Assert.Equal(32, AccessKeyFormat.Hash(key).Length);
        Assert.Equal(AccessKeyFormat.Hash(key), AccessKeyFormat.Hash(key));
    }

    [Fact]
    public void The_list_shows_only_the_last_four_characters() =>
        Assert.Equal("wxyz", AccessKeyFormat.LastFour("vw_pat_abcdefghijklmnopqrstuvwxyz0123456789-_ABwxyz"));

    [Theory]
    [InlineData(30, true)]
    [InlineData(90, true)]
    [InlineData(365, true)]
    [InlineData(0, false)]
    [InlineData(7, false)]
    [InlineData(366, false)]
    [InlineData(-30, false)]
    public void Only_30_90_or_365_days_are_accepted(int days, bool allowed) =>
        Assert.Equal(allowed, AccessKeyRules.IsAllowedValidity(days));

    [Fact]
    public void The_status_comes_from_revocation_first_then_from_the_expiry()
    {
        Assert.Equal(AccessKeyStatus.Active, AccessKeyRules.StatusAt(Now, Now.AddDays(1), revokedAt: null));
        Assert.Equal(AccessKeyStatus.Expired, AccessKeyRules.StatusAt(Now, Now, revokedAt: null));
        Assert.Equal(AccessKeyStatus.Expired, AccessKeyRules.StatusAt(Now, Now.AddDays(-1), revokedAt: null));
        Assert.Equal(AccessKeyStatus.Revoked, AccessKeyRules.StatusAt(Now, Now.AddDays(-1), Now.AddDays(-2)));
        Assert.Equal(AccessKeyStatus.Revoked, AccessKeyRules.StatusAt(Now, Now.AddDays(30), Now));
    }
}
