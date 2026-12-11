using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Domain.Transactions;

namespace Velos.Application.Profiles;

/// <summary>Uma movimentação como vai no CSV: nomes legíveis no lugar dos ids.</summary>
public sealed record ExportedTransaction(
    DateOnly Date,
    string Type,
    long AmountCents,
    string Account,
    string? TransferAccount,
    string? Category,
    string? Description,
    int? InstallmentNumber,
    int? InstallmentCount);

/// <summary>Um arquivo pronto para baixar.</summary>
public sealed record ExportFile(string FileName, string ContentType, byte[] Content);

public enum ExportFormat
{
    Json,
    Csv,
}

/// <summary>
/// Levar os próprios dados (spec 014, RN5; LGPD art. 18, II e V). JSON com tudo, fiel, para
/// portabilidade; CSV das movimentações, para abrir no Excel.
/// </summary>
public sealed class ExportMyDataHandler(IMyAccountStore store, IUserContext user, TimeProvider time)
{
    private const string ReadMe =
        "Seus dados no Velos Wallet. Valores em centavos (12345 = R$ 123,45). Datas no formato " +
        "AAAA-MM-DD. Cada lista é uma tabela do app, com todas as colunas que guardamos sobre você. " +
        "Este arquivo é a cópia fiel; o CSV é para planilha e põe um apóstrofo antes de texto que " +
        "começa com =, +, - ou @, para o Excel não o executar como fórmula. As chaves de acesso " +
        "aparecem sem o código: guardamos só uma impressão dele (hash), que não abre nada.";

    public static readonly AppError InvalidFormat = new("invalid_format", ErrorKind.Validation, "Formato inválido: use json ou csv.");

    /// <summary>
    /// Teto de movimentações numa exportação (revisão de segurança da spec 014). Pela cota da 0023
    /// (5 000 por dia), uma conta enche a memória da API (512 MB) em poucas semanas; 50 000 são mais
    /// de 10 anos de uso diário intenso. Acima disso, a cópia é pedida pelo canal do titular.
    /// </summary>
    public const int MaxTransactions = 50_000;

    public static readonly AppError ExportTooLarge = new(
        "export_too_large",
        ErrorKind.Conflict,
        "Seus dados passam do tamanho que o app baixa de uma vez. Peça a cópia pelo email de privacidade e enviamos em até 15 dias.");

    /// <summary>O formato pedido na URL (<c>?formato=</c>); vazio é JSON.</summary>
    public Task<Result<ExportFile>> HandleAsync(string? format, CancellationToken cancellationToken) =>
        format?.ToUpperInvariant() switch
        {
            null or "" or "JSON" => HandleAsync(ExportFormat.Json, cancellationToken),
            "CSV" => HandleAsync(ExportFormat.Csv, cancellationToken),
            _ => Task.FromResult(Result.Failure<ExportFile>(InvalidFormat)),
        };

    public async Task<Result<ExportFile>> HandleAsync(ExportFormat format, CancellationToken cancellationToken)
    {
        // O dia de quem baixa (São Paulo), não o do servidor: às 22h ainda é hoje.
        var day = TransactionRules.Today(time).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (format == ExportFormat.Csv)
        {
            var rows = await store.ExportTransactionsAsync(MaxTransactions, cancellationToken);
            if (!rows.IsSuccess)
            {
                return Result.Failure<ExportFile>(rows.Error!);
            }

            return rows.Value.Count > MaxTransactions
                ? Result.Failure<ExportFile>(ExportTooLarge)
                : Result.Success(new ExportFile($"velos-movimentacoes-{day}.csv", "text/csv; charset=utf-8", TransactionsCsv.Build(rows.Value)));
        }

        var data = await store.ExportJsonAsync(MaxTransactions, cancellationToken);
        if (!data.IsSuccess)
        {
            return Result.Failure<ExportFile>(data.Error!);
        }

        if (data.Value is null)
        {
            return Result.Failure<ExportFile>(ExportTooLarge);
        }

        return Result.Success(new ExportFile($"velos-dados-{day}.json", "application/json", Wrap(data.Value)));
    }

    /// <summary>
    /// O cabeçalho vem primeiro (quem abre o arquivo lê o "_leia_me" antes dos dados), e os dados do
    /// banco entram como estão, já indentados: nenhuma cópia em árvore (JsonNode) de um documento
    /// que pode ter dezenas de MB.
    /// </summary>
    private byte[] Wrap(string data)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("_leia_me", ReadMe);
            writer.WriteString("exportado_em", time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
            writer.WriteString("email", user.Email);
            writer.WritePropertyName("dados");
            writer.WriteRawValue(data, skipInputValidation: true);
            writer.WriteEndObject();
        }

        return buffer.ToArray();
    }
}

/// <summary>
/// CSV para o Excel em português: separador ";", BOM UTF-8 (senão o acento quebra) e valor em reais
/// com vírgula. Todo texto vai entre aspas, com as aspas dobradas: a descrição é livre e pode vir de
/// um extrato importado (MEMO do OFX), isto é, de terceiros.
/// </summary>
public static partial class TransactionsCsv
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static byte[] Build(IReadOnlyList<ExportedTransaction> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var csv = new StringBuilder();
        csv.Append("Data;Tipo;Valor (R$);Conta;Conta de destino;Categoria;Descrição;Parcela\r\n");
        foreach (var row in rows)
        {
            csv.Append(row.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)).Append(';')
                .Append(Field(TypeName(row.Type))).Append(';')
                .Append((row.AmountCents / 100m).ToString("N2", PtBr)).Append(';')
                .Append(Field(row.Account)).Append(';')
                .Append(Field(row.TransferAccount)).Append(';')
                .Append(Field(row.Category)).Append(';')
                .Append(Field(row.Description)).Append(';')
                .Append(row.InstallmentNumber is { } number ? $"{number}/{row.InstallmentCount}" : string.Empty)
                .Append("\r\n");
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    private static string TypeName(string type) => type switch
    {
        "income" => "Receita",
        "expense" => "Despesa",
        "transfer" => "Transferência",
        _ => type,
    };

    /// <summary>
    /// Início de célula com fórmula (=, +, -, @): no começo do texto e depois de vírgula, ";", tab
    /// ou quebra de linha. O Excel em inglês e o LibreOffice abrem .csv separando por vírgula.
    /// </summary>
    [GeneratedRegex(@"(^|[,;\t\r\n])(\s*)([=+\-@])")]
    private static partial Regex FormulaStart();

    private static string Field(string? value) =>
        string.IsNullOrEmpty(value)
            ? string.Empty
            : "\"" + FormulaStart().Replace(value, "$1$2'$3").Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
