using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Velos.Application.Abstractions;
using Velos.Application.Auth;
using Velos.Application.Common;
using Velos.Application.Profiles;

namespace Velos.Api.Tests.Auth;

/// <summary>
/// Spec 014 (LGPD, achado VW-40): as rotas de corrigir o nome, exportar e encerrar a conta. A sessão
/// é um JWT assinado por uma chave de teste (a API de verdade só aceita o do Supabase).
/// </summary>
public sealed class MyAccountApiTests : IDisposable
{
    private const string AccessToken = "__Host-velos_at";
    private const string RefreshToken = "__Secure-velos_rt";
    private static readonly SymmetricSecurityKey TestKey = new(Encoding.UTF8.GetBytes("chave-de-teste-com-32-bytes-ou-mais!!"));

    private readonly AuthApiFactory _auth = new();
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _client;
    private readonly FakeMyAccountStore _store = new();
    private readonly FakeLoginLockout _lockout = new();

    public MyAccountApiTests()
    {
        _app = _auth.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.Authority = null;
                options.Configuration = new OpenIdConnectConfiguration();
                options.TokenValidationParameters.IssuerSigningKey = TestKey;
                options.TokenValidationParameters.ValidateIssuer = false;
            });
            services.RemoveAll<IMyAccountStore>();
            services.AddScoped<IMyAccountStore>(_ => _store);
            services.RemoveAll<ILoginLockout>();
            services.AddScoped<ILoginLockout>(_ => _lockout);
        }));
        _client = _app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
    }

    [Fact]
    public async Task The_name_is_corrected()
    {
        using var response = await SendAsync(HttpMethod.Put, "/api/me", new { name = "  Pedro Freitas " });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["rename:Pedro Freitas"], _store.Calls);
    }

    [Fact]
    public async Task An_empty_name_is_refused_field_by_field()
    {
        using var response = await SendAsync(HttpMethod.Put, "/api/me", new { name = " " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Informe seu nome", problem.RootElement.GetProperty("errors").GetProperty("name")[0].GetString());
        Assert.Empty(_store.Calls);
    }

    [Fact]
    public async Task The_csv_is_downloaded_as_a_file_and_never_cached()
    {
        using var response = await SendAsync(HttpMethod.Get, "/api/me/exportar?formato=csv");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.StartsWith("velos-movimentacoes-", response.Content.Headers.ContentDisposition.FileName, StringComparison.Ordinal);
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString(), StringComparison.Ordinal);
        Assert.Equal(Encoding.UTF8.GetPreamble(), (await response.Content.ReadAsByteArrayAsync())[..3]);
    }

    [Fact]
    public async Task A_link_from_another_site_cannot_trigger_the_download()
    {
        // Navegação de topo leva o cookie (SameSite=Lax), mas não o header do app: o arquivo não sai.
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/me/exportar?formato=csv");
        request.Headers.Add("Cookie", $"{AccessToken}={SignedJwt()}; {RefreshToken}=rt");
        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("csrf_header_missing", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task An_unknown_format_is_refused()
    {
        using var response = await SendAsync(HttpMethod.Get, "/api/me/exportar?formato=xml");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_right_password_closes_the_account_and_removes_every_cookie()
    {
        using var response = await SendAsync(HttpMethod.Delete, "/api/me", new { password = "Pedro10@" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["delete"], _store.Calls);
        Assert.Equal(["sign-in:pedro@example.com"], _auth.Identity.Calls);
        AuthTestApp.AssertExpired(AuthTestApp.Cookie(response, AccessToken));
        AuthTestApp.AssertExpired(AuthTestApp.Cookie(response, RefreshToken));
    }

    [Fact]
    public async Task A_wrong_password_deletes_nothing_and_keeps_the_session()
    {
        _auth.Identity.NextResult = Result.Failure<AuthSession>(AuthErrors.InvalidCredentials(null));

        using var response = await SendAsync(HttpMethod.Delete, "/api/me", new { password = "errada" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("wrong_password", problem.RootElement.GetProperty("code").GetString());
        Assert.Empty(_store.Calls);
        Assert.Empty(AuthTestApp.Cookies(response, AccessToken));
    }

    [Fact]
    public async Task Without_a_session_nothing_is_deleted()
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, "/api/me") { Content = JsonContent.Create(new { password = "Pedro10@" }) };
        request.Headers.Add(AuthTestApp.CsrfHeader, "1");
        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_store.Calls);
        Assert.Empty(_auth.Identity.Calls);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        request.Headers.Add(AuthTestApp.CsrfHeader, "1");
        request.Headers.Add("Cookie", $"{AccessToken}={SignedJwt()}; {RefreshToken}=rt");
        return await _client.SendAsync(request);
    }

    private static string SignedJwt() => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Subject = new ClaimsIdentity(
        [
            new Claim("sub", FakeIdentityProvider.Session.User.Id.ToString()),
            new Claim("email", "pedro@example.com"),
            new Claim("role", "authenticated"),
        ]),
        Audience = "authenticated",
        Expires = DateTime.UtcNow.AddHours(1),
        SigningCredentials = new SigningCredentials(TestKey, SecurityAlgorithms.HmacSha256),
    });

    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
        _auth.Dispose();
    }

    private sealed class FakeMyAccountStore : IMyAccountStore
    {
        public List<string> Calls { get; } = [];

        public Task<Result<Unit>> RenameAsync(string name, CancellationToken cancellationToken)
        {
            Calls.Add($"rename:{name}");
            return Task.FromResult(Result.Ok());
        }

        public Task<Result<string?>> ExportJsonAsync(int maxTransactions, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<string?>("{}"));

        public Task<Result<IReadOnlyList<ExportedTransaction>>> ExportTransactionsAsync(int maxTransactions, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<IReadOnlyList<ExportedTransaction>>([]));

        public Task<Result<Unit>> DeleteAsync(CancellationToken cancellationToken)
        {
            Calls.Add("delete");
            return Task.FromResult(Result.Ok());
        }
    }

    private sealed class FakeLoginLockout : ILoginLockout
    {
        public Task<Result<LockoutReservation>> ReserveAttemptAsync(string email, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(new LockoutReservation(true, new LockoutState(1, null))));

        public Task<Result<Unit>> ReleaseAttemptAsync(string email, CancellationToken cancellationToken) => Task.FromResult(Result.Ok());

        public Task<Result<Unit>> ClearAsync(UserIdentity user, CancellationToken cancellationToken) => Task.FromResult(Result.Ok());
    }
}
