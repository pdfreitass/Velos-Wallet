using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Velos.Domain.Transactions;

namespace Velos.Domain.FixedItems;

/// <summary>
/// RN6 da spec 030: um lançamento "bem parecido" com a conta fixa tem o mesmo nome e quase o mesmo valor. Só
/// serve para sugerir: quem liga é a pessoa.
/// </summary>
public static partial class FixedItemMatch
{
    /// <summary>A mesma folga do radar de assinaturas (spec 027, RN2).</summary>
    public const int MaxVariationPercent = 25;

    /// <summary>Quantos dias antes do vencimento um pagamento já conta como sendo dele.</summary>
    public const int LeadDays = 10;

    private const int MinWordLength = 2;

    private static readonly HashSet<string> BankWords =
        BankDescription.BankWords.Select(WithoutAccents).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Todas as palavras do nome aparecem na descrição, inteiras e em qualquer ordem, sem contar acento nem as
    /// palavras de banco. Um nome só de palavras de banco ou de números tem de ser idêntico.
    /// </summary>
    public static bool SameName(ComparableText name, ComparableText description)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(description);
        if (description.Simplified.Length == 0) return false;

        return name.OwnWords.Count == 0
            ? name.Simplified == description.Simplified
            : name.OwnWords.All(description.Words.Contains);
    }

    /// <summary>
    /// Um texto já preparado para comparar. Preparar custa bem mais do que comparar: com muitas contas fixas e
    /// muitos lançamentos, cada texto é preparado uma vez só.
    /// </summary>
    public sealed class ComparableText
    {
        public ComparableText(string? text)
        {
            Simplified = string.IsNullOrWhiteSpace(text) ? "" : Simplify(text);
            Words = WordsOf(Simplified).ToHashSet(StringComparer.Ordinal);
            OwnWords = [.. Words.Where(word => word.Length >= MinWordLength && !BankWords.Contains(word))];
        }

        internal string Simplified { get; }

        internal HashSet<string> Words { get; }

        /// <summary>Sem as palavras de banco nem as letras soltas.</summary>
        internal IReadOnlyList<string> OwnWords { get; }
    }

    /// <summary>O maior é no máximo 25% maior que o menor. Em inteiros; os tetos cabem em <see cref="long"/>.</summary>
    public static bool CloseAmount(long expectedCents, long actualCents) =>
        Math.Max(expectedCents, actualCents) * 100 <= Math.Min(expectedCents, actualCents) * (100 + MaxVariationPercent);

    /// <summary>De 10 dias antes do vencimento até a véspera de começar o período do mês seguinte.</summary>
    public static bool NearDueDate(DateOnly dueDate, DateOnly date) =>
        date >= dueDate.AddDays(-LeadDays) && date < dueDate.AddMonths(1).AddDays(-LeadDays);

    private static IEnumerable<string> WordsOf(string simplified) => LetterRuns().Matches(simplified).Select(match => match.Value);

    private static string Simplify(string text) => WithoutAccents(BankDescription.Normalize(text));

    private static string WithoutAccents(string text)
    {
        string decomposed;
        try
        {
            decomposed = text.Normalize(NormalizationForm.FormD);
        }
        catch (ArgumentException)
        {
            // Emoji partido ao meio pelo corte em 100 letras (como em BankDescription): fica como veio.
            return text;
        }

        return string.Concat(decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
    }

    [GeneratedRegex(@"\p{L}+", RegexOptions.CultureInvariant)]
    private static partial Regex LetterRuns();
}
