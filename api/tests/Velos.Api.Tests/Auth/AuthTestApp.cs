using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Net.Http.Headers;

namespace Velos.Api.Tests.Auth;

/// <summary>
/// API de teste + client configurado para os testes de auth: NÃO segue redirects (os 302 são o que
/// se testa) e NÃO guarda cookies sozinho — cada cookie é lido e reenviado à mão, para afirmar o
/// valor e os atributos (httpOnly, Secure, SameSite, Max-Age, expiração) de cada um.
/// </summary>
internal sealed class AuthTestApp : IDisposable
{
    internal const string CsrfHeader = "X-Velos-Csrf";

    internal AuthApiFactory Factory { get; }

    internal HttpClient Client { get; }

    internal AuthTestApp(IReadOnlyDictionary<string, string>? settings = null)
    {
        Factory = new AuthApiFactory(settings);
        Client = Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = false,
        });
    }

    internal async Task<HttpResponseMessage> PostJsonAsync(string path, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Add(CsrfHeader, "1");
        return await Client.SendAsync(request);
    }

    /// <summary>Primeiro Set-Cookie com o nome dado, ou nulo se a resposta não o definiu.</summary>
    internal static SetCookieHeaderValue? Cookie(HttpResponseMessage response, string name)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            return null;
        }

        return values.Select(value => SetCookieHeaderValue.Parse(value)).FirstOrDefault(cookie => cookie.Name == name);
    }

    internal static HttpRequestMessage GetWithCookie(string path, string name, string value)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Cookie", $"{name}={value}");
        return request;
    }

    /// <summary>POST com o header CSRF e os cookies dados, já no formato do header Cookie.</summary>
    internal async Task<HttpResponseMessage> PostWithCookiesAsync(string path, string cookies)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(new { }) };
        request.Headers.Add(CsrfHeader, "1");
        request.Headers.Add("Cookie", cookies);
        return await Client.SendAsync(request);
    }

    /// <summary>Todos os Set-Cookie da resposta com o nome dado (para afirmar que NÃO houve nenhum).</summary>
    internal static IReadOnlyList<SetCookieHeaderValue> Cookies(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.Select(value => SetCookieHeaderValue.Parse(value)).Where(cookie => cookie.Name == name).ToList()
            : [];

    internal static void AssertRedirect(HttpResponseMessage response, string location)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(location, response.Headers.Location?.OriginalString);
    }

    /// <summary>Cookie que a resposta apagou: valor vazio e expiração no passado.</summary>
    internal static void AssertExpired(SetCookieHeaderValue? cookie)
    {
        Assert.NotNull(cookie);
        Assert.Equal(string.Empty, cookie!.Value.Value);
        Assert.True(cookie.Expires < DateTimeOffset.UtcNow);
    }

    public void Dispose()
    {
        Client.Dispose();
        Factory.Dispose();
    }
}
