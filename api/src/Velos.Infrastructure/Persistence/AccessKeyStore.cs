using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Velos.Application.AccessKeys;
using Velos.Application.Auth;
using Velos.Application.Common;
using Velos.Domain.AccessKeys;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// As chaves de acesso da pessoa da sessão (spec 022). Listar e revogar rodam como
/// <c>authenticated</c>, que não enxerga o hash; criar roda pela função no papel próprio
/// <c>velos_pat_issuer</c>, com a sessão viva conferida no banco (migration 0025).
/// </summary>
internal sealed class AccessKeyStore(UserDbSession session, ILogger<AccessKeyStore> logger) : IAccessKeyStore
{
    public Task<Result<IReadOnlyList<AccessKeySummary>>> ListAsync(CancellationToken cancellationToken) =>
        StoreGuard.RunAsync<IReadOnlyList<AccessKeySummary>>(logger, "listar as chaves de acesso", async () =>
        {
            var rows = await session.AsUserAsync(
                (db, ct) => db.Database.SqlQuery<KeyRow>($"""
                    select t.id as "Id", t.name as "Name", t.last_four as "LastFour", t.created_at as "CreatedAt",
                           t.last_used_at as "LastUsedAt", t.expires_at as "ExpiresAt", t.revoked_at as "RevokedAt"
                    from public.personal_access_tokens t
                    where t.user_id = (select auth.uid())
                    order by t.created_at desc
                    limit {AccessKeyRules.MaxStored}
                    """).ToListAsync(ct),
                cancellationToken);
            return rows
                .Select(row => new AccessKeySummary(
                    row.Id, row.Name, row.LastFour, row.CreatedAt, row.LastUsedAt, row.ExpiresAt, row.RevokedAt))
                .ToList();
        });

    public Task<Result<Guid>> CreateAsync(NewAccessKey key, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(key);
        return StoreGuard.RunAsync(
            logger,
            "gerar uma chave de acesso",
            () => session.AsAccessKeyIssuerAsync(
                (db, ct) => db.Database.SqlQuery<Guid>($"""
                    select public.create_personal_access_token({key.Name}, {key.TokenHash}, {key.LastFour}, {key.ExpiresAt}) as "Value"
                    """).SingleAsync(ct),
                cancellationToken),
            // Sem sessão viva no banco (revogada entre o JWT e agora): é sessão encerrada, não banco fora do ar.
            exception => exception.SqlState is PostgresErrorCodes.InsufficientPrivilege ? AuthErrors.SessionExpired : null);
    }

    public Task<Result<bool>> RevokeAsync(Guid id, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "revogar uma chave de acesso", () =>
            session.AsUserAsync(
                async (db, ct) =>
                {
                    // A policy só deixa revogar a linha ainda ativa, e o check impede "desrevogar".
                    var revoked = await db.Database.ExecuteSqlAsync($"""
                        update public.personal_access_tokens set revoked_at = now()
                        where id = {id} and user_id = (select auth.uid()) and revoked_at is null
                        """, ct);
                    if (revoked == 1)
                    {
                        return true;
                    }

                    // Já revogada: revogar de novo não é erro. Inexistente (ou de outra pessoa): 404.
                    return await db.Database.SqlQuery<bool>($"""
                        select exists (select 1 from public.personal_access_tokens
                                       where id = {id} and user_id = (select auth.uid())) as "Value"
                        """).SingleAsync(ct);
                },
                cancellationToken));

    private sealed class KeyRow
    {
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string LastFour { get; set; } = string.Empty;

        public DateTimeOffset CreatedAt { get; set; }

        public DateTimeOffset? LastUsedAt { get; set; }

        public DateTimeOffset ExpiresAt { get; set; }

        public DateTimeOffset? RevokedAt { get; set; }
    }
}

/// <summary>
/// Descobre o dono de uma chave antes de haver usuário, no papel <c>velos_pat_resolver</c>, que só
/// executa <c>resolve_personal_access_token</c> (spec 022, migration 0025).
/// </summary>
internal sealed class AccessKeyResolver(UserDbSession session, ILogger<AccessKeyResolver> logger) : IAccessKeyResolver
{
    public Task<Result<AccessKeyOwner?>> ResolveAsync(byte[] tokenHash, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync<AccessKeyOwner?>(logger, "resolver uma chave de acesso", async () =>
        {
            var rows = await session.AsAccessKeyResolverAsync(
                (db, ct) => db.Database.SqlQuery<OwnerRow>($"""
                    select r.user_id as "UserId", r.email as "Email", r.token_id as "TokenId"
                    from public.resolve_personal_access_token({tokenHash}) r
                    """).ToListAsync(ct),
                cancellationToken);
            return rows is [var row] ? new AccessKeyOwner(row.UserId, row.Email, row.TokenId) : null;
        });

    private sealed class OwnerRow
    {
        public Guid UserId { get; set; }

        public string? Email { get; set; }

        public Guid TokenId { get; set; }
    }
}
