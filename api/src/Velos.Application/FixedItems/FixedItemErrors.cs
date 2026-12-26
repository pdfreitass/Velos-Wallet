using Velos.Application.Common;

namespace Velos.Application.FixedItems;

public static class FixedItemErrors
{
    /// <summary>Inexistente ou de outra pessoa: a mesma resposta (CA-seg).</summary>
    public static readonly AppError NotFound = new("not_found", ErrorKind.NotFound, "Conta fixa não encontrada.");

    /// <summary>RN7: outro toque, ou outro aparelho, chegou antes.</summary>
    public static readonly AppError AlreadySettled = new(
        "fixed_item_already_settled", ErrorKind.Conflict, "Este mês já foi marcado. Atualize a tela para conferir.");

    public static readonly AppError NotDue = new(
        "fixed_item_not_due", ErrorKind.Conflict, "Esta conta fixa não vale neste mês. Atualize a tela para conferir.");

    public static readonly AppError TransactionUnavailable = new(
        "fixed_item_transaction_unavailable",
        ErrorKind.Conflict,
        "Este lançamento não pode ser usado: foi excluído, mudou de tipo ou já está em outra conta fixa.");

    /// <summary>A resposta do banco vira sucesso ou um dos erros acima.</summary>
    internal static Result<Unit> ToResult(Result<FixedMonthChange> change) => change switch
    {
        { IsSuccess: false } => Result.Failure<Unit>(change.Error!),
        { Value: FixedMonthChange.Done } => Result.Ok(),
        { Value: FixedMonthChange.NotFound } => Result.Failure<Unit>(NotFound),
        { Value: FixedMonthChange.AlreadySettled } => Result.Failure<Unit>(AlreadySettled),
        { Value: FixedMonthChange.NotDue } => Result.Failure<Unit>(NotDue),
        { Value: FixedMonthChange.TransactionUnavailable } => Result.Failure<Unit>(TransactionUnavailable),
        _ => throw new InvalidOperationException($"Resposta desconhecida: {change.Value}"),
    };

    /// <summary>Gravações em que o banco só diz se a conta fixa existe.</summary>
    internal static Result<Unit> ToResult(Result<bool> changed) =>
        !changed.IsSuccess ? Result.Failure<Unit>(changed.Error!)
        : changed.Value ? Result.Ok()
        : Result.Failure<Unit>(NotFound);
}
