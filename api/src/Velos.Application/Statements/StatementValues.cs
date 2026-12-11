using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Velos.Application.Statements;

/// <summary>Leitura de valores e datas comum ao OFX e ao CSV.</summary>
internal static class StatementValues
{
    /// <summary>Acima disto não é valor de extrato; o limite de verdade é o do domínio, bem menor.</summary>
    private const decimal MaxParsableValue = 1_000_000_000_000m;

    private static readonly string[] DateFormats = ["dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd-MM-yyyy", "dd/MM/yy", "yyyyMMdd"];

    /// <summary>
    /// "-1.234,56", "1234.56", "R$ 10,00", "+3500.00". Com ponto e vírgula, o último é o decimal; só com
    /// ponto, ele é decimal se vier seguido de 1 ou 2 dígitos ("3.500" é três mil e quinhentos).
    /// </summary>
    /// <param name="dotIsDecimal">OFX: o ponto é sempre o decimal (especificação do formato).</param>
    public static bool TryParseCents(string raw, out long cents, bool dotIsDecimal = false)
    {
        cents = 0;
        var text = raw.Replace("R$", "", StringComparison.OrdinalIgnoreCase)
            .Replace(" ", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal);
        if (text.Length == 0) return false;

        var negative = false;
        if (text[0] is '-' or '+') { negative = text[0] == '-'; text = text[1..]; }
        else if (text[^1] == '-') { negative = true; text = text[..^1]; }

        var lastComma = text.LastIndexOf(',');
        var lastDot = text.LastIndexOf('.');
        if (lastComma >= 0 && lastDot >= 0)
        {
            text = lastComma > lastDot
                ? text.Replace(".", "", StringComparison.Ordinal).Replace(',', '.')
                : text.Replace(",", "", StringComparison.Ordinal);
        }
        else if (lastComma >= 0)
        {
            text = text.Replace(',', '.');
        }
        else if (lastDot >= 0 && !dotIsDecimal && (text.Count(c => c == '.') > 1 || text.Length - lastDot - 1 == 3))
        {
            text = text.Replace(".", "", StringComparison.Ordinal);
        }

        if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)) return false;

        // Antes de multiplicar (spec 021, achado VW-17): perto do máximo do decimal, "value * 100"
        // estoura e virava erro 500. Nenhum valor real passa de 1 trilhão; o teto do domínio é menor.
        if (value > MaxParsableValue) return false;
        var scaled = value * 100;
        if (scaled != decimal.Truncate(scaled) || scaled > long.MaxValue) return false;

        cents = (long)scaled * (negative ? -1 : 1);
        return true;
    }

    public static bool TryParseDate(string raw, out DateOnly date) =>
        DateOnly.TryParseExact(raw.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    /// <summary>Espaços repetidos viram um; pontas sem espaço.</summary>
    public static string CleanDescription(string raw) =>
        string.Join(' ', raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Id estável de um movimento sem identificador próprio (RN4).</summary>
    public static string HashId(string prefix, DateOnly date, long cents, string description, int occurrence)
    {
        var key = $"{date:yyyy-MM-dd}|{cents}|{description}|{occurrence}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return prefix + Convert.ToHexStringLower(hash.AsSpan(0, 16));
    }
}
