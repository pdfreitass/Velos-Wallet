using Velos.Api.Configuration;

namespace Velos.Api.Tests;

/// <summary>
/// Depois de cada deploy os pedaços do front mudam de nome (hash). Se o navegador guardar um
/// index.html velho, ele pede pedaços que já não existem e a tela quebra. O index nunca é guardado
/// sem revalidar; os pedaços com hash, que nunca mudam de conteúdo, podem ficar um ano.
/// </summary>
public class StaticFileCachingTests
{
    [Theory]
    [InlineData("/index.html")]
    [InlineData("/")]
    [InlineData("/sw.js")]
    [InlineData("/manifest.webmanifest")]
    [InlineData("/favicon.ico")]
    public void Arquivos_sem_hash_revalidam_sempre(string path) =>
        Assert.Equal("no-cache", StaticFileCaching.CacheControlFor(path));

    [Theory]
    [InlineData("/assets/index-dYlqZOuW.js")]
    [InlineData("/assets/AuthLayout-COrAplZ-.js")]
    [InlineData("/assets/index-bT_8hRg9.css")]
    public void Arquivos_com_hash_ficam_um_ano(string path) =>
        Assert.Equal("public, max-age=31536000, immutable", StaticFileCaching.CacheControlFor(path));
}
