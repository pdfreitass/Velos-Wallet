namespace Velos.Api.Configuration;

/// <summary>
/// CAPTCHA do login, cadastro, reenvio e recuperação (spec 021, achado VW-02), com Cloudflare
/// Turnstile. Quem confere o token é o Supabase, com o segredo guardado no painel dele; a API só
/// repassa o token e conta ao front qual é a chave PÚBLICA do widget.
/// </summary>
/// <remarks>
/// Ordem para ligar sem derrubar o login: (1) criar o widget no Turnstile; (2) pôr a site key em
/// <c>Captcha__TurnstileSiteKey</c> no .env da VPS e reiniciar a API — o front passa a mostrar o
/// widget e a mandar o token; (3) só então ligar o CAPTCHA no painel do Supabase com a secret key.
/// Ligar o (3) antes do (2) recusa todo login. Para desligar, a ordem inversa.
/// </remarks>
public sealed record CaptchaSettings(string? TurnstileSiteKey)
{
    /// <summary>Tokens do Turnstile têm até 2.048 caracteres; acima disso não é token.</summary>
    public const int MaxTokenLength = 2048;

    public bool Enabled => !string.IsNullOrWhiteSpace(TurnstileSiteKey);

    public static CaptchaSettings From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var siteKey = configuration["Captcha:TurnstileSiteKey"];
        return new CaptchaSettings(string.IsNullOrWhiteSpace(siteKey) ? null : siteKey.Trim());
    }

    /// <summary>Vazio ou grande demais vira nulo: o Supabase decide, e recusa se o CAPTCHA estiver ligado.</summary>
    public static string? Clean(string? token) =>
        string.IsNullOrWhiteSpace(token) || token.Length > MaxTokenLength ? null : token.Trim();
}
