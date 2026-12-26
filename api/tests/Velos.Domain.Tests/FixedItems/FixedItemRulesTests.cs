using System.Globalization;
using Velos.Domain.FixedItems;

namespace Velos.Domain.Tests.FixedItems;

/// <summary>Spec 030: vencimento (RN2), começo (RN3), situação (RN4) e o lançamento parecido (RN6).</summary>
public class FixedItemRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 10);

    private static DateOnly Day(string text) => DateOnly.Parse(text, CultureInfo.InvariantCulture);

    [Theory]
    [InlineData(2027, 1, 31, 31)]
    [InlineData(2027, 2, 31, 28)]
    [InlineData(2028, 2, 30, 29)]
    [InlineData(2027, 3, 31, 31)]
    [InlineData(2027, 4, 31, 30)]
    [InlineData(2027, 4, 5, 5)]
    public void Ca7_a_long_day_becomes_the_last_day_of_a_short_month(int year, int month, int dueDay, int expected) =>
        Assert.Equal(new DateOnly(year, month, expected), FixedItemRules.DueDate(new DateOnly(year, month, 1), dueDay));

    [Theory]
    [InlineData(9, "2027-01-01")]
    [InlineData(10, "2026-12-01")]
    [InlineData(31, "2026-12-01")]
    public void Rn3_it_starts_this_month_unless_the_day_has_passed(int dueDay, string expected) =>
        Assert.Equal(Day(expected), FixedItemRules.DefaultStart(Today, dueDay));

    /// <summary>No dia 28/02, a do dia 31 vence hoje: ainda vale este mês.</summary>
    [Fact]
    public void Rn3_the_start_uses_the_shortened_day() =>
        Assert.Equal(new DateOnly(2027, 2, 1), FixedItemRules.DefaultStart(new DateOnly(2027, 2, 28), 31));

    [Theory]
    [InlineData("2026-12-11", false, false, FixedItemStatus.Upcoming)]
    [InlineData("2026-12-10", false, false, FixedItemStatus.Today)]
    [InlineData("2026-12-09", false, false, FixedItemStatus.Late)]
    [InlineData("2026-12-09", true, false, FixedItemStatus.Done)]
    [InlineData("2026-12-09", false, true, FixedItemStatus.Skipped)]
    public void Rn4_the_status_of_the_month(string due, bool done, bool skipped, FixedItemStatus expected) =>
        Assert.Equal(expected, FixedItemRules.StatusOf(Day(due), Today, done, skipped));

    [Theory]
    [InlineData("2026-12-05", "2026-12-05")]
    [InlineData("2026-12-20", "2026-12-10")]
    public void Rn5_the_suggested_date_is_never_in_the_future(string due, string expected) =>
        Assert.Equal(Day(expected), FixedItemRules.SuggestedDate(Day(due), Today));

    /// <summary>
    /// Só se sugere o que caiu perto do vencimento: o pagamento de dezembro da conta do dia 28 não pode ser
    /// oferecido para janeiro, nem o de janeiro para a de dezembro que ficou em aberto.
    /// </summary>
    [Theory]
    [InlineData("2027-01-28", "2027-01-17", false)]
    [InlineData("2027-01-28", "2027-01-18", true)]
    [InlineData("2027-01-01", "2026-12-28", true)]
    [InlineData("2026-12-10", "2026-12-30", true)]
    [InlineData("2026-12-10", "2026-12-31", false)]
    public void Rn6_only_a_date_near_the_due_date_is_suggested(string due, string date, bool near) =>
        Assert.Equal(near, FixedItemMatch.NearDueDate(Day(due), Day(date)));

    [Theory]
    [InlineData("Academia", "PIX ENVIADO 03/12 14:22 ACADEMIA CORPO LTDA")]
    [InlineData("Salário", "RECEBIMENTO SALARIO EMPRESA")]
    [InlineData("Aluguel do apartamento", "Apartamento - aluguel de dezembro")]
    [InlineData("Conta de luz", "Luz")]
    [InlineData("99", "99")]
    public void Rn6_a_name_is_found_in_the_bank_text(string name, string description) =>
        Assert.True(FixedItemMatch.SameName(new(name), new(description)));

    [Theory]
    [InlineData("Academia", "Mercado do bairro")]
    [InlineData("Academia", null)]
    [InlineData("Luz", "Luzia Modas")]
    [InlineData("Aluguel do apartamento", "Aluguel de carro")]
    [InlineData("Conta", "Pagamento de conta")]
    public void Rn6_a_different_name_is_not(string name, string? description) =>
        Assert.False(FixedItemMatch.SameName(new(name), new(description)));

    [Theory]
    [InlineData(10_000, 12_500, true)]
    [InlineData(12_500, 10_000, true)]
    [InlineData(10_000, 12_501, false)]
    [InlineData(12_501, 10_000, false)]
    [InlineData(99_999_999_999, 99_999_999_999, true)]
    public void Rn6_a_close_value_varies_up_to_25_percent(long expected, long actual, bool close) =>
        Assert.Equal(close, FixedItemMatch.CloseAmount(expected, actual));
}
