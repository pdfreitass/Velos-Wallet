using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Velos.Api.Auth;
using Velos.Api.Auth.AccessKeys;

namespace Velos.Api.Configuration;

public static class AuthenticationSetup
{
    /// <summary>Esquema padrão: escolhe entre o cookie e a chave de acesso pelo cabeçalho (spec 022).</summary>
    public const string DefaultScheme = "Velos";

    /// <summary>
    /// Valida o JWT emitido pelo Supabase Auth e torna TODA rota privada por padrão
    /// (ADR 0013, ADR 0015). Rota pública precisa de [AllowAnonymous] explícito.
    /// Desde a spec 022 (ADR 0031), um pedido com <c>Authorization: Bearer vw_pat_…</c> vai para o
    /// esquema da chave de acesso, e NUNCA para o cookie; quem limita o que a chave alcança é o
    /// <see cref="PersonalAccessTokenGate"/>.
    /// </summary>
    public static IServiceCollection AddVelosAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var supabaseUrl = configuration["Supabase:Url"]
            ?? throw new InvalidOperationException("Configuração 'Supabase:Url' ausente.");

        services.AddSingleton<AccessKeyLookupLimiter>();
        services
            .AddAuthentication(DefaultScheme)
            .AddPolicyScheme(DefaultScheme, "Cookie de sessão ou chave de acesso", options =>
                options.ForwardDefaultSelector = context =>
                    PersonalAccessTokenRequest.IsPresent(context.Request)
                        ? PersonalAccessTokenRequest.Scheme
                        : JwtBearerDefaults.AuthenticationScheme)
            .AddScheme<AuthenticationSchemeOptions, PersonalAccessTokenHandler>(PersonalAccessTokenRequest.Scheme, configureOptions: null)
            .AddJwtBearer(options =>
            {
                // O projeto assina com ES256: a chave pública vem do OpenID Discovery
                // ({Authority}/.well-known/openid-configuration), sem segredo guardado aqui.
                options.Authority = $"{supabaseUrl.TrimEnd('/')}/auth/v1";
                options.Audience = "authenticated";
                // Mantém os nomes do JWT ("sub", "email"); sem isso o .NET os renomeia.
                options.MapInboundClaims = false;
                // Tolerância de relógio de 30 s (spec 021, VW-37). O padrão de 5 minutos deixava
                // um token vencido valer ainda 5 minutos depois do exp.
                options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
                // O token vem SÓ do cookie httpOnly (ou do token renovado nesta request), nunca do
                // header Authorization: o navegador não tem acesso a ele. Sem cookie, NoResult: deixar
                // Token = null faria o handler ler o "Bearer <jwt>" do cabeçalho (revisão de segurança
                // da spec 022; o cabeçalho é só das chaves de acesso).
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var token = SessionCookies.ReadAccessToken(context.HttpContext);
                        if (token is null)
                        {
                            context.NoResult();
                        }
                        else
                        {
                            context.Token = token;
                        }

                        return Task.CompletedTask;
                    },
                };
            });

        services
            .AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        return services;
    }
}
