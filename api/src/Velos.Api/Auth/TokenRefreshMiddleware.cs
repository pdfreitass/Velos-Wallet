using System.Threading.RateLimiting;
using Microsoft.IdentityModel.JsonWebTokens;
using Velos.Api.Auth.AccessKeys;
using Velos.Api.Configuration;
using Velos.Application.Abstractions;
using Velos.Application.Auth;
using Velos.Application.Common;

namespace Velos.Api.Auth;

/// <summary>
/// Renova a sessão antes da autenticação: se o access token falta ou vence em menos de 1 minuto
/// e existe refresh token, pede um novo par ao Supabase e regrava os cookies.
/// </summary>
/// <remarks>
/// O cookie de refresh chega de qualquer um, inclusive inventado, em rotas sem rate limit. Cada
/// tentativa é uma chamada da API ao Supabase, que limita por IP — o IP da API, igual para todos.
/// Por isso as tentativas têm limite por IP aqui (achado SEC-001 da T15); acima dele a request
/// segue sem renovar e, com o token vencido, cai em 401.
///
/// A permissão do limite só é cobrada de quem faz a chamada de verdade, dentro do
/// <see cref="RefreshCoalescer"/>: as requests paralelas que só esperam o resultado compartilhado
/// não gastam a cota (spec 021). Antes, uma tela com 8 chamadas gastava 8 das 30 por minuto.
/// </remarks>
internal sealed class TokenRefreshMiddleware(RequestDelegate next)
{
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromMinutes(1);
    private static readonly JsonWebTokenHandler TokenReader = new();
    private static readonly PartitionedRateLimiter<HttpContext> RefreshLimiter = RateLimitingSetup.CreateRefreshLimiter();

    /// <summary>Limite de renovações atingido: não é erro da sessão, por isso não apaga cookie.</summary>
    private static readonly AppError RefreshSkipped = new(
        "refresh_skipped", ErrorKind.TooManyRequests, "Muitas renovações de sessão a partir deste endereço.");

    public async Task InvokeAsync(
        HttpContext context, IIdentityProvider identity, TimeProvider time, RefreshCoalescer coalescer)
    {
        if (ShouldTryRefresh(context, time.GetUtcNow())
            && SessionCookies.ReadRefreshToken(context) is { Length: > 0 } refreshToken)
        {
            // Sem o RequestAborted de propósito: a renovação é compartilhada com as requests
            // paralelas (RefreshCoalescer), e uma aba fechada não pode cancelar a das outras.
            var refreshed = await coalescer.RefreshAsync(refreshToken, async () =>
            {
                using var lease = RefreshLimiter.AttemptAcquire(context);
                return lease.IsAcquired
                    ? await identity.RefreshAsync(refreshToken, CancellationToken.None)
                    : Result.Failure<AuthSession>(RefreshSkipped);
            });
            if (refreshed.IsSuccess)
            {
                SessionCookies.Write(context, refreshed.Value);
            }
            else if (refreshed.Error!.Kind == ErrorKind.Unauthorized)
            {
                // Refresh revogado ou expirado: a sessão acabou de vez.
                SessionCookies.Clear(context);
            }

            // Supabase fora do ar ou limite atingido: segue sem renovar; se o token já venceu, a
            // request cai em 401. Falha não fica no coalescer, então a próxima request tenta de novo.
        }

        await next(context);
    }

    private static bool ShouldTryRefresh(HttpContext context, DateTimeOffset now)
    {
        var path = context.Request.Path;
        // Pedido com chave de acesso (spec 022, RN6) não usa a sessão do cookie: nada a renovar.
        if (PersonalAccessTokenRequest.IsPresent(context.Request))
        {
            return false;
        }

        if (!path.StartsWithSegments("/api") || path.StartsWithSegments("/api/auth") || path.StartsWithSegments("/api/health"))
        {
            return false;
        }

        var accessToken = SessionCookies.ReadRequestAccessToken(context);
        if (string.IsNullOrEmpty(accessToken) || !TokenReader.CanReadToken(accessToken))
        {
            return true;
        }

        // Só lê a validade, sem conferir a assinatura: quem valida o token é o JwtBearer, logo depois.
        return TokenReader.ReadJsonWebToken(accessToken).ValidTo <= now.UtcDateTime + RefreshMargin;
    }
}
