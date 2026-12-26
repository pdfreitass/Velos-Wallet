using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Velos.Api.Tests.Auth;

/// <summary>A sessão de uma pessoa: um JWT assinado por uma chave de teste (a API de verdade só aceita o do Supabase).</summary>
internal static class TestSession
{
    private static readonly SymmetricSecurityKey Key = new(Encoding.UTF8.GetBytes("chave-de-teste-com-32-bytes-ou-mais!!"));

    /// <summary>A API passa a aceitar os tokens de <see cref="AccessToken"/>.</summary>
    internal static void Accept(IServiceCollection services) =>
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.Authority = null;
            options.Configuration = new OpenIdConnectConfiguration();
            options.TokenValidationParameters.IssuerSigningKey = Key;
            options.TokenValidationParameters.ValidateIssuer = false;
        });

    /// <summary>Sem <paramref name="userId"/>, a pessoa de <see cref="FakeIdentityProvider.Session"/>.</summary>
    internal static string AccessToken(Guid? userId = null) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Subject = new ClaimsIdentity(
        [
            new Claim("sub", (userId ?? FakeIdentityProvider.Session.User.Id).ToString()),
            new Claim("email", "pedro@example.com"),
            new Claim("role", "authenticated"),
            new Claim("session_id", Guid.NewGuid().ToString()),
        ]),
        Audience = "authenticated",
        Expires = DateTime.UtcNow.AddHours(1),
        SigningCredentials = new SigningCredentials(Key, SecurityAlgorithms.HmacSha256),
    });
}
