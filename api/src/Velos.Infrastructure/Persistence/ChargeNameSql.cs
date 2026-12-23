namespace Velos.Infrastructure.Persistence;

/// <summary>
/// Spec 027, RN8: o que sai da descrição só para comparar (expressões regulares do Postgres, sobre o texto já
/// em minúsculas). Fixas de propósito: uma expressão montada por linha é recompilada a cada uma (L78).
/// </summary>
internal static class ChargeNameSql
{
    /// <summary>Data com ano, hora e código de 6 dígitos ou mais: nunca são parcela.</summary>
    public const string Noise =
        @"(?<![0-9/])\d{2}/\d{2}/(?:\d{4}|\d{2})(?![0-9/])" // 03/10/2026, 03/10/26
        + @"|(?<![0-9:])(?:[01]?\d|2[0-3])[:h][0-5]\d(?::[0-5]\d)?(?![0-9:])" // 14:22, 14h22:05
        + @"|(?<![a-z0-9])[a-z]?\d{6,}[a-z0-9]*|\d{6,}";

    /// <summary>"dd/mm" solto: pode ser a data ou a parcela.</summary>
    public const string DayMonth = @"(?<![0-9/])\d{2}/\d{2}(?![0-9/])";

    /// <summary>O que separa uma palavra da outra: tudo o que não é letra.</summary>
    public const string NotLetters = "[^a-zà-ÿ]+";
}
