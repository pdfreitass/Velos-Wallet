using System.Globalization;
using Microsoft.AspNetCore.DataProtection;

namespace Velos.Api.Auth;

/// <summary>
/// Cookies de curta duração dos fluxos que saem do app e voltam: redefinição de senha (T19),
/// Google (T20) e confirmação de cadastro (spec 013).
///
/// Todos são httpOnly E <b>protegidos com Data Protection</b>. O httpOnly só impede o JavaScript da
/// página de ler; não impede o dono do navegador de FORJAR um cookie na mão. Como o
/// <c>__Secure-velos_pw_reset</c> é justamente o que autoriza trocar a senha sem saber a atual, um valor em
/// texto puro seria uma porta aberta para quem pegasse um computador com a sessão aberta.
/// A proteção é com prazo: o valor expira sozinho, mesmo que o cookie continue no navegador.
///
/// Os verifiers têm cookies e <b>propósitos diferentes</b> de propósito. Com um purpose só, um
/// código devolvido pelo Google poderia ser trocado em <c>/auth/confirm</c> e render um ticket de
/// redefinição — virando uma troca de senha sem saber a senha atual. O verifier do cadastro segue
/// a mesma regra: um código de confirmação não pode ser trocado no fluxo de redefinição, e
/// vice-versa.
/// </summary>
/// <remarks>
/// Pública (e não <c>internal</c> como <see cref="SessionCookies"/>) só porque aparece na assinatura
/// das ações do controller, que o ASP.NET exige públicas.
/// </remarks>
public sealed class AuthFlowCookies(IDataProtectionProvider provider)
{
    // Spec 021 (achado VW-23): com prefixo, um subdomínio não consegue gravar estes cookies por
    // cima dos nossos. Os de path "/" levam __Host-; o ticket vive em /api e leva __Secure-.
    private const string ResetVerifierName = "__Host-velos_pkce";
    private const string OAuthVerifierName = "__Host-velos_oauth";
    private const string SignupVerifierName = "__Host-velos_signup";
    private const string TicketName = "__Secure-velos_pw_reset";

    /// <summary>
    /// Os nomes de antes da spec 021, só lidos e apagados: um fluxo começado antes do deploy
    /// (link de email com até 1 hora de vida) ainda termina. Podem sair do código depois de um dia.
    /// </summary>
    private static readonly Dictionary<string, string> LegacyNames = new(StringComparer.Ordinal)
    {
        [ResetVerifierName] = "velos_pkce",
        [OAuthVerifierName] = "velos_oauth",
        [SignupVerifierName] = "velos_signup",
        [TicketName] = "velos_pw_reset",
    };

    /// <summary>Os verifiers voltam em navegações para <c>/auth/*</c>, fora de <c>/api</c>.</summary>
    private const string FlowPath = "/";

    /// <summary>O ticket só é usado por <c>PUT /api/auth/password</c>.</summary>
    private const string TicketPath = "/api";

    /// <summary>Acompanha o prazo padrão do link do Supabase (mailer_otp_exp, 1 hora).</summary>
    private static readonly TimeSpan ResetVerifierLifetime = TimeSpan.FromHours(1);

    /// <summary>O link de confirmação de cadastro vale o mesmo que o de redefinição.</summary>
    private static readonly TimeSpan SignupVerifierLifetime = TimeSpan.FromHours(1);

    /// <summary>Tempo de ir ao Google, escolher a conta e voltar.</summary>
    private static readonly TimeSpan OAuthVerifierLifetime = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Tempo de escolher e digitar uma senha nova, não mais do que isso. Era 15 minutos; caiu para 5
    /// na spec 021 (achado VW-34): o ticket não tem registro no servidor, então uma cópia dele vale
    /// até vencer, e quanto menor a janela, menor o reaproveitamento possível.
    /// </summary>
    private static readonly TimeSpan TicketLifetime = TimeSpan.FromMinutes(5);

    private readonly ITimeLimitedDataProtector _reset =
        provider.CreateProtector("Velos.PasswordReset.Pkce").ToTimeLimitedDataProtector();

    private readonly ITimeLimitedDataProtector _oauth =
        provider.CreateProtector("Velos.Google.Pkce").ToTimeLimitedDataProtector();

    private readonly ITimeLimitedDataProtector _signup =
        provider.CreateProtector("Velos.Signup.Pkce").ToTimeLimitedDataProtector();

    private readonly ITimeLimitedDataProtector _ticket =
        provider.CreateProtector("Velos.PasswordReset.Ticket").ToTimeLimitedDataProtector();

    public void WriteResetVerifier(HttpContext context, string verifier) =>
        Write(context, ResetVerifierName, FlowPath, _reset, verifier, ResetVerifierLifetime);

    public string? ReadResetVerifier(HttpContext context) =>
        Unprotect(_reset, ReadCookie(context, ResetVerifierName));

    public void ClearResetVerifier(HttpContext context) => Clear(context, ResetVerifierName, FlowPath);

    public void WriteOAuthVerifier(HttpContext context, string verifier) =>
        Write(context, OAuthVerifierName, FlowPath, _oauth, verifier, OAuthVerifierLifetime);

    public string? ReadOAuthVerifier(HttpContext context) =>
        Unprotect(_oauth, ReadCookie(context, OAuthVerifierName));

    public void ClearOAuthVerifier(HttpContext context) => Clear(context, OAuthVerifierName, FlowPath);

    public void WriteSignupVerifier(HttpContext context, string verifier) =>
        Write(context, SignupVerifierName, FlowPath, _signup, verifier, SignupVerifierLifetime);

    public string? ReadSignupVerifier(HttpContext context) =>
        Unprotect(_signup, ReadCookie(context, SignupVerifierName));

    public void ClearSignupVerifier(HttpContext context) => Clear(context, SignupVerifierName, FlowPath);

    /// <summary>
    /// Se o cookie do verifier de cadastro CHEGOU, mesmo que não desproteja. Serve para separar
    /// "nunca houve cookie" (outro navegador, o caso comum) de "veio um cookie que não presta"
    /// (adulterado, de outro fluxo ou vencido) — o desfecho é o mesmo, mas o segundo é sinal de
    /// ataque e precisa aparecer no log.
    /// </summary>
    public static bool HasSignupVerifierCookie(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return !string.IsNullOrEmpty(ReadCookie(context, SignupVerifierName));
    }

    /// <summary>Autoriza a troca de senha, e só para este usuário.</summary>
    public void WriteTicket(HttpContext context, Guid userId) =>
        Write(context, TicketName, TicketPath, _ticket, userId.ToString(), TicketLifetime);

    public Guid? ReadTicket(HttpContext context) =>
        Unprotect(_ticket, ReadCookie(context, TicketName)) is { } value
        && Guid.TryParse(value, CultureInfo.InvariantCulture, out var userId)
            ? userId
            : null;

    public void ClearTicket(HttpContext context) => Clear(context, TicketName, TicketPath);

    private static void Write(
        HttpContext context, string name, string path, ITimeLimitedDataProtector protector, string value, TimeSpan lifetime)
    {
        context.Response.Cookies.Append(name, protector.Protect(value, lifetime), Options(path, lifetime));
        DeleteLegacy(context, name, path);
    }

    private static void Clear(HttpContext context, string name, string path)
    {
        context.Response.Cookies.Delete(name, Options(path, maxAge: null));
        DeleteLegacy(context, name, path);
    }

    /// <summary>O nome novo primeiro; o antigo só enquanto houver fluxo começado antes da spec 021.</summary>
    private static string? ReadCookie(HttpContext context, string name) =>
        context.Request.Cookies[name] is { Length: > 0 } value ? value : context.Request.Cookies[LegacyNames[name]];

    /// <summary>Apaga o nome antigo só se ele veio: nada de Set-Cookie à toa.</summary>
    private static void DeleteLegacy(HttpContext context, string name, string path)
    {
        var legacy = LegacyNames[name];
        if (context.Request.Cookies.ContainsKey(legacy))
        {
            context.Response.Cookies.Delete(legacy, Options(path, maxAge: null));
        }
    }

    /// <summary>Valor adulterado, de outro fluxo ou vencido é tratado como ausente — nunca como exceção.</summary>
    private static string? Unprotect(ITimeLimitedDataProtector protector, string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        try
        {
            return protector.Unprotect(value);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    private static CookieOptions Options(string path, TimeSpan? maxAge) => new()
    {
        HttpOnly = true,
        Secure = true,
        // Lax: o cookie precisa sobreviver à volta do link do email e do Google, que são
        // navegações de cima (GET).
        SameSite = SameSiteMode.Lax,
        Path = path,
        MaxAge = maxAge,
        IsEssential = true,
    };
}
