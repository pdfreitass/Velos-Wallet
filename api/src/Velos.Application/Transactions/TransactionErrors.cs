using Velos.Application.Common;

namespace Velos.Application.Transactions;

public static class TransactionErrors
{
    /// <summary>Inexistente ou de outra pessoa: a mesma resposta (CA11).</summary>
    public static readonly AppError NotFound = new("not_found", ErrorKind.NotFound, "Transação não encontrada.");

    /// <summary>
    /// A mesma chave de idempotência com outro conteúdo (spec 021): não é a repetição de um pedido,
    /// então não se devolve o lançamento antigo como se fosse este.
    /// </summary>
    public static readonly AppError IdempotencyMismatch = new(
        "idempotency_mismatch",
        ErrorKind.Conflict,
        "Este lançamento já foi salvo com outros dados. Recarregue a página e confira.");

    public const string AccountNotFound = "Conta não encontrada";

    public const string TypeChangeNotAllowed = "O tipo só pode trocar entre despesa e receita";

    /// <summary>Spec 016, RN5.</summary>
    public const string InstallmentsOnlyForExpenses = "Só despesa pode ser parcelada";

    /// <summary>Spec 016, RN5.</summary>
    public const string InstallmentsOnlyOnCards = "Parcelar só no cartão de crédito";
}
