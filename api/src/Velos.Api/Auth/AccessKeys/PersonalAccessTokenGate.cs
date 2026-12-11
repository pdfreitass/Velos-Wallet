using Velos.Application.Auth;
using Velos.Application.Common;

namespace Velos.Api.Auth.AccessKeys;

/// <summary>
/// Marca uma ação da API como aberta à chave de acesso pessoal (spec 022, RN4). Sem ela, a chave
/// recebe 403: ação nova nasce fechada para as chaves, como a rota nova nasce privada (ADR 0015).
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class AllowPersonalAccessTokenAttribute : Attribute;

/// <summary>
/// Portão das chaves (spec 022, RN4 a RN6), entre o rate limit e a autorização. Um pedido com
/// <c>Bearer vw_pat_</c> dispensou o CSRF e a renovação; por isso aqui ele OU é uma chave válida
/// numa ação marcada, OU é recusado, inclusive nas rotas públicas (<c>[AllowAnonymous]</c> não abre
/// a porta para a chave: o portão vem antes da autorização).
/// </summary>
internal sealed class PersonalAccessTokenGate(RequestDelegate next)
{
    private static readonly AppError Invalid = new(
        "pat_invalid", ErrorKind.Unauthorized, "Chave de acesso inválida, vencida ou revogada.");

    private static readonly AppError ScopeDenied = new(
        "pat_scope_denied", ErrorKind.Forbidden, "Esta chave de acesso não pode usar esta função do app.");

    public async Task InvokeAsync(HttpContext context, IProblemDetailsService problems)
    {
        if (!PersonalAccessTokenRequest.IsPresent(context.Request))
        {
            await next(context);
            return;
        }

        if (!PersonalAccessTokenRequest.IsAccessKeyPrincipal(context.User))
        {
            var failure = context.Items[PersonalAccessTokenHandler.FailureItem] as AccessKeyFailure? ?? AccessKeyFailure.Invalid;
            var (status, error) = failure switch
            {
                AccessKeyFailure.RateLimited => (StatusCodes.Status429TooManyRequests, AuthErrors.RateLimited),
                AccessKeyFailure.Unavailable => (StatusCodes.Status503ServiceUnavailable, CommonErrors.DatabaseUnavailable),
                _ => (StatusCodes.Status401Unauthorized, Invalid),
            };
            if (status == StatusCodes.Status401Unauthorized)
            {
                context.Response.Headers.WWWAuthenticate = "Bearer error=\"invalid_token\"";
            }

            await WriteAsync(context, problems, status, error);
            return;
        }

        if (context.GetEndpoint()?.Metadata.GetMetadata<AllowPersonalAccessTokenAttribute>() is null)
        {
            await WriteAsync(context, problems, StatusCodes.Status403Forbidden, ScopeDenied);
            return;
        }

        await next(context);
    }

    private static async Task WriteAsync(HttpContext context, IProblemDetailsService problems, int status, AppError error)
    {
        context.Response.StatusCode = status;
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails =
            {
                Status = status,
                Title = status switch
                {
                    StatusCodes.Status401Unauthorized => "Chave de acesso recusada",
                    StatusCodes.Status403Forbidden => "Fora do alcance da chave",
                    StatusCodes.Status429TooManyRequests => "Muitas requisições",
                    _ => "Serviço indisponível",
                },
                Detail = error.Message,
                Extensions = { ["code"] = error.Code },
            },
        });
    }
}
