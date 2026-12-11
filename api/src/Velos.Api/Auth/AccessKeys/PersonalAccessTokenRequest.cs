using System.Security.Claims;
using Velos.Domain.AccessKeys;

namespace Velos.Api.Auth.AccessKeys;

/// <summary>
/// Reconhece o pedido que se apresenta com uma chave de acesso pessoal (spec 022): cabeçalho
/// <c>Authorization: Bearer vw_pat_…</c>. É o mesmo teste no policy scheme, no CSRF, na renovação
/// e no portão: os quatro precisam concordar sobre quem é pedido de chave (RN6).
/// </summary>
internal static class PersonalAccessTokenRequest
{
    /// <summary>Nome do esquema de autenticação da chave.</summary>
    public const string Scheme = "VelosPat";

    /// <summary>Claim que marca o principal vindo de chave (o JWT do Supabase nunca traz "pat" aqui).</summary>
    public const string MethodClaim = "amr";

    public const string MethodValue = "pat";

    /// <summary>Claim com o id da chave: a partição do limite de 60 por minuto (RN7).</summary>
    public const string TokenIdClaim = "pat_id";

    private const string BearerPrefix = "Bearer ";

    /// <summary>
    /// O pedido trouxe uma chave? Basta o formato do cabeçalho: se a chave vale, quem decide é o
    /// handler, e o portão recusa a que não vale.
    /// </summary>
    public static bool IsPresent(HttpRequest request) => TryGetToken(request, out _);

    public static bool TryGetToken(HttpRequest request, out string token)
    {
        ArgumentNullException.ThrowIfNull(request);
        token = string.Empty;

        // Vários cabeçalhos Authorization chegam juntos, separados por vírgula: a "chave" resultante
        // não tem o formato e é recusada.
        var header = request.Headers.Authorization.ToString();
        if (!header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var candidate = header[BearerPrefix.Length..].Trim();
        if (!candidate.StartsWith(AccessKeyFormat.Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        token = candidate;
        return true;
    }

    /// <summary>O principal da request foi autenticado por uma chave (e não pelo cookie)?</summary>
    public static bool IsAccessKeyPrincipal(ClaimsPrincipal user) =>
        user.Identity is { IsAuthenticated: true, AuthenticationType: Scheme }
        && user.HasClaim(MethodClaim, MethodValue);
}
