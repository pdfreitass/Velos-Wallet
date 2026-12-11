namespace Velos.Api.Configuration;

public static class SecurityHeadersMiddleware
{
    /// <summary>
    /// Cabeçalhos de segurança em toda resposta (API e o SPA servido em produção), achado S6 da T23:
    /// nenhum site de terceiro embute o app num iframe (clickjacking em /redefinir-senha e, depois,
    /// nas telas financeiras), o navegador não "adivinha" tipo de arquivo e o endereço não vaza no
    /// Referer para outros sites. HSTS fica no Program.cs, só fora de Development.
    ///
    /// Spec 021 (achados VW-24 e VW-37): os cabeçalhos são gravados no <c>OnStarting</c>, ou seja, no
    /// instante em que a resposta sai. Gravados antes do <c>next</c>, eles sumiam das respostas 500:
    /// o tratador de exceção chama <c>Response.Clear()</c>, que apaga os cabeçalhos já postos. Por
    /// isso este middleware também vem ANTES do <c>UseExceptionHandler</c> no Program.cs.
    /// </summary>
    /// <param name="contentSecurityPolicy">
    /// A política pronta, de <see cref="ContentSecurityPolicy.Build"/>. Vem montada de fora porque
    /// depende do <c>index.html</c> servido e é calculada uma vez, no arranque — não a cada resposta.
    /// </param>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, string contentSecurityPolicy)
    {
        ArgumentException.ThrowIfNullOrEmpty(contentSecurityPolicy);

        return app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.XContentTypeOptions = "nosniff";
                headers.XFrameOptions = "DENY";
                headers.ContentSecurityPolicy = contentSecurityPolicy;
                headers["Referrer-Policy"] = "same-origin";
                // O app não usa câmera, microfone, localização, pagamento nem USB: nenhum script,
                // mesmo um injetado, consegue pedir esses acessos.
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
                // Uma janela aberta por outro site não consegue mexer nesta (window.opener), e nenhum
                // site de fora consegue embutir as respostas daqui como recurso.
                headers["Cross-Origin-Opener-Policy"] = "same-origin";
                headers["Cross-Origin-Resource-Policy"] = "same-origin";
                return Task.CompletedTask;
            });

            await next(context);
        });
    }
}
