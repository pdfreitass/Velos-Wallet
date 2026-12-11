namespace Velos.Application.Statements;

public enum StatementFormat
{
    Ofx,
    Csv,
}

/// <summary>
/// Um movimento como está no arquivo. <see cref="AmountCents"/> tem sinal: negativo é saída (RN2).
/// <see cref="ImportId"/> identifica o movimento para não o importar duas vezes (RN4).
/// </summary>
public sealed record StatementLine(DateOnly Date, long AmountCents, string Description, string ImportId);

public sealed record StatementRead(StatementFormat Format, IReadOnlyList<StatementLine> Lines);
