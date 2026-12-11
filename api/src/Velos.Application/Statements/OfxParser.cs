using System.Net;
using System.Text.RegularExpressions;
using Velos.Application.Common;

namespace Velos.Application.Statements;

/// <summary>
/// OFX 1.x (SGML: tags de valor sem fecho, o que os bancos brasileiros exportam) e 2.x (XML). Só a
/// parte usada: os blocos <c>STMTTRN</c> de extrato de conta e de cartão.
/// </summary>
internal static partial class OfxParser
{
    public static bool LooksLikeOfx(string text) =>
        text.Contains("<OFX>", StringComparison.OrdinalIgnoreCase)
        || text.Contains("OFXHEADER", StringComparison.OrdinalIgnoreCase);

    public static Result<IReadOnlyList<StatementLine>> Parse(string text)
    {
        var blocks = StartTag().Split(text).Skip(1).ToList();
        var lines = new List<StatementLine>(blocks.Count);
        var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var index = 0; index < blocks.Count; index++)
        {
            var block = EndOfBlock().Split(blocks[index], 2)[0];
            var number = index + 1;

            if (!StatementValues.TryParseDate(Truncate(Tag(block, "DTPOSTED"), 8), out var date))
            {
                return Fail($"movimento {number}", "data inválida");
            }

            if (!StatementValues.TryParseCents(Tag(block, "TRNAMT"), out var cents, dotIsDecimal: true))
            {
                return Fail($"movimento {number}", "valor inválido");
            }

            if (cents == 0) continue;

            var memo = Tag(block, "MEMO");
            var description = StatementValues.CleanDescription(memo.Length > 0 ? memo : Tag(block, "NAME"));
            var fitId = Tag(block, "FITID");
            string importId;
            if (fitId.Length > 0)
            {
                // FITID repetido no mesmo arquivo (há bancos que repetem): a 2.ª ocorrência ganha "#2".
                var seen = occurrences[fitId] = occurrences.GetValueOrDefault(fitId) + 1;
                importId = seen == 1 ? "ofx:" + fitId : $"ofx:{fitId}#{seen}";
            }
            else
            {
                var key = $"{date}|{cents}|{description}";
                occurrences[key] = occurrences.GetValueOrDefault(key) + 1;
                importId = StatementValues.HashId("ofx#", date, cents, description, occurrences[key]);
            }

            lines.Add(new StatementLine(date, cents, description, importId));

            // Para assim que passa do limite (spec 021, achado VW-16), sem ler o resto do arquivo.
            if (lines.Count > StatementReader.MaxLines)
            {
                return Result.Failure<IReadOnlyList<StatementLine>>(ImportErrors.TooManyLines);
            }
        }

        return Result.Success<IReadOnlyList<StatementLine>>(lines);
    }

    /// <summary>Valor da tag até o próximo "&lt;" ou fim de linha (serve para SGML e XML).</summary>
    private static string Tag(string block, string name)
    {
        var match = Regex.Match(block, $"<{name}>([^<\\r\\n]*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value).Trim() : "";
    }

    private static string Truncate(string value, int length) => value.Length > length ? value[..length] : value;

    private static Result<IReadOnlyList<StatementLine>> Fail(string where, string reason) =>
        Result.Failure<IReadOnlyList<StatementLine>>(
            new AppError("import_invalid_line", ErrorKind.Validation, $"Não conseguimos ler o {where} do arquivo: {reason}."));

    [GeneratedRegex("<STMTTRN>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StartTag();

    [GeneratedRegex("</STMTTRN>|</BANKTRANLIST>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EndOfBlock();
}
