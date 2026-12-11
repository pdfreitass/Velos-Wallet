using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Velos.Infrastructure.Persistence;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// Configuração dos testes de banco: a variável ConnectionStrings__Velos, apontada pelo
/// scripts/test-db.ps1 para um Postgres local e descartável.
/// </summary>
internal static class TestDatabase
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddUserSecrets(typeof(TestDatabase).Assembly, optional: true)
        .AddEnvironmentVariables()
        .Build();

    public static string? ConnectionString => Configuration.GetConnectionString("Velos");

    /// <summary>Id de um usuário real (Tests:UserId), para provar que ele vê só o próprio perfil.</summary>
    public static Guid? TestUserId =>
        Guid.TryParse(Configuration["Tests:UserId"], out var id) ? id : null;

    /// <summary>
    /// Segundo usuário do banco de teste (Tests:FreshUserId) que nenhum outro teste toca: para o que
    /// só acontece com quem nunca usou o recurso (ex.: o primeiro aparelho cria o lembrete).
    /// </summary>
    public static Guid? FreshUserId =>
        Guid.TryParse(Configuration["Tests:FreshUserId"], out var id) ? id : null;

    /// <summary>Sessão viva do usuário novo em auth.sessions (Tests:FreshSessionId): encerrar a conta a exige (0024).</summary>
    public static Guid? FreshSessionId =>
        Guid.TryParse(Configuration["Tests:FreshSessionId"], out var id) ? id : null;

    /// <summary>Sessão viva da conta de teste em auth.sessions (Tests:TestSessionId): gerar chave de acesso a exige (0025).</summary>
    public static Guid? TestSessionId =>
        Guid.TryParse(Configuration["Tests:TestSessionId"], out var id) ? id : null;

    /// <summary>
    /// Spec 021 (achado VW-41): os testes gravam e apagam dados, então só rodam num banco local e
    /// descartável (scripts/test-db.ps1), nunca no Supabase de produção.
    /// </summary>
    public static bool IsLocal
    {
        get
        {
            if (ConnectionString is null) return false;
            var host = new Npgsql.NpgsqlConnectionStringBuilder(ConnectionString).Host;
            return host is "localhost" or "127.0.0.1" or "::1";
        }
    }

    public static VelosDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<VelosDbContext>().UseNpgsql(ConnectionString).Options);
}
