using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Statements;
using Velos.Domain.Categories;

namespace Velos.Application.Tests.Statements;

/// <summary>Store em memória: contas e categorias por dono, ids importados por conta.</summary>
internal sealed class FakeStatementImportStore : IStatementImportStore
{
    private readonly Dictionary<Guid, Guid> _accountOwner = [];
    private readonly Dictionary<Guid, (Guid Owner, CategoryType Type)> _categories = [];

    public HashSet<(Guid Account, string ImportId)> Imported { get; } = [];

    public List<ExistingMovement> Existing { get; } = [];

    public CategoryHints Hints { get; set; } = CategoryHints.None;

    public List<ImportRow> Saved { get; } = [];

    public Guid AddAccount(Guid owner)
    {
        var id = Guid.NewGuid();
        _accountOwner[id] = owner;
        return id;
    }

    public Guid AddCategory(Guid owner, CategoryType type)
    {
        var id = Guid.NewGuid();
        _categories[id] = (owner, type);
        return id;
    }

    public Task<Result<ImportReferences>> GetReferencesAsync(
        Guid userId, Guid accountId, IReadOnlyCollection<Guid> categoryIds, CancellationToken cancellationToken)
    {
        var accountFound = _accountOwner.TryGetValue(accountId, out var owner) && owner == userId;
        var categories = categoryIds
            .Where(id => _categories.TryGetValue(id, out var c) && c.Owner == userId)
            .ToDictionary(id => id, id => _categories[id].Type);
        return Task.FromResult(Result.Success(new ImportReferences(accountFound, categories)));
    }

    public Task<Result<IReadOnlySet<string>>> FindImportedAsync(
        Guid userId, Guid accountId, IReadOnlyCollection<string> importIds, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success<IReadOnlySet<string>>(
            importIds.Where(id => Imported.Contains((accountId, id))).ToHashSet()));

    public Task<Result<IReadOnlyList<ExistingMovement>>> FindExistingAsync(
        Guid userId, Guid accountId, DateOnly firstDate, DateOnly lastDate, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success<IReadOnlyList<ExistingMovement>>(
            Existing.Where(m => m.Date >= firstDate && m.Date <= lastDate).ToList()));

    public Task<Result<CategoryHints>> GetCategoryHintsAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success(Hints));

    public Task<Result<int>> ImportAsync(
        Guid userId, Guid accountId, IReadOnlyList<ImportRow> rows, CancellationToken cancellationToken)
    {
        var inserted = 0;
        foreach (var row in rows)
        {
            if (!Imported.Add((accountId, row.ImportId))) continue;
            Saved.Add(row);
            inserted++;
        }

        return Task.FromResult(Result.Success(inserted));
    }
}
