using Velos.Domain.Transactions;

namespace Velos.Application.Statements;

/// <summary>RN3: as regras do lançamento manual, aplicadas a cada movimento do arquivo.</summary>
internal static class ImportRules
{
    public const int MaxImportIdLength = 300;

    /// <summary>Descrição cortada em 100 caracteres em vez de recusada; vazia vira nula.</summary>
    public static string? FitDescription(string? description)
    {
        var trimmed = description?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        return trimmed.Length <= TransactionRules.DescriptionMaxLength
            ? trimmed
            : trimmed[..TransactionRules.DescriptionMaxLength].TrimEnd();
    }

    /// <summary>O motivo de a linha não poder entrar, ou <c>null</c>.</summary>
    public static string? Problem(DateOnly date, long amountCents, DateOnly today)
    {
        if (date < TransactionRules.MinDate) return "Data anterior a 2000";
        if (date > today) return "Data no futuro";
        if (!TransactionRules.IsValidAmount(amountCents)) return "Valor acima do máximo";
        return null;
    }
}
