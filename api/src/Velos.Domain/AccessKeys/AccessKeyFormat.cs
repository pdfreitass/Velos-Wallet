using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Velos.Domain.AccessKeys;

/// <summary>
/// Formato da chave de acesso pessoal (spec 022, RN1): <c>vw_pat_</c> + 32 bytes aleatórios em
/// base64url, 50 caracteres ao todo. O banco guarda só o SHA-256 e os 4 últimos caracteres.
/// </summary>
/// <remarks>
/// SHA-256 simples, sem sal nem hash lento: com 256 bits aleatórios não há dicionário a testar, e o
/// hash precisa ser rápido porque roda em toda request do assistente (ADR 0031).
/// </remarks>
public static class AccessKeyFormat
{
    public const string Prefix = "vw_pat_";

    /// <summary>Bytes aleatórios da chave: 256 bits.</summary>
    public const int RandomBytes = 32;

    /// <summary>O prefixo e os 43 caracteres de 32 bytes em base64url, sem preenchimento.</summary>
    public const int Length = 50;

    /// <summary>Quantos caracteres do fim a lista mostra, para a pessoa reconhecer a chave.</summary>
    public const int VisibleSuffixLength = 4;

    /// <summary>Gera uma chave nova com o gerador criptográfico do sistema.</summary>
    public static string Generate()
    {
        Span<byte> random = stackalloc byte[RandomBytes];
        RandomNumberGenerator.Fill(random);
        return Prefix + Base64Url.EncodeToString(random);
    }

    /// <summary>
    /// Tem o formato de uma chave? Só a que tem vai ao banco: uma chave inventada fora do formato é
    /// recusada sem consulta.
    /// </summary>
    public static bool IsWellFormed(string? token)
    {
        if (token is null || token.Length != Length || !token.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var character in token.AsSpan(Prefix.Length))
        {
            if (!(char.IsAsciiLetterOrDigit(character) || character is '-' or '_'))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>O SHA-256 da chave inteira, como o banco guarda.</summary>
    public static byte[] Hash(string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return SHA256.HashData(Encoding.UTF8.GetBytes(token));
    }

    /// <summary>Os últimos caracteres, que a lista mostra como <c>••••abcd</c>.</summary>
    public static string LastFour(string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return token[^VisibleSuffixLength..];
    }
}
