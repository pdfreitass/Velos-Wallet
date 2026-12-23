using Velos.Domain.Transactions;

namespace Velos.Domain.Categories;

/// <summary>RN3 da spec 029: o texto da situação sai daqui (nunca só a cor).</summary>
public enum LimitStatus
{
    /// <summary>Menos de 80% do limite: "Restam R$ X".</summary>
    Within,

    /// <summary>De 80% a 100%, inclusive: "Perto do limite · restam R$ X".</summary>
    Near,

    /// <summary>Acima de 100%: "Passou R$ X do limite".</summary>
    Over,
}

/// <summary>
/// RN1 e RN3 da spec 029. A função <c>claim_due_limit_alerts</c> (0030) repete a RN3 no banco, para os
/// avisos; um teste de integração compara as duas nas bordas.
/// </summary>
public static class LimitRules
{
    /// <summary>A partir desta parte do limite, a categoria está "perto".</summary>
    public const int NearPercent = 80;

    public const long MaxLimitCents = TransactionRules.MaxAmountCents;

    /// <summary>
    /// A conta é inteira: nada de porcentagem arredondada, senão R$ 399,99 de R$ 500 viraria 80%.
    /// <see cref="decimal"/> só para a multiplicação não estourar com somas muito grandes.
    /// </summary>
    public static LimitStatus StatusOf(long spentCents, long limitCents)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(spentCents);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limitCents);

        if (spentCents > limitCents) return LimitStatus.Over;
        return (decimal)spentCents * 100 >= (decimal)limitCents * NearPercent ? LimitStatus.Near : LimitStatus.Within;
    }
}
