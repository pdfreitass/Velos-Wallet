using Microsoft.Extensions.Logging.Abstractions;
using Velos.Application.AccessKeys;
using Velos.Domain.AccessKeys;
using Velos.Infrastructure.Persistence;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// Spec 022 (migration 0025) no banco de verdade: o store e o resolver da API, os papéis próprios,
/// as colunas que o Data API alcança e o limite de chaves. Tudo numa classe só: o xUnit roda os
/// testes de uma classe em sequência, e o limite de 5 ativas é por pessoa.
/// </summary>
public class AccessKeyStoreTests
{
    private const string Denied = "42501";
    private const string InvalidParameter = "22023";
    private const string LimitReached = "54000";

    [DatabaseFact(RequiresTestUser = true)]
    public async Task A_key_made_by_the_api_opens_the_owner_account_until_it_is_revoked()
    {
        var userId = TestDatabase.TestUserId!.Value;
        await using var db = TestDatabase.CreateContext();
        var session = new UserDbSession(db, new FakeUserContext(userId, sessionId: TestDatabase.TestSessionId!.Value.ToString()));
        var store = new AccessKeyStore(session, NullLogger<AccessKeyStore>.Instance);
        var resolver = new AccessKeyResolver(session, NullLogger<AccessKeyResolver>.Instance);
        var token = AccessKeyFormat.Generate();
        var hash = AccessKeyFormat.Hash(token);

        var created = await store.CreateAsync(
            new NewAccessKey("Teste do resolver", hash, AccessKeyFormat.LastFour(token), DateTimeOffset.UtcNow.AddDays(30)), default);
        Assert.True(created.IsSuccess, created.Error?.Message);
        try
        {
            var owner = (await resolver.ResolveAsync(hash, default)).Value;
            Assert.NotNull(owner);
            Assert.Equal(userId, owner.UserId);
            Assert.Equal(created.Value, owner.TokenId);

            var listed = Assert.Single((await store.ListAsync(default)).Value, key => key.Id == created.Value);
            Assert.Equal(AccessKeyFormat.LastFour(token), listed.LastFour);
            Assert.NotNull(listed.LastUsedAt);
            Assert.Null(listed.RevokedAt);

            // Outra chave qualquer, mesmo no formato, não abre nada.
            Assert.Null((await resolver.ResolveAsync(AccessKeyFormat.Hash(AccessKeyFormat.Generate()), default)).Value);
        }
        finally
        {
            Assert.True((await store.RevokeAsync(created.Value, default)).Value);
        }

        // Revogada vale na hora (RN12); revogar de novo não é erro; a de outro (ou inexistente) é "não achei".
        Assert.Null((await resolver.ResolveAsync(hash, default)).Value);
        Assert.True((await store.RevokeAsync(created.Value, default)).Value);
        Assert.False((await store.RevokeAsync(Guid.NewGuid(), default)).Value);
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Without_a_live_session_the_api_cannot_make_a_key()
    {
        await using var db = TestDatabase.CreateContext();
        var forged = new UserDbSession(db, new FakeUserContext(TestDatabase.TestUserId!.Value, sessionId: Guid.NewGuid().ToString()));
        var token = AccessKeyFormat.Generate();

        var result = await new AccessKeyStore(forged, NullLogger<AccessKeyStore>.Instance).CreateAsync(
            new NewAccessKey("Sem sessão", AccessKeyFormat.Hash(token), AccessKeyFormat.LastFour(token), DateTimeOffset.UtcNow.AddDays(30)),
            default);

        Assert.Equal("session_expired", result.Error!.Code);
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_data_api_role_reads_no_hash_creates_nothing_and_cannot_undo_a_revocation()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await AsIssuerAsync(sql);
            var id = await sql.ScalarAsync<Guid>(Create("Data API", 30));
            await sql.SucceedsAsync("select set_config('role', 'authenticated', true)");

            Assert.Equal(Denied, await sql.FailsWithAsync("select token_hash from public.personal_access_tokens"));
            Assert.Equal(Denied, await sql.FailsWithAsync($"""
                insert into public.personal_access_tokens (user_id, name, token_hash, last_four, expires_at)
                values (@u, 'Forjada', sha256('x'::bytea), 'abcd', now() + interval '30 days')
                """));
            Assert.Equal(Denied, await sql.FailsWithAsync($"update public.personal_access_tokens set expires_at = now() + interval '300 days' where id = '{id}'"));
            Assert.Equal(Denied, await sql.FailsWithAsync($"update public.personal_access_tokens set name = 'Outro' where id = '{id}'"));
            Assert.Equal(Denied, await sql.FailsWithAsync($"delete from public.personal_access_tokens where id = '{id}'"));
            Assert.Equal(Denied, await sql.FailsWithAsync(Create("Pelo Data API", 30)));
            Assert.Equal(Denied, await sql.FailsWithAsync("select * from public.resolve_personal_access_token(sha256('x'::bytea))"));

            // Revogar com data futura deixaria a chave valendo: o check recusa.
            Assert.Equal(Denied, await sql.FailsWithAsync(
                $"update public.personal_access_tokens set revoked_at = now() + interval '1 day' where id = '{id}'"));

            // Revogar pelo Data API é permitido (é o que a tela faz); desfazer, não.
            await sql.SucceedsAsync($"update public.personal_access_tokens set revoked_at = now() where id = '{id}'");
            await sql.SucceedsAsync($"update public.personal_access_tokens set revoked_at = null where id = '{id}'");
            Assert.True(await sql.ScalarAsync<bool>($"select revoked_at is not null from public.personal_access_tokens where id = '{id}'"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task An_expired_key_or_one_of_a_banned_account_opens_nothing()
    {
        // As duas linhas vêm da fixture do test-db.ps1: a API não consegue criar nenhuma delas.
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await sql.SucceedsAsync("select set_config('role', 'velos_pat_resolver', true), set_config('request.jwt.claims', '', true)");

            Assert.Equal(0L, await sql.ScalarAsync<long>(
                "select count(*) from public.resolve_personal_access_token(sha256('velos-teste-chave-vencida'::bytea))"));
            Assert.Equal(0L, await sql.ScalarAsync<long>(
                "select count(*) from public.resolve_personal_access_token(sha256('velos-teste-chave-banida'::bytea))"));
        });
    }

    [DatabaseFact(RequiresTestUser = true, RequiresFreshUser = true)]
    public async Task Another_person_neither_sees_nor_revokes_my_keys()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            await AsIssuerAsync(sql);
            var id = await sql.ScalarAsync<Guid>(Create("Minha", 30));
            await sql.SucceedsAsync($$"""
                select set_config('role', 'authenticated', true),
                       set_config('request.jwt.claims', '{"sub":"{{TestDatabase.FreshUserId}}","role":"authenticated"}', true)
                """);

            Assert.Equal(0L, await sql.ScalarAsync<long>("select count(*) from public.personal_access_tokens where user_id = @u"));
            await sql.SucceedsAsync($"update public.personal_access_tokens set revoked_at = now() where id = '{id}'");

            await AsIssuerAsync(sql);
            await sql.SucceedsAsync("select set_config('role', 'authenticated', true)");
            Assert.True(await sql.ScalarAsync<bool>($"select revoked_at is null from public.personal_access_tokens where id = '{id}'"));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_database_keeps_the_validity_and_the_limit_of_five_active_keys()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            // Começa sem nenhuma ativa (o desfecho volta no rollback).
            await sql.SucceedsAsync("update public.personal_access_tokens set revoked_at = now() where revoked_at is null");
            await AsIssuerAsync(sql);

            Assert.Equal(InvalidParameter, await sql.FailsWithAsync(Create("Longa demais", 367)));
            Assert.Equal(InvalidParameter, await sql.FailsWithAsync(Create("Curta demais", 0)));
            for (var i = 1; i <= AccessKeyRules.MaxActive; i++)
            {
                await sql.SucceedsAsync(Create($"Chave {i}", 90));
            }

            Assert.Equal(LimitReached, await sql.FailsWithAsync(Create("Sexta", 90)));

            // Sem sessão viva (sub forjado, sessão inventada ou nenhuma), o papel não cria.
            await AsIssuerAsync(sql, sessionId: Guid.NewGuid().ToString());
            Assert.Equal(Denied, await sql.FailsWithAsync(Create("Sessão inventada", 30)));
            await AsIssuerAsync(sql, sessionId: null);
            Assert.Equal(Denied, await sql.FailsWithAsync(Create("Sem sessão", 30)));
        });
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Only_the_own_roles_run_the_two_functions()
    {
        await DbRules.InUserTransactionAsync(async sql =>
        {
            Assert.Equal("velos_pat_issuer", await sql.ScalarAsync<string>(RolesThatExecute(
                "public.create_personal_access_token(text, bytea, text, timestamp with time zone)")));
            Assert.Equal("velos_pat_resolver", await sql.ScalarAsync<string>(RolesThatExecute(
                "public.resolve_personal_access_token(bytea)")));
            Assert.False(await sql.ScalarAsync<bool>("""
                select has_column_privilege('authenticated', 'public.personal_access_tokens', 'token_hash', 'SELECT')
                    or has_table_privilege('authenticated', 'public.personal_access_tokens', 'INSERT, DELETE, TRUNCATE')
                    or has_table_privilege('anon', 'public.personal_access_tokens', 'SELECT, INSERT, UPDATE, DELETE')
                """));
        });
    }

    private static string RolesThatExecute(string signature) => $"""
        select string_agg(r.rolname, ',' order by r.rolname) from pg_roles r
        where has_function_privilege(r.oid, '{signature}', 'EXECUTE')
          and not r.rolsuper and r.rolname not like 'pg\_%'
        """;

    private static string Create(string name, int days) => $"""
        select public.create_personal_access_token(
            '{name}', sha256(gen_random_uuid()::text::bytea), 'abcd', now() + interval '{days} days')
        """;

    private static Task<bool> AsIssuerAsync(DbRules.Sql sql) =>
        AsIssuerAsync(sql, TestDatabase.TestSessionId!.Value.ToString());

    private static Task<bool> AsIssuerAsync(DbRules.Sql sql, string? sessionId)
    {
        var claims = sessionId is null
            ? $$"""{"sub":"{{TestDatabase.TestUserId}}","role":"authenticated"}"""
            : $$"""{"sub":"{{TestDatabase.TestUserId}}","role":"authenticated","session_id":"{{sessionId}}"}""";
        return sql.SucceedsAsync($"select set_config('role', 'velos_pat_issuer', true), set_config('request.jwt.claims', '{claims}', true)");
    }
}
