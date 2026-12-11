namespace Velos.Domain.AccessKeys;

/// <summary>Situação de uma chave, calculada pelo relógio da API (nunca pelo do navegador).</summary>
public enum AccessKeyStatus
{
    Active,
    Expired,
    Revoked,
}

/// <summary>
/// Regras das chaves de acesso pessoais (spec 022). As mesmas valem no banco (migration 0025): o
/// check do nome e da validade, e os tetos na função <c>create_personal_access_token</c>.
/// </summary>
public static class AccessKeyRules
{
    /// <summary>RN2: nome de 1 a 40 caracteres.</summary>
    public const int NameMaxLength = 40;

    /// <summary>RN3: validade padrão.</summary>
    public const int DefaultValidityDays = 90;

    /// <summary>RN3: as únicas validades aceitas. Não existe chave sem validade.</summary>
    public static readonly IReadOnlyList<int> ValidityDays = [30, 90, 365];

    /// <summary>RN9: chaves ativas ao mesmo tempo.</summary>
    public const int MaxActive = 5;

    /// <summary>RN9: chaves guardadas, ativas ou não (as revogadas e vencidas saem após 30 dias).</summary>
    public const int MaxStored = 50;

    public static bool IsAllowedValidity(int days) => ValidityDays.Contains(days);

    public static AccessKeyStatus StatusAt(DateTimeOffset now, DateTimeOffset expiresAt, DateTimeOffset? revokedAt) =>
        revokedAt is not null ? AccessKeyStatus.Revoked
        : expiresAt <= now ? AccessKeyStatus.Expired
        : AccessKeyStatus.Active;
}
