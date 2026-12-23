using Velos.Domain.Categories;
using Velos.Domain.Transactions;

namespace Velos.Application.Statements;

/// <summary>Situação de uma linha na revisão (spec 015, RN3 a RN5).</summary>
public enum ImportLineStatus
{
    /// <summary>Pronta para importar.</summary>
    New,

    /// <summary>O mesmo movimento já entrou nesta conta (RN4): não pode ser marcada.</summary>
    AlreadyImported,

    /// <summary>Há transação com a mesma data, valor e tipo (RN5): vem desmarcada.</summary>
    LooksDuplicate,

    /// <summary>Quebra uma regra do lançamento (RN3), ex.: data no futuro: não pode ser marcada.</summary>
    Invalid,
}

/// <summary>
/// Uma linha da revisão. O valor é positivo; o sentido está em <see cref="Type"/>. O <see cref="NameKey"/>
/// junta as linhas do mesmo nome (RN9); é nulo quando a descrição só tem palavras de banco.
/// </summary>
public sealed record ImportPreviewLine(
    string ImportId,
    DateOnly Date,
    long AmountCents,
    TransactionType Type,
    string? Description,
    string? NameKey,
    Guid? SuggestedCategoryId,
    ImportLineStatus Status,
    string? Problem);

public sealed record ImportPreview(StatementFormat Format, IReadOnlyList<ImportPreviewLine> Lines);

/// <summary>Resultado da importação: quantas entraram e quantas já existiam (RN4).</summary>
public sealed record ImportOutcome(int Imported, int Skipped);

/// <summary>Uma transação a importar, já validada.</summary>
public sealed record ImportRow(
    TransactionType Type, long AmountCents, DateOnly Date, string? Description, Guid CategoryId, string ImportId);

/// <summary>Uma transação que já existe na conta, para a RN5.</summary>
public sealed record ExistingMovement(DateOnly Date, long AmountCents, TransactionType Type);

/// <summary>Uma descrição já categorizada pela pessoa, para a RN6.</summary>
public sealed record CategoryHint(TransactionType Type, string Description, Guid CategoryId);

/// <summary>
/// RN6: a categoria mais recente da mesma descrição e, se não houver, do mesmo nome limpo. Loja nunca
/// vista fica sem sugestão: preencher com a última usada gravava a categoria errada sem ninguém ver.
/// </summary>
public sealed class CategoryHints
{
    public static readonly CategoryHints None = new([]);

    private readonly Dictionary<(TransactionType, string), Guid> _byText = [];
    private readonly Dictionary<(TransactionType, string), Guid> _byName = [];

    /// <param name="recentFirst">O histórico da pessoa, do mais recente para o mais antigo.</param>
    public CategoryHints(IEnumerable<CategoryHint> recentFirst)
    {
        ArgumentNullException.ThrowIfNull(recentFirst);
        foreach (var hint in recentFirst)
        {
            // TryAdd: fica a primeira, que é a mais recente.
            _byText.TryAdd((hint.Type, BankDescription.Normalize(hint.Description)), hint.CategoryId);
            if (BankDescription.Name(hint.Description) is { } name) _byName.TryAdd((hint.Type, name), hint.CategoryId);
        }
    }

    public Guid? Suggest(TransactionType type, string? description)
    {
        if (_byText.TryGetValue((type, BankDescription.Normalize(description)), out var same)) return same;
        return BankDescription.Name(description) is { } name && _byName.TryGetValue((type, name), out var similar) ? similar : null;
    }
}

/// <summary>RN10 da spec 004 para a importação: a conta e as categorias, só entre as do usuário.</summary>
public sealed record ImportReferences(bool AccountFound, IReadOnlyDictionary<Guid, CategoryType> Categories);
