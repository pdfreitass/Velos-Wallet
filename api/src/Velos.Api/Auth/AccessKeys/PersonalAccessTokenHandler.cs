using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Velos.Api.Configuration;
using Velos.Application.AccessKeys;
using Velos.Domain.AccessKeys;

namespace Velos.Api.Auth.AccessKeys;

/// <summary>Por que a chave não autenticou, para o portão escolher a resposta (401, 429 ou 503).</summary>
internal enum AccessKeyFailure
{
    Invalid,
    RateLimited,
    Unavailable,
}

/// <summary>
/// Esquema <c>VelosPat</c> (spec 022, ADR 0031). Transforma a chave no MESMO principal do JWT do
/// Supabase (<c>sub</c> e <c>email</c>): daí em diante <c>IUserContext</c>, <c>UserDbSession</c> e a
/// RLS valem como no navegador (RN10). Marca <c>amr=pat</c> e <c>pat_id</c> para o portão e o limite.
/// </summary>
/// <remarks>
/// A ordem é a defesa: o limite por IP vem antes de tudo e o formato antes do banco. O
/// <c>UseRateLimiter</c> roda DEPOIS da autenticação, então sem isto chaves inventadas em massa
/// chegariam ao banco sem limite nenhum.
/// </remarks>
internal sealed class PersonalAccessTokenHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IAccessKeyResolver resolver,
    AccessKeyLookupLimiter lookupLimiter)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    /// <summary>Chave em <see cref="HttpContext.Items"/> com o <see cref="AccessKeyFailure"/>.</summary>
    public const string FailureItem = "velos.access_key_failure";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!PersonalAccessTokenRequest.TryGetToken(Request, out var token))
        {
            return AuthenticateResult.NoResult();
        }

        using var lease = lookupLimiter.Acquire(Context);
        if (!lease.IsAcquired)
        {
            return Fail(AccessKeyFailure.RateLimited);
        }

        if (!AccessKeyFormat.IsWellFormed(token))
        {
            return Fail(AccessKeyFailure.Invalid);
        }

        using var slot = await lookupLimiter.AcquireLookupSlotAsync(Context.RequestAborted);
        if (!slot.IsAcquired)
        {
            return Fail(AccessKeyFailure.RateLimited);
        }

        var owner = await resolver.ResolveAsync(AccessKeyFormat.Hash(token), Context.RequestAborted);
        if (!owner.IsSuccess)
        {
            // Banco fora do ar não é "chave inválida": o assistente não deve concluir que foi revogada.
            return Fail(AccessKeyFailure.Unavailable);
        }

        if (owner.Value is not { } found)
        {
            return Fail(AccessKeyFailure.Invalid);
        }

        List<Claim> claims =
        [
            new("sub", found.UserId.ToString()),
            new(PersonalAccessTokenRequest.MethodClaim, PersonalAccessTokenRequest.MethodValue),
            new(PersonalAccessTokenRequest.TokenIdClaim, found.TokenId.ToString()),
        ];
        if (found.Email is { Length: > 0 } email)
        {
            claims.Add(new Claim("email", email));
        }

        var identity = new ClaimsIdentity(claims, Scheme.Name, "sub", "role");
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }

    private AuthenticateResult Fail(AccessKeyFailure failure)
    {
        Context.Items[FailureItem] = failure;
        // A mensagem só vai para o log do ASP.NET, nunca para a resposta (RN5: o motivo não sai).
        return AuthenticateResult.Fail("Chave de acesso recusada.");
    }
}

/// <summary>
/// Tentativas de chave por IP, contadas ANTES de consultar o banco (spec 022, RN7), e as consultas
/// ao mesmo tempo, somando todos os IPs. Um por API (singleton), para cada instância (e cada teste)
/// ter a sua contagem, como o <see cref="SignOutLimiter"/>.
/// </summary>
public sealed class AccessKeyLookupLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<HttpContext> _perAddress = RateLimitingSetup.CreateAccessKeyLookupLimiter();
    private readonly ConcurrencyLimiter _concurrent = RateLimitingSetup.CreateAccessKeyConcurrencyLimiter();

    public RateLimitLease Acquire(HttpContext context) => _perAddress.AttemptAcquire(context);

    /// <summary>Uma vaga para consultar o banco; espera numa fila curta e recusa quando ela enche.</summary>
    public ValueTask<RateLimitLease> AcquireLookupSlotAsync(CancellationToken cancellationToken) =>
        _concurrent.AcquireAsync(1, cancellationToken);

    public void Dispose()
    {
        _perAddress.Dispose();
        _concurrent.Dispose();
    }
}
