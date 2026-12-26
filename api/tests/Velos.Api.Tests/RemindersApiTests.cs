using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Velos.Api.Tests.Auth;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Reminders;

namespace Velos.Api.Tests;

/// <summary>
/// Spec 029, RN8 e CA7: o contrato entre a tela de Notificações e a API. São oito interruptores iguais, passados
/// por posição: trocar dois compila, e só este teste dá por isso.
/// </summary>
public sealed class RemindersApiTests : IDisposable
{
    private static readonly string[] Switches =
    [
        "enabled", "monthEnabled", "marketEnabled", "spendingEnabled", "goalEnabled", "weekSummaryEnabled",
        "monthSummaryEnabled", "limitEnabled",
    ];

    private readonly AuthApiFactory _auth = new();
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _client;
    private readonly FakeReminderStore _store = new();

    public RemindersApiTests()
    {
        _app = _auth.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            TestSession.Accept(services);
            services.RemoveAll<IReminderStore>();
            services.AddScoped<IReminderStore>(_ => _store);
        }));
        _client = _app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
    }

    public static TheoryData<string> EachSwitch => new(Switches);

    [Theory]
    [MemberData(nameof(EachSwitch))]
    public async Task Turning_one_switch_off_turns_off_only_that_one(string off)
    {
        var body = Switches.ToDictionary(name => name, name => (object)(name != off));
        body["time"] = "21:00";

        using var saved = await SendAsync(HttpMethod.Put, body);
        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
        Assert.Equal([off], TurnedOff(JsonSerializer.SerializeToElement(_store.Settings, JsonSerializerOptions.Web)));

        using var read = await SendAsync(HttpMethod.Get);
        Assert.Equal([off], TurnedOff(await read.Content.ReadFromJsonAsync<JsonElement>()));
    }

    private static IEnumerable<string> TurnedOff(JsonElement settings) =>
        Switches.Where(name => !settings.GetProperty(name).GetBoolean());

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, object? body = null)
    {
        using var request = new HttpRequestMessage(method, "/api/reminders");
        if (body is not null) request.Content = JsonContent.Create(body);
        request.Headers.Add(AuthTestApp.CsrfHeader, "1");
        request.Headers.Add("Cookie", $"__Host-velos_at={TestSession.AccessToken()}");
        return await _client.SendAsync(request);
    }

    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
        _auth.Dispose();
    }

    private sealed class FakeReminderStore : IReminderStore
    {
        public ReminderSettings? Settings { get; private set; }

        public Task<Result<ReminderState>> GetAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(new ReminderState(Settings, 0)));

        public Task<Result<Unit>> SaveSettingsAsync(Guid userId, ReminderSettings settings, CancellationToken cancellationToken)
        {
            Settings = settings;
            return Task.FromResult(Result.Ok());
        }

        public Task<Result<Unit>> SaveDeviceAsync(Guid userId, PushDevice device, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Result<bool>> RemoveDeviceAsync(Guid userId, string endpoint, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Result<IReadOnlyList<PushTarget>>> ListDevicesAsync(Guid userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
