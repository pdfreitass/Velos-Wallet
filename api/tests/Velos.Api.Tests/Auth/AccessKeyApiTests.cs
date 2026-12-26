using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Velos.Api.Configuration;
using Velos.Api.Controllers;
using Velos.Application.Abstractions;
using Velos.Application.AccessKeys;
using Velos.Application.Auth;
using Velos.Application.Common;
using Velos.Application.Subscriptions;
using Velos.Application.Transactions;
using Velos.Domain.AccessKeys;
using Velos.Domain.Accounts;
using Velos.Domain.Auth;
using Velos.Domain.Categories;
using Velos.Domain.Subscriptions;

namespace Velos.Api.Tests.Auth;

/// <summary>
/// Spec 022: a chave de acesso pessoal na API. Escopo negado por padrão (RN4), falha única (RN5),
/// chave ou recusa (RN6), limites (RN7) e gerar só pelo navegador (RN8). Sem banco: o resolver, o
/// store das chaves e o das movimentações são dublês.
/// </summary>
public sealed class AccessKeyApiTests : IDisposable
{
    private const string AccessTokenCookie = "__Host-velos_at";
    private static readonly Guid Owner = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private readonly string _validKey = AccessKeyFormat.Generate();
    private readonly AuthApiFactory _auth = new();
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _client;
    private readonly FakeResolver _resolver = new();
    private readonly FakeTransactionStore _transactions = new();
    private readonly FakeKeyStore _keys = new();
    private readonly BlockingRadarStore _radar = new();

    public AccessKeyApiTests()
    {
        _resolver.Known[Convert.ToHexString(AccessKeyFormat.Hash(_validKey))] = new AccessKeyOwner(Owner, "assistente@example.com", Guid.NewGuid());
        _app = _auth.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            TestSession.Accept(services);
            services.RemoveAll<IAccessKeyResolver>();
            services.AddScoped<IAccessKeyResolver>(_ => _resolver);
            services.RemoveAll<IAccessKeyStore>();
            services.AddScoped<IAccessKeyStore>(_ => _keys);
            services.RemoveAll<ITransactionStore>();
            services.AddScoped<ITransactionStore>(_ => _transactions);
            services.RemoveAll<ISubscriptionRadarStore>();
            services.AddScoped<ISubscriptionRadarStore>(_ => _radar);
            services.RemoveAll<ILoginLockout>();
            services.AddScoped<ILoginLockout, AllowAllLockout>();
        }));
        _client = _app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
    }

    [Fact]
    public async Task A_valid_key_records_an_expense_as_its_owner_without_cookie_or_csrf()
    {
        var account = Guid.NewGuid();
        using var response = await WithKeyAsync(HttpMethod.Post, "/api/transactions", _validKey, body: new
        {
            type = "expense", amountCents = 1990, date = "2026-12-11", description = "Café", accountId = account,
            categoryId = Guid.NewGuid(),
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal([$"references:{Owner}:{account}", $"create:{Owner}:1990"], _transactions.Calls);
    }

    [Fact]
    public async Task A_read_with_a_key_runs_as_the_owner_of_the_key()
    {
        var id = Guid.NewGuid();
        using var response = await WithKeyAsync(HttpMethod.Get, $"/api/transactions/{id}", _validKey);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal([$"get:{Owner}:{id}"], _transactions.Calls);
    }

    [Theory]
    [InlineData("vw_pat_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")] // no formato, mas não existe (ou revogada, ou vencida)
    [InlineData("vw_pat_curta")]
    [InlineData("vw_pat_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa+")]
    public async Task An_unknown_revoked_expired_or_malformed_key_gets_the_same_401(string key)
    {
        using var response = await WithKeyAsync(HttpMethod.Get, "/api/transactions/" + Guid.NewGuid(), key);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("pat_invalid", await CodeAsync(response));
        Assert.Contains("invalid_token", response.Headers.WwwAuthenticate.ToString(), StringComparison.Ordinal);
        Assert.Empty(_transactions.Calls);
    }

    [Fact]
    public async Task A_malformed_key_never_reaches_the_database()
    {
        using var response = await WithKeyAsync(HttpMethod.Get, "/api/accounts", "vw_pat_curta");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, _resolver.Lookups);
    }

    [Theory]
    [InlineData("PUT", "/api/transactions/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001")]
    [InlineData("DELETE", "/api/transactions/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001")]
    [InlineData("GET", "/api/me")]
    [InlineData("PUT", "/api/me")]
    [InlineData("GET", "/api/me/exportar?formato=json")]
    [InlineData("DELETE", "/api/me")]
    [InlineData("GET", "/api/goals")]
    [InlineData("GET", "/api/dashboard/invoices")]
    [InlineData("GET", "/api/dashboard/week")]
    [InlineData("GET", "/api/subscriptions")]
    [InlineData("GET", "/api/limits")]
    [InlineData("PUT", "/api/categories/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001/limit")]
    [InlineData("DELETE", "/api/categories/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001/limit")]
    [InlineData("GET", "/api/fixed-items")]
    [InlineData("POST", "/api/fixed-items")]
    [InlineData("GET", "/api/fixed-items/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001")]
    [InlineData("PUT", "/api/fixed-items/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001")]
    [InlineData("DELETE", "/api/fixed-items/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001")]
    [InlineData("PUT", "/api/fixed-items/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001/paused")]
    [InlineData("GET", "/api/fixed-items/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001/months/2026-12/candidates")]
    [InlineData("POST", "/api/fixed-items/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001/months/2026-12/payment")]
    [InlineData("PUT", "/api/fixed-items/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001/months/2026-12/transaction")]
    [InlineData("PUT", "/api/fixed-items/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001/months/2026-12/skipped")]
    [InlineData("DELETE", "/api/fixed-items/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001/months/2026-12")]
    [InlineData("POST", "/api/imports/preview")]
    [InlineData("PUT", "/api/reminders")]
    [InlineData("POST", "/api/accounts")]
    [InlineData("DELETE", "/api/accounts/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001")]
    [InlineData("GET", "/api/accounts/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001/deletion-impact")]
    [InlineData("POST", "/api/categories")]
    [InlineData("GET", "/api/personal-access-tokens")]
    [InlineData("POST", "/api/personal-access-tokens")]
    [InlineData("DELETE", "/api/personal-access-tokens/7d0b8b6e-9f55-4c0c-9a0e-6f1f6b6f0001")]
    [InlineData("POST", "/api/auth/sign-out")]
    [InlineData("POST", "/api/auth/sign-in")]
    [InlineData("GET", "/api/health")]
    [InlineData("GET", "/API/ME")]
    [InlineData("GET", "/api/rota-que-nao-existe")]
    public async Task A_valid_key_outside_its_scope_gets_403(string method, string path)
    {
        using var response = await WithKeyAsync(new HttpMethod(method), path, _validKey, body: new { });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("pat_scope_denied", await CodeAsync(response));
    }

    [Fact]
    public async Task An_invalid_key_on_a_public_route_is_refused_instead_of_skipping_the_csrf_check()
    {
        using var response = await WithKeyAsync(HttpMethod.Post, "/api/auth/sign-in", "vw_pat_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            body: new { email = "pedro@example.com", password = "senha" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_auth.Identity.Calls);
    }

    [Theory]
    [InlineData("2026-12-08")]      // terça
    [InlineData("30/11/2026")]
    [InlineData("1999-12-27")]
    public async Task With_a_session_an_invalid_week_is_refused_with_400(string start)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard/week?start=" + Uri.EscapeDataString(start));
        request.Headers.Add("Cookie", $"{AccessTokenCookie}={TestSession.AccessToken()}");

        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task With_a_key_the_session_cookie_is_ignored()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/transactions/" + Guid.NewGuid());
        request.Headers.Add("Authorization", "Bearer vw_pat_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");
        request.Headers.Add("Cookie", $"{AccessTokenCookie}={TestSession.AccessToken()}");

        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_transactions.Calls);
    }

    [Fact]
    public async Task Each_key_has_its_own_limit_of_60_requests_per_minute()
    {
        for (var i = 0; i < RateLimitingSetup.AccessKeyPermitsPerMinute; i++)
        {
            using var allowed = await WithKeyAsync(HttpMethod.Get, "/api/transactions/" + Guid.NewGuid(), _validKey);
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var refused = await WithKeyAsync(HttpMethod.Get, "/api/transactions/" + Guid.NewGuid(), _validKey);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
    }

    [Fact]
    public async Task A_key_over_its_limit_does_not_spend_the_owner_browser_limit()
    {
        // 100 pedidos da chave: 60 passam, 40 são recusados. Só os 60 contam no teto de 300 da pessoa.
        for (var i = 0; i < 100; i++)
        {
            using var _ = await WithKeyAsync(HttpMethod.Get, "/api/transactions/" + Guid.NewGuid(), _validKey);
        }

        var remaining = RateLimitingSetup.GlobalPermitsPerMinute - RateLimitingSetup.AccessKeyPermitsPerMinute;
        for (var i = 0; i < remaining; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/transactions/" + Guid.NewGuid());
            request.Headers.Add("Cookie", $"{AccessTokenCookie}={TestSession.AccessToken(Owner)}");
            using var response = await _client.SendAsync(request);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    [Fact]
    public async Task The_radar_runs_one_query_at_a_time_per_person_without_holding_others_back()
    {
        var (mine, theirs) = (Guid.NewGuid(), Guid.NewGuid());
        var requests = new List<Task<HttpStatusCode>> { RadarAsync(mine) };
        await _radar.WaitForCallAsync();

        // Uma a correr e duas à espera: das três seguintes, uma não cabe na fila.
        requests.AddRange([RadarAsync(mine), RadarAsync(mine), RadarAsync(mine)]);
        var refused = await Task.WhenAny(requests).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(HttpStatusCode.TooManyRequests, await refused);

        // Outra pessoa entra enquanto a minha consulta ainda corre.
        var other = RadarAsync(theirs);
        await _radar.WaitForCallAsync();
        Assert.Equal([mine, theirs], _radar.Calls);

        _radar.Release();
        requests.Remove(refused);
        Assert.All(await Task.WhenAll([.. requests, other]).WaitAsync(TimeSpan.FromSeconds(10)), s => Assert.Equal(HttpStatusCode.OK, s));
        Assert.Equal(3, _radar.Calls.Count(c => c == mine));

        async Task<HttpStatusCode> RadarAsync(Guid user)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/subscriptions");
            request.Headers.Add("Cookie", $"{AccessTokenCookie}={TestSession.AccessToken(user)}");
            using var response = await _client.SendAsync(request);
            return response.StatusCode;
        }
    }

    /// <summary>Spec 030: comparar nomes gasta processador; as duas rotas dividem a fila da pessoa.</summary>
    [Theory]
    [InlineData("Month")]
    [InlineData("Candidates")]
    public void Matching_fixed_items_runs_one_request_at_a_time_per_person(string action)
    {
        var policy = typeof(FixedItemsController).GetMethod(action)!.GetCustomAttribute<EnableRateLimitingAttribute>();

        Assert.Equal("fixed-items", policy?.PolicyName);
    }

    [Fact]
    public async Task A_session_token_in_the_authorization_header_is_not_a_session()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/transactions/" + Guid.NewGuid());
        request.Headers.Add("Authorization", $"Bearer {TestSession.AccessToken()}");

        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_transactions.Calls);
    }

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8:1:2::1", "20010DB800010002/64")]
    [InlineData("2001:db8:1:2:ffff:ffff:ffff:ffff", "20010DB800010002/64")]
    public void Ipv6_addresses_share_the_limit_of_their_64_block(string address, string partition) =>
        Assert.Equal(partition, RateLimitingSetup.ClientPartitionKey(System.Net.IPAddress.Parse(address)));

    [Fact]
    public async Task Invented_keys_stop_reaching_the_database_after_120_per_minute_from_one_address()
    {
        for (var i = 0; i < RateLimitingSetup.AccessKeyLookupsPerMinute; i++)
        {
            using var refused = await WithKeyAsync(HttpMethod.Get, "/api/accounts", AccessKeyFormat.Generate());
            Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        }

        using var limited = await WithKeyAsync(HttpMethod.Get, "/api/accounts", AccessKeyFormat.Generate());

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal(RateLimitingSetup.AccessKeyLookupsPerMinute, _resolver.Lookups);
    }

    [Fact]
    public async Task A_database_outage_is_503_and_never_looks_like_a_revoked_key()
    {
        _resolver.Down = true;

        using var response = await WithKeyAsync(HttpMethod.Get, "/api/accounts", _validKey);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("database_unavailable", await CodeAsync(response));
    }

    [Fact]
    public async Task The_browser_session_creates_a_key_shown_once_and_never_cached()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/personal-access-tokens")
        {
            Content = JsonContent.Create(new { name = "Hermes", expiresInDays = 30, password = "senha-certa" }),
        };
        request.Headers.Add(AuthTestApp.CsrfHeader, "1");
        request.Headers.Add("Cookie", $"{AccessTokenCookie}={TestSession.AccessToken()}");

        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var token = body.RootElement.GetProperty("token").GetString()!;
        Assert.True(AccessKeyFormat.IsWellFormed(token));
        Assert.Equal(AccessKeyFormat.Hash(token), Assert.Single(_keys.Created).TokenHash);
        // A sessão aberta só para conferir a senha foi encerrada.
        Assert.Contains("sign-out:access-token-de-teste", _auth.Identity.Calls);
    }

    [Fact]
    public async Task The_list_never_carries_the_hash()
    {
        _keys.Keys = [new(Guid.NewGuid(), "Hermes", "abcd", DateTimeOffset.UtcNow, null, DateTimeOffset.UtcNow.AddDays(30), null)];
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/personal-access-tokens");
        request.Headers.Add("Cookie", $"{AccessTokenCookie}={TestSession.AccessToken()}");

        using var response = await _client.SendAsync(request);

        var json = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"status\":\"active\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("hash", json, StringComparison.OrdinalIgnoreCase);
    }

    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
        _auth.Dispose();
    }

    private async Task<HttpResponseMessage> WithKeyAsync(HttpMethod method, string path, string key, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null && method != HttpMethod.Get)
        {
            request.Content = JsonContent.Create(body);
        }

        // Sem cookie e SEM o cabeçalho anti-CSRF: é assim que o assistente chama.
        request.Headers.Add("Authorization", $"Bearer {key}");
        return await _client.SendAsync(request);
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return problem.RootElement.GetProperty("code").GetString();
    }

    private sealed class FakeResolver : IAccessKeyResolver
    {
        public Dictionary<string, AccessKeyOwner> Known { get; } = [];

        public int Lookups { get; private set; }

        public bool Down { get; set; }

        public Task<Result<AccessKeyOwner?>> ResolveAsync(byte[] tokenHash, CancellationToken cancellationToken)
        {
            Lookups++;
            if (Down)
            {
                return Task.FromResult(Result.Failure<AccessKeyOwner?>(CommonErrors.DatabaseUnavailable));
            }

            return Task.FromResult(Result.Success(Known.GetValueOrDefault(Convert.ToHexString(tokenHash))));
        }
    }

    private sealed class FakeKeyStore : IAccessKeyStore
    {
        public List<NewAccessKey> Created { get; } = [];

        public IReadOnlyList<AccessKeySummary> Keys { get; set; } = [];

        public Task<Result<IReadOnlyList<AccessKeySummary>>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(Keys));

        public Task<Result<Guid>> CreateAsync(NewAccessKey key, CancellationToken cancellationToken)
        {
            Created.Add(key);
            return Task.FromResult(Result.Success(Guid.NewGuid()));
        }

        public Task<Result<bool>> RevokeAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(true));
    }

    /// <summary>Só o que os testes chamam; o resto não deveria ser alcançado.</summary>
    private sealed class FakeTransactionStore : ITransactionStore
    {
        public List<string> Calls { get; } = [];

        public Task<Result<TransactionDetail?>> GetAsync(Guid userId, Guid transactionId, CancellationToken cancellationToken)
        {
            Calls.Add($"get:{userId}:{transactionId}");
            return Task.FromResult(Result.Success<TransactionDetail?>(null));
        }

        public Task<Result<TransactionReferences>> GetReferencesAsync(
            Guid userId, Guid accountId, Guid? transferAccountId, Guid? categoryId, CancellationToken cancellationToken)
        {
            Calls.Add($"references:{userId}:{accountId}");
            return Task.FromResult(Result.Success(new TransactionReferences(true, false, CategoryType.Expense, AccountType.Cash)));
        }

        public Task<Result<Guid>> CreateAsync(Guid userId, TransactionData data, CancellationToken cancellationToken)
        {
            Calls.Add($"create:{userId}:{data.AmountCents}");
            return Task.FromResult(Result.Success(Guid.NewGuid()));
        }

        public Task<Result<IReadOnlyList<TransactionListItem>>> ListMonthAsync(
            Guid userId, DateOnly monthStart, Guid? categoryId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Result<MonthTotals>> GetMonthTotalsAsync(Guid userId, DateOnly monthStart, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Result<bool>> DeleteAsync(Guid userId, Guid transactionId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Result<Guid>> CreateOnceAsync(Guid userId, Guid requestId, TransactionData data, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Result<bool>> UpdateAsync(Guid userId, Guid transactionId, TransactionData data, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    /// <summary>Segura cada consulta até o <see cref="Release"/>, como uma consulta demorada faria.</summary>
    private sealed class BlockingRadarStore : ISubscriptionRadarStore
    {
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Channel<Guid> _started = Channel.CreateUnbounded<Guid>();
        private readonly ConcurrentQueue<Guid> _calls = new();

        public IReadOnlyCollection<Guid> Calls => _calls;

        public async Task WaitForCallAsync() =>
            await _started.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));

        public void Release() => _released.SetResult();

        public async Task<Result<RecurringExpenses>> FindRecurringAsync(
            Guid userId, RecurringWindow window, int maxItems, CancellationToken cancellationToken)
        {
            _calls.Enqueue(userId);
            _started.Writer.TryWrite(userId);
            await _released.Task.WaitAsync(cancellationToken);
            return Result.Success(new RecurringExpenses([], 0, 0, 0));
        }
    }

    private sealed class AllowAllLockout : ILoginLockout
    {
        public Task<Result<LockoutReservation>> ReserveAttemptAsync(string email, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(new LockoutReservation(true, new LockoutState(1, null))));

        public Task<Result<Unit>> ReleaseAttemptAsync(string email, CancellationToken cancellationToken) => Task.FromResult(Result.Ok());

        public Task<Result<Unit>> ClearAsync(UserIdentity user, CancellationToken cancellationToken) => Task.FromResult(Result.Ok());
    }
}
