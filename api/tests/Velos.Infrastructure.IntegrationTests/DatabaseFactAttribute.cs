namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// Teste que precisa do banco. Sem connection string, ou com uma que não seja local, o teste é
/// PULADO (não falha): `dotnet test` continua passando em qualquer máquina, e nunca em produção.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class DatabaseFactAttribute : FactAttribute
{
    private bool _requiresTestUser;
    private bool _requiresFreshUser;

    public DatabaseFactAttribute()
    {
        if (TestDatabase.ConnectionString is null)
        {
            Skip = "Sem ConnectionStrings:Velos. Rode scripts/test-db.ps1 (banco local de teste).";
        }
        else if (!TestDatabase.IsLocal)
        {
            Skip = "Os testes de banco só rodam no banco local de teste (scripts/test-db.ps1), nunca em produção.";
        }
    }

    /// <summary>Também precisa de Tests:FreshUserId (usuário que nenhum outro teste toca).</summary>
    public bool RequiresFreshUser
    {
        get => _requiresFreshUser;
        set
        {
            _requiresFreshUser = value;
            if (value && Skip is null && TestDatabase.FreshUserId is null)
            {
                Skip = "Sem Tests:FreshUserId (scripts/test-db.ps1).";
            }
        }
    }

    /// <summary>Também precisa de Tests:UserId (id de um usuário real).</summary>
    public bool RequiresTestUser
    {
        get => _requiresTestUser;
        set
        {
            _requiresTestUser = value;
            if (value && Skip is null && TestDatabase.TestUserId is null)
            {
                Skip = "Sem Tests:UserId (dotnet user-secrets).";
            }
        }
    }
}
