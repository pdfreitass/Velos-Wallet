using Velos.Application.Auth;

namespace Velos.Api.Auth;

/// <summary>
/// Sessão em cookies httpOnly (ADR 0013): o JavaScript da página nunca enxerga os tokens.
/// SameSite=Lax + header CSRF obrigatório nas mutações (<see cref="CsrfHeaderMiddleware"/>).
/// </summary>
/// <remarks>
/// Spec 021 (achado VW-23): os nomes levam prefixo. O navegador só aceita um cookie
/// <c>__Host-</c> se ele vier com <c>Secure</c>, <c>Path=/</c> e sem <c>Domain</c>; e um
/// <c>__Secure-</c> só com <c>Secure</c>. Assim um subdomínio (hoje ou no futuro) não consegue
/// gravar uma sessão sua por cima da nossa. O refresh token vive em <c>/api</c>, caminho que o
/// <c>__Host-</c> não permite, e por isso leva <c>__Secure-</c>.
/// <para>
/// Transição: quem entrou antes da mudança ainda tem os cookies sem prefixo. A leitura aceita os
/// dois nomes; a escrita grava só o novo e apaga o antigo. Depois de 30 dias (a vida do refresh
/// token) os nomes antigos podem sair do código.
/// </para>
/// </remarks>
internal static class SessionCookies
{
    public const string AccessToken = "__Host-velos_at";
    public const string RefreshToken = "__Secure-velos_rt";

    /// <summary>Nomes de antes da spec 021: só lidos e apagados, nunca gravados.</summary>
    public const string LegacyAccessToken = "velos_at";
    public const string LegacyRefreshToken = "velos_rt";

    /// <summary>O refresh token só viaja para a API, nunca para as páginas do SPA.</summary>
    private const string RefreshTokenPath = "/api";

    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(30);

    /// <summary>Token renovado NESTA request (o cookie novo só chega ao navegador na resposta).</summary>
    private const string FreshAccessTokenItem = "velos.fresh_access_token";

    public static void Write(HttpContext context, AuthSession session)
    {
        context.Response.Cookies.Append(
            AccessToken, session.AccessToken, Options("/", TimeSpan.FromSeconds(session.ExpiresInSeconds)));
        context.Response.Cookies.Append(
            RefreshToken, session.RefreshToken, Options(RefreshTokenPath, RefreshTokenLifetime));
        DeleteLegacy(context);
        context.Items[FreshAccessTokenItem] = session.AccessToken;
    }

    public static void Clear(HttpContext context)
    {
        context.Response.Cookies.Delete(AccessToken, Options("/", maxAge: null));
        context.Response.Cookies.Delete(RefreshToken, Options(RefreshTokenPath, maxAge: null));
        DeleteLegacy(context);
        context.Items.Remove(FreshAccessTokenItem);
    }

    public static string? ReadAccessToken(HttpContext context) =>
        context.Items[FreshAccessTokenItem] as string ?? ReadRequestAccessToken(context);

    /// <summary>
    /// Só o que veio do navegador, sem o token renovado nesta request. O nome antigo (velos_at) NÃO
    /// é lido: sem prefixo, um subdomínio poderia plantá-lo com Domain= e fixar uma sessão. Sem ele,
    /// o middleware renova pelo refresh token e grava os nomes novos.
    /// </summary>
    public static string? ReadRequestAccessToken(HttpContext context) =>
        NonEmpty(context.Request.Cookies[AccessToken]);

    /// <summary>
    /// O refresh token antigo (velos_rt) ainda é lido na transição, para ninguém ser deslogado pelo
    /// deploy; vale só quando o novo não veio, e é trocado pelo nome novo na primeira renovação.
    /// Sai em 2027-01-11 (tarefa T11 da spec 021).
    /// </summary>
    public static string? ReadRefreshToken(HttpContext context) =>
        NonEmpty(context.Request.Cookies[RefreshToken]) ?? NonEmpty(context.Request.Cookies[LegacyRefreshToken]);

    /// <summary>Apaga os nomes antigos só se vieram: nada de Set-Cookie à toa em cada resposta.</summary>
    private static void DeleteLegacy(HttpContext context)
    {
        if (context.Request.Cookies.ContainsKey(LegacyAccessToken))
        {
            context.Response.Cookies.Delete(LegacyAccessToken, Options("/", maxAge: null));
        }

        if (context.Request.Cookies.ContainsKey(LegacyRefreshToken))
        {
            context.Response.Cookies.Delete(LegacyRefreshToken, Options(RefreshTokenPath, maxAge: null));
        }
    }

    private static string? NonEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    private static CookieOptions Options(string path, TimeSpan? maxAge) => new()
    {
        HttpOnly = true,
        Secure = true, // localhost conta como contexto seguro: funciona em http://localhost:3000
        SameSite = SameSiteMode.Lax,
        Path = path,
        MaxAge = maxAge,
        IsEssential = true,
    };
}
