using Microsoft.AspNetCore.StaticFiles;

namespace Velos.Api.Configuration;

/// <summary>
/// Cache dos arquivos do front. A cada deploy os pedaços do Vite em <c>/assets</c> mudam de nome
/// (hash do conteúdo) e os antigos deixam de existir. Um index.html guardado pelo navegador pede
/// pedaços que sumiram e a tela quebra ("Failed to fetch dynamically imported module").
///
/// Por isso: o que tem hash no nome nunca muda e fica um ano; todo o resto (index.html, sw.js,
/// manifest, ícones) revalida a cada visita. Sem cabeçalho nenhum, o navegador adivinhava pela
/// data do arquivo e podia guardar o index velho.
/// </summary>
public static class StaticFileCaching
{
    private const string HashedAssets = "public, max-age=31536000, immutable";
    private const string AlwaysRevalidate = "no-cache";

    public static string CacheControlFor(string path) =>
        path.StartsWith("/assets/", StringComparison.OrdinalIgnoreCase) ? HashedAssets : AlwaysRevalidate;

    public static StaticFileOptions Options() => new()
    {
        OnPrepareResponse = context =>
            context.Context.Response.Headers.CacheControl =
                CacheControlFor(context.Context.Request.Path.Value ?? "/"),
    };
}
