using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Velos.Application.Abstractions;
using Velos.Application.Auth;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// Abre uma transação e assume o papel do Supabase (<c>authenticated</c>, ou <c>velos_lockout</c> antes do login) com os
/// claims do usuário, para que auth.uid(), as policies de RLS e as views com security_invoker
/// valham como no próprio Supabase (ADR 0013, plano da spec 001 — Revisão 2).
/// </summary>
/// <remarks>
/// O role de login (<c>velos_api</c>) é <c>noinherit</c>: fora desta sessão, qualquer query em
/// dado de usuário falha com "permission denied". Não aninhe sessões (uma transação por vez).
/// </remarks>
public sealed class UserDbSession(VelosDbContext db, IUserContext user)
{
    private const string NoUserClaims = "{}";

    /// <summary>Executa <paramref name="work"/> como o usuário autenticado da request (RLS do usuário).</summary>
    public Task<T> AsUserAsync<T>(
        Func<VelosDbContext, CancellationToken, Task<T>> work,
        CancellationToken cancellationToken = default)
    {
        if (!user.IsAuthenticated)
        {
            throw new InvalidOperationException("Sessão de banco de usuário pedida sem usuário autenticado.");
        }

        return AsUserAsync(new UserIdentity(user.UserId, user.Email), work, cancellationToken);
    }

    /// <summary>
    /// Executa como um usuário que acabou de receber a sessão do Supabase Auth (resposta servidor a
    /// servidor), antes de a request ter cookie. Ex.: zerar as falhas de login logo após entrar.
    /// Nunca use com dados vindos do navegador.
    /// </summary>
    public Task<T> AsUserAsync<T>(
        UserIdentity identity,
        Func<VelosDbContext, CancellationToken, Task<T>> work,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        var claims = JsonSerializer.Serialize(new SessionClaims(identity.Id, "authenticated", identity.Email));
        return RunAsync("authenticated", claims, work, cancellationToken);
    }

    /// <summary>
    /// Executa <paramref name="work"/> antes do login, no papel <c>velos_lockout</c> (migration 0020):
    /// ele só pode chamar <c>reserve_login_attempt</c>. Não é o <c>anon</c> do Supabase, que qualquer
    /// pessoa com a chave publicável assume (achado VW-03).
    /// </summary>
    public Task<T> AsLockoutAsync<T>(
        Func<VelosDbContext, CancellationToken, Task<T>> work,
        CancellationToken cancellationToken = default) =>
        RunAsync("velos_lockout", NoUserClaims, work, cancellationToken);

    /// <summary>
    /// Executa <paramref name="work"/> no papel <c>velos_account_closer</c> (migration 0024), com os
    /// claims do usuário da request E o id da sessão dele: <c>delete_my_account</c> só roda assim, e
    /// só depois de a senha ser reconferida (spec 014, RN4; ADR 0030).
    /// </summary>
    public Task<T> AsAccountCloserAsync<T>(
        Func<VelosDbContext, CancellationToken, Task<T>> work,
        CancellationToken cancellationToken = default) =>
        AsUserWithSessionAsync("velos_account_closer", work, cancellationToken);

    /// <summary>
    /// Executa <paramref name="work"/> no papel <c>velos_pat_issuer</c> (migration 0025), com os claims
    /// e a sessão do usuário: <c>create_personal_access_token</c> só roda assim, depois de a senha ser
    /// reconferida (spec 022, RN8; ADR 0031). Uma chave de acesso nunca chega aqui: ela não tem sessão.
    /// </summary>
    public Task<T> AsAccessKeyIssuerAsync<T>(
        Func<VelosDbContext, CancellationToken, Task<T>> work,
        CancellationToken cancellationToken = default) =>
        AsUserWithSessionAsync("velos_pat_issuer", work, cancellationToken);

    /// <summary>
    /// Executa <paramref name="work"/> antes de haver usuário, no papel <c>velos_pat_resolver</c>
    /// (migration 0025): ele só pode chamar <c>resolve_personal_access_token</c> (spec 022).
    /// </summary>
    public Task<T> AsAccessKeyResolverAsync<T>(
        Func<VelosDbContext, CancellationToken, Task<T>> work,
        CancellationToken cancellationToken = default) =>
        RunAsync("velos_pat_resolver", NoUserClaims, work, cancellationToken);

    private Task<T> AsUserWithSessionAsync<T>(
        string role,
        Func<VelosDbContext, CancellationToken, Task<T>> work,
        CancellationToken cancellationToken)
    {
        if (!user.IsAuthenticated)
        {
            throw new InvalidOperationException($"Papel {role} pedido sem usuário autenticado.");
        }

        var claims = JsonSerializer.Serialize(new SessionClaims(user.UserId, "authenticated", user.Email, user.SessionId));
        return RunAsync(role, claims, work, cancellationToken);
    }

    private async Task<T> RunAsync<T>(
        string role,
        string claimsJson,
        Func<VelosDbContext, CancellationToken, Task<T>> work,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // is_local = true: os dois valores morrem no fim da transação (commit ou rollback),
        // então a conexão volta limpa ao pool. NUNCA usar false aqui.
        await db.Database.ExecuteSqlAsync(
            $"select set_config('role', {role}, true), set_config('request.jwt.claims', {claimsJson}, true)",
            cancellationToken);

        var result = await work(db, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    /// <summary>
    /// Só o que a RLS e as funções do banco usam: auth.uid() lê "sub",
    /// clear_my_login_failures() lê "email"; delete_my_account() e
    /// create_personal_access_token() leem "session_id". Montado a partir
    /// do JWT validado.
    /// </summary>
    private sealed record SessionClaims(
        [property: JsonPropertyName("sub")] Guid Sub,
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("email")] string? Email,
        [property: JsonPropertyName("session_id"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? SessionId = null);
}
