using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Velos.Api.Auth.AccessKeys;
using Velos.Application.Auth;

namespace Velos.Api.Configuration;

/// <summary>
/// Limite de requisições por IP nas rotas que chamam o Supabase Auth (achado S2 da T23).
///
/// Por que na API: o Supabase é chamado servidor a servidor, então o limite por IP DELE enxerga um IP
/// só, o da API. Sem este limite, um atacante esgotaria a cota de /token, /signup ou de envio de
/// email e ninguém mais entraria, se cadastraria ou recuperaria a senha. Também freia testar uma
/// senha em muitos emails, que o bloqueio por email (ADR 0014) não pega.
///
/// Em produção o IP só é o do cliente com ForwardedHeaders restrito ao proxy (checklist do deploy).
/// </summary>
public static class RateLimitingSetup
{
    /// <summary>Entrar, criar conta, Google e as voltas dos links: <see cref="AuthPermitsPerMinute"/> por minuto por IP.</summary>
    public const string Auth = "auth";

    /// <summary>
    /// 30 por minuto por IP (era 10 até 2026-12-10). No 4G muita gente sai pelo mesmo IP da operadora
    /// (CGNAT), e 10 bloqueava pessoas que não fizeram nada. O bloqueio por email (ADR 0014) continua a
    /// travar a força bruta numa conta: 5 falhas e o email bloqueia, seja qual for o IP.
    /// </summary>
    public const int AuthPermitsPerMinute = 30;

    /// <summary>Pedir email de recuperação: 3 a cada 15 minutos por IP (cada um gasta cota de email).</summary>
    public const string PasswordReset = "password-reset";

    /// <summary>
    /// Reenviar a confirmação de cadastro: 3 a cada 15 minutos por IP. Mesma razão e mesmo valor
    /// do <see cref="PasswordReset"/> — cada chamada gasta cota de email. Com a política
    /// <see cref="Auth"/> (30/min) seriam 450 em 15 minutos: daria para encher a caixa de uma
    /// vítima e, pior, esgotar a cota de envio do projeto, derrubando cadastro E recuperação.
    /// </summary>
    public const string SignUpResend = "signup-resend";

    /// <summary>
    /// "Enviar teste" dos lembretes (spec 018, RN10): 5 a cada 15 minutos por pessoa. Cada um é um
    /// pedido a um serviço de push de terceiros; sem limite, daria para usar a API para martelá-los.
    /// </summary>
    public const string PushTest = "push-test";

    /// <summary>
    /// Importação de extrato (spec 021, achado VW-16): 10 por minuto por pessoa, somando a
    /// pré-visualização e a confirmação. Cada uma lê até 1 MB e até 500 linhas; quem importa de
    /// verdade faz uma ou duas por vez.
    /// </summary>
    public const string Import = "import";

    /// <summary>
    /// Baixar os próprios dados (spec 014, revisão de segurança): uma exportação montada por vez na
    /// API inteira, e até 3 na fila. Cada uma pode ocupar dezenas de MB de memória (o contêiner tem
    /// 512 MB); a fila curta segura o abuso sem recusar quem baixa de verdade, que é raro.
    /// </summary>
    public const string Export = "export";

    /// <summary>
    /// Radar de assinaturas (spec 027, revisão de segurança): uma consulta por vez por pessoa, e até 2
    /// na fila. Ela lê 6 meses de despesas; repetida em paralelo por uma conta cheia, seguraria as
    /// conexões do banco que o login também usa.
    /// </summary>
    public const string Radar = "radar";

    /// <summary>
    /// Contas fixas (spec 030, revisão de segurança): um pedido por vez por pessoa, e até 5 na fila. Cada um compara
    /// os nomes das contas fixas com os lançamentos recentes. A fila é maior que a do radar porque o Início também
    /// pede, e cada marcação pede de novo.
    /// </summary>
    public const string FixedItems = "fixed-items";

    /// <summary>Teto geral de qualquer rota /api: 300 por minuto por pessoa (ou por IP, sem sessão).</summary>
    public const int GlobalPermitsPerMinute = 300;

    /// <summary>Chave de acesso (spec 022, RN7): 60 por minuto por chave, somados ao teto da pessoa.</summary>
    public const int AccessKeyPermitsPerMinute = 60;

    /// <summary>
    /// Chave de acesso (spec 022, RN7): 120 tentativas por minuto por IP, contadas ANTES de o
    /// handler consultar o banco. O dobro do limite de uma chave: folga para duas chaves no mesmo IP.
    /// </summary>
    public const int AccessKeyLookupsPerMinute = 120;

    /// <summary>
    /// Consultas de chave ao banco ao mesmo tempo, somando todos os IPs (revisão de segurança da spec
    /// 022): mesmo com muitos endereços, as chaves inventadas não tomam o pool de conexões.
    /// </summary>
    public const int AccessKeyConcurrentLookups = 16;

    public const int AccessKeyLookupQueue = 64;

    public static IServiceCollection AddVelosRateLimiting(this IServiceCollection services) =>
        services.AddSingleton<SignOutLimiter>().AddRateLimiter(options =>
        {
            options.AddPolicy(Auth, context => PerIp(context, permits: AuthPermitsPerMinute, TimeSpan.FromMinutes(1)));
            options.AddPolicy(PasswordReset, context => PerIp(context, permits: 3, TimeSpan.FromMinutes(15)));
            options.AddPolicy(SignUpResend, context => PerIp(context, permits: 3, TimeSpan.FromMinutes(15)));
            options.AddPolicy(Import, context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirst("sub")?.Value ?? ClientPartitionKey(context.Connection.RemoteIpAddress),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            options.AddPolicy(Export, _ => RateLimitPartition.GetConcurrencyLimiter(
                "export",
                _ => new ConcurrencyLimiterOptions
                {
                    PermitLimit = 1, QueueLimit = 3, QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                }));
            options.AddPolicy(Radar, context => RateLimitPartition.GetConcurrencyLimiter(
                context.User.FindFirst("sub")?.Value ?? ClientPartitionKey(context.Connection.RemoteIpAddress),
                _ => new ConcurrencyLimiterOptions
                {
                    PermitLimit = 1, QueueLimit = 2, QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                }));
            options.AddPolicy(FixedItems, context => RateLimitPartition.GetConcurrencyLimiter(
                context.User.FindFirst("sub")?.Value ?? ClientPartitionKey(context.Connection.RemoteIpAddress),
                _ => new ConcurrencyLimiterOptions
                {
                    PermitLimit = 1, QueueLimit = 5, QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                }));
            options.AddPolicy(PushTest, context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirst("sub")?.Value ?? ClientPartitionKey(context.Connection.RemoteIpAddress),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(15), QueueLimit = 0 }));

            // Teto geral de /api (achado SEC-003 da T15): por pessoa (sub do JWT já validado, pois o
            // UseRateLimiter vem depois do UseAuthentication) ou, sem sessão, por IP. Folgado para o uso
            // normal; só segura abuso. As políticas acima continuam valendo por cima deste teto.
            //
            // A chave de acesso (spec 022) conta nos dois: no seu próprio teto, de 60 por minuto, e no da
            // pessoa, como o navegador. O da chave vem PRIMEIRO: o encadeado pede na ordem, e a janela
            // fixa não devolve a permissão quando o seguinte recusa. Na ordem inversa, cada pedido
            // recusado da chave gastaria o teto da pessoa, e um assistente em laço travaria o app dela.
            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    context.User.FindFirst(PersonalAccessTokenRequest.TokenIdClaim)?.Value is { } keyId
                        ? RateLimitPartition.GetFixedWindowLimiter(
                            $"pat:{keyId}",
                            _ => new FixedWindowRateLimiterOptions
                            {
                                PermitLimit = AccessKeyPermitsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0,
                            })
                        : RateLimitPartition.GetNoLimiter("sem-chave")),
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    context.Request.Path.StartsWithSegments("/api")
                        ? RateLimitPartition.GetFixedWindowLimiter(
                            context.User.FindFirst("sub")?.Value is { } sub
                                ? $"user:{sub}"
                                : $"ip:{ClientPartitionKey(context.Connection.RemoteIpAddress)}",
                            _ => new FixedWindowRateLimiterOptions
                            {
                                PermitLimit = GlobalPermitsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0,
                            })
                        : RateLimitPartition.GetNoLimiter("spa")));

            // Mesmo code e mensagem do limite do Supabase: a tela já sabe mostrar.
            options.OnRejected = async (rejected, cancellationToken) =>
            {
                var http = rejected.HttpContext;
                http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    http.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }

                var problems = http.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = http,
                    ProblemDetails =
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Muitas requisições",
                        Detail = AuthErrors.RateLimited.Message,
                        Extensions = { ["code"] = AuthErrors.RateLimited.Code },
                    },
                });
            };
        });

    /// <summary>
    /// Tentativas de renovar a sessão: 30 por minuto por IP (achado SEC-001 da T15). Uma pessoa
    /// renova cerca de uma vez por hora; a folga é para várias pessoas atrás do mesmo IP (NAT).
    /// Usado direto pelo TokenRefreshMiddleware, que roda antes do roteamento.
    /// </summary>
    public static PartitionedRateLimiter<HttpContext> CreateRefreshLimiter() =>
        PartitionedRateLimiter.Create<HttpContext, string>(context => PerIp(context, permits: 30, TimeSpan.FromMinutes(1)));

    /// <summary>
    /// Sair (spec 021): 20 chamadas ao Supabase por minuto por IP. Sair pode renovar e revogar com um
    /// token vindo do cliente, por isso tem limite; mas o limite vale só para essas chamadas, nunca
    /// para apagar os cookies: "Sair" recusado deixaria a sessão viva num computador compartilhado.
    /// Usado pelo <see cref="SignOutLimiter"/>.
    /// </summary>
    internal static PartitionedRateLimiter<HttpContext> CreateSignOutLimiter() =>
        PartitionedRateLimiter.Create<HttpContext, string>(context => PerIp(context, permits: 20, TimeSpan.FromMinutes(1)));

    /// <summary>Tentativas de chave de acesso por IP, antes do banco. Usado pelo <see cref="AccessKeyLookupLimiter"/>.</summary>
    internal static PartitionedRateLimiter<HttpContext> CreateAccessKeyLookupLimiter() =>
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
            PerIp(context, permits: AccessKeyLookupsPerMinute, TimeSpan.FromMinutes(1)));

    /// <summary>Consultas de chave ao banco ao mesmo tempo (todas as origens). Usado pelo <see cref="AccessKeyLookupLimiter"/>.</summary>
    internal static ConcurrencyLimiter CreateAccessKeyConcurrencyLimiter() =>
        new(new ConcurrencyLimiterOptions
        {
            PermitLimit = AccessKeyConcurrentLookups,
            QueueLimit = AccessKeyLookupQueue,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
        });

    /// <summary>
    /// A partição "por IP". Em IPv6 conta o /64 inteiro: quem tem um tem 2^64 endereços, e trocar
    /// de endereço não pode zerar o limite (revisão de segurança da spec 022). IPv4 dentro de IPv6
    /// vira o IPv4 de sempre.
    /// </summary>
    public static string ClientPartitionKey(IPAddress? address)
    {
        if (address is null)
        {
            return "desconhecido";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? $"{Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8))}/64"
            : address.ToString();
    }

    private static RateLimitPartition<string> PerIp(HttpContext context, int permits, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(
            ClientPartitionKey(context.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window, QueueLimit = 0 });
}
