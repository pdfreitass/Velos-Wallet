using System.Globalization;
using System.Text;
using Velos.Application.Common;

namespace Velos.Application.Statements;

/// <summary>
/// CSV com cabeçalho: as colunas de data, valor e descrição são achadas pelo nome. Separador
/// <c>;</c>, <c>,</c> ou tab. Campos entre aspas podem conter o separador (não quebras de linha).
/// </summary>
internal static class CsvStatementParser
{
    private static readonly string[] DateNames = ["data", "date", "dt"];
    private static readonly string[] AmountNames = ["valor", "amount", "value", "quantia"];
    private static readonly string[] DescriptionNames =
        ["descricao", "description", "historico", "title", "titulo", "memo", "estabelecimento", "lancamento", "detalhes"];
    private static readonly string[] IdNames = ["identificador", "fitid"];
    private static readonly char[] Separators = [';', ',', '\t'];

    public static Result<IReadOnlyList<StatementLine>> Parse(string text, bool positiveIsExpense)
    {
        var rows = text.Split('\n').Select(row => row.TrimEnd('\r')).ToList();
        var headerIndex = rows.FindIndex(row => row.Trim().Length > 0);
        if (headerIndex < 0) return Result.Failure<IReadOnlyList<StatementLine>>(ImportErrors.UnrecognizedFormat);

        var separator = DetectSeparator(rows[headerIndex]);
        var header = SplitRow(rows[headerIndex], separator).Select(Normalize).ToList();
        var dateColumn = Find(header, DateNames);
        var amountColumn = Find(header, AmountNames);
        var descriptionColumn = Find(header, DescriptionNames);
        var idColumn = Find(header, IdNames);
        if (dateColumn < 0 || amountColumn < 0 || descriptionColumn < 0)
        {
            return Result.Failure<IReadOnlyList<StatementLine>>(ImportErrors.UnrecognizedFormat);
        }

        var lines = new List<StatementLine>();
        var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = headerIndex + 1; index < rows.Count; index++)
        {
            if (rows[index].Trim().Length == 0) continue;
            var lineNumber = index + 1;
            var fields = SplitRow(rows[index], separator);
            string Field(int column) => column >= 0 && column < fields.Count ? fields[column] : "";

            if (!StatementValues.TryParseDate(Field(dateColumn), out var date))
            {
                return Result.Failure<IReadOnlyList<StatementLine>>(ImportErrors.InvalidLine(lineNumber, "data inválida"));
            }

            if (!StatementValues.TryParseCents(Field(amountColumn), out var cents))
            {
                return Result.Failure<IReadOnlyList<StatementLine>>(ImportErrors.InvalidLine(lineNumber, "valor inválido"));
            }

            if (cents == 0) continue;

            var description = StatementValues.CleanDescription(Field(descriptionColumn));
            var ownId = Field(idColumn).Trim();
            string importId;
            if (ownId.Length > 0)
            {
                var seen = occurrences["id|" + ownId] = occurrences.GetValueOrDefault("id|" + ownId) + 1;
                importId = seen == 1 ? "csv:" + ownId : $"csv:{ownId}#{seen}";
            }
            else
            {
                var key = $"{date}|{cents}|{description}";
                occurrences[key] = occurrences.GetValueOrDefault(key) + 1;
                importId = StatementValues.HashId("csv:", date, cents, description, occurrences[key]);
            }

            lines.Add(new StatementLine(date, positiveIsExpense ? -cents : cents, description, importId));

            // Para assim que passa do limite (spec 021, achado VW-16): ler o resto do arquivo só
            // gastaria processador para dar o mesmo erro no fim.
            if (lines.Count > StatementReader.MaxLines)
            {
                return Result.Failure<IReadOnlyList<StatementLine>>(ImportErrors.TooManyLines);
            }
        }

        return Result.Success<IReadOnlyList<StatementLine>>(lines);
    }

    private static char DetectSeparator(string header)
    {
        var counts = Separators.Select(c => (c, SplitRow(header, c).Count)).ToList();
        return counts.MaxBy(pair => pair.Count).c;
    }

    /// <summary>Coluna cujo nome é um dos candidatos ou começa por um deles ("data lancamento", "valor (r$)").</summary>
    private static int Find(List<string> header, string[] names)
    {
        var exact = header.FindIndex(column => names.Contains(column));
        return exact >= 0 ? exact : header.FindIndex(column => names.Any(name => column.StartsWith(name + " ", StringComparison.Ordinal)));
    }

    /// <summary>Minúsculas, sem acento e sem espaços nas pontas: "Descrição " vira "descricao".</summary>
    private static string Normalize(string name)
    {
        var decomposed = name.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) builder.Append(c);
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    private static List<string> SplitRow(string row, char separator)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < row.Length; i++)
        {
            var c = row[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < row.Length && row[i + 1] == '"') { current.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else current.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == separator) { fields.Add(current.ToString()); current.Clear(); }
            else current.Append(c);
        }

        fields.Add(current.ToString());
        return fields;
    }
}
