using Velos.Api.Auth.AccessKeys;

namespace Velos.Api.Auth;

/// <summary>
/// Proteção contra CSRF: toda mutação em /api exige o header <c>X-Velos-Csrf: 1</c>. Um formulário
/// ou link de outro site não consegue enviar header customizado, e um fetch de outra origem com esse
/// header é barrado pelo navegador (não há CORS liberado). Soma-se ao SameSite=Lax dos cookies.
/// Também exige o header num GET que entrega um arquivo com dado pessoal (<see cref="GetsThatNeedIt"/>):
/// sem ele, um link em outro site faria o navegador baixar o extrato inteiro sem a pessoa pedir.
/// </summary>
internal sealed class CsrfHeaderMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Velos-Csrf";

    /// <summary>GETs que o app só chama por <c>fetch</c> e que um link de fora não pode disparar.</summary>
    private static readonly PathString[] GetsThatNeedIt = [new("/api/me/exportar")];

    public async Task InvokeAsync(HttpContext context, IProblemDetailsService problems)
    {
        var request = context.Request;

        // Chave de acesso (spec 022, RN6): o navegador nunca manda o cabeçalho Authorization sozinho,
        // e um fetch de outra origem com ele é barrado (sem CORS). O pedido com chave também não usa
        // cookie. O portão recusa depois a chave que não vale, em qualquer rota.
        if (PersonalAccessTokenRequest.IsPresent(request))
        {
            await next(context);
            return;
        }

        var isMutation = !(HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)
            || HttpMethods.IsOptions(request.Method));
        var needsIt = isMutation
            ? request.Path.StartsWithSegments("/api")
            : Array.Exists(GetsThatNeedIt, path => request.Path.StartsWithSegments(path, StringComparison.OrdinalIgnoreCase));

        if (needsIt && request.Headers[HeaderName] != "1")
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await problems.WriteAsync(new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails =
                {
                    Title = "Requisição recusada",
                    Detail = "Requisição sem o cabeçalho de segurança do app.",
                    Extensions = { ["code"] = "csrf_header_missing" },
                },
            });
            return;
        }

        await next(context);
    }
}
