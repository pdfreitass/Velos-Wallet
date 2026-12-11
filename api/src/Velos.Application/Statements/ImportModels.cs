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

/// <summary>Uma linha da revisão. O valor é positivo; o sentido está em <see cref="Type"/>.</summary>
public sealed record ImportPreviewLine(
    string ImportId,
    DateOnly Date,
    long AmountCents,
    TransactionType Type,
    string? Description,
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

/// <summary>
/// RN6: categoria mais recente por tipo e descrição normalizada, e a última usada de cada tipo.
/// </summary>
public sealed record CategoryHints(
    IReadOnlyDictionary<(TransactionType Type, string Description), Guid> ByDescription,
    IReadOnlyDictionary<TransactionType, Guid> LastByType)
{
    public static readonly CategoryHints None = new(
        new Dictionary<(TransactionType, string), Guid>(), new Dictionary<TransactionType, Guid>());

    public Guid? Suggest(TransactionType type, string? description)
    {
        var key = Normalize(description);
        if (key.Length > 0 && ByDescription.TryGetValue((type, key), out var byDescription)) return byDescription;
        return LastByType.TryGetValue(type, out var last) ? last : null;
    }

    /// <summary>Igual ao SQL do store: minúsculas, espaços repetidos viram um, pontas sem espaço.</summary>
    public static string Normalize(string? description) =>
        description is null ? "" : string.Join(' ', description.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

/// <summary>RN10 da spec 004 para a importação: a conta e as categorias, só entre as do usuário.</summary>
public sealed record ImportReferences(bool AccountFound, IReadOnlyDictionary<Guid, CategoryType> Categories);
