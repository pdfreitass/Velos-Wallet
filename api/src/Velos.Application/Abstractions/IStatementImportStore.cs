using Velos.Application.Common;
using Velos.Application.Statements;

namespace Velos.Application.Abstractions;

/// <summary>
/// Spec 015. Tudo filtrado pelo <c>userId</c> do <see cref="IUserContext"/> além da RLS. Conta ou
/// categoria de outra pessoa aparece como não encontrada.
/// </summary>
public interface IStatementImportStore
{
    Task<Result<ImportReferences>> GetReferencesAsync(
        Guid userId, Guid accountId, IReadOnlyCollection<Guid> categoryIds, CancellationToken cancellationToken);

    /// <summary>RN4: quais destes ids já foram importados nesta conta.</summary>
    Task<Result<IReadOnlySet<string>>> FindImportedAsync(
        Guid userId, Guid accountId, IReadOnlyCollection<string> importIds, CancellationToken cancellationToken);

    /// <summary>RN5: transações da conta no período (data, valor, tipo).</summary>
    Task<Result<IReadOnlyList<ExistingMovement>>> FindExistingAsync(
        Guid userId, Guid accountId, DateOnly firstDate, DateOnly lastDate, CancellationToken cancellationToken);

    /// <summary>RN6.</summary>
    Task<Result<CategoryHints>> GetCategoryHintsAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>RN7: tudo numa transação. Linha já importada (mesmo id na conta) é ignorada, não falha.</summary>
    /// <returns>Quantas foram inseridas.</returns>
    Task<Result<int>> ImportAsync(
        Guid userId, Guid accountId, IReadOnlyList<ImportRow> rows, CancellationToken cancellationToken);
}
