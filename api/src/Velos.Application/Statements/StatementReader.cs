using System.Text;
using Velos.Application.Common;

namespace Velos.Application.Statements;

/// <summary>
/// Spec 015, RN1: reconhece o formato e lê os movimentos. Código puro, sem banco e sem IA: os
/// valores saem do arquivo, nunca de um modelo.
/// </summary>
public static class StatementReader
{
    public const int MaxBytes = 1024 * 1024;
    public const int MaxLines = 500;

    private static readonly Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    static StatementReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <param name="positiveIsExpense">Só no CSV: faturas de cartão que trazem o gasto positivo (RN2).</param>
    public static Result<StatementRead> Read(byte[] content, bool positiveIsExpense)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.Length > MaxBytes) return Result.Failure<StatementRead>(ImportErrors.TooLarge);

        var text = Decode(content);

        var parsed = OfxParser.LooksLikeOfx(text)
            ? OfxParser.Parse(text).Map(lines => new StatementRead(StatementFormat.Ofx, lines))
            : CsvStatementParser.Parse(text, positiveIsExpense).Map(lines => new StatementRead(StatementFormat.Csv, lines));
        if (!parsed.IsSuccess) return parsed;

        var read = parsed.Value;
        if (read.Lines.Count == 0) return Result.Failure<StatementRead>(ImportErrors.Empty);
        if (read.Lines.Count > MaxLines) return Result.Failure<StatementRead>(ImportErrors.TooManyLines);
        return parsed;
    }

    /// <summary>UTF-8 quando é UTF-8 válido; senão Windows-1252, o padrão dos bancos brasileiros.</summary>
    private static string Decode(byte[] content)
    {
        string text;
        try
        {
            text = StrictUtf8.GetString(content);
        }
        catch (DecoderFallbackException)
        {
            text = Encoding.GetEncoding(1252).GetString(content);
        }

        return text.TrimStart('﻿');
    }

    private static Result<TOut> Map<TIn, TOut>(this Result<TIn> result, Func<TIn, TOut> map) =>
        result.IsSuccess ? Result.Success(map(result.Value)) : Result.Failure<TOut>(result.Error!);
}
