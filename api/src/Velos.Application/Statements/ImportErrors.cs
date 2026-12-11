using Velos.Application.Common;

namespace Velos.Application.Statements;

/// <summary>Spec 015. O front traduz pelo código; a mensagem já serve como texto padrão.</summary>
public static class ImportErrors
{
    public static readonly AppError TooLarge = new(
        "import_too_large", ErrorKind.Validation, "O arquivo passa de 1 MB. Exporte um período menor.");

    public static readonly AppError UnrecognizedFormat = new(
        "import_unrecognized_format", ErrorKind.Validation,
        "Não reconhecemos este arquivo. Use o extrato em OFX ou um CSV com colunas de data, valor e descrição.");

    public static readonly AppError Empty = new(
        "import_empty", ErrorKind.Validation, "O arquivo não tem nenhum movimento.");

    public static readonly AppError TooManyLines = new(
        "import_too_many_lines", ErrorKind.Validation,
        $"O arquivo tem mais de {StatementReader.MaxLines} movimentos. Exporte um período menor.");

    public static AppError InvalidLine(int line, string reason) => new(
        "import_invalid_line", ErrorKind.Validation, $"Não conseguimos ler a linha {line} do arquivo: {reason}.");

    public static readonly AppError NothingSelected = new(
        "import_nothing_selected", ErrorKind.Validation, "Marque pelo menos um movimento para importar.");
}
