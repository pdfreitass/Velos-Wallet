using Velos.Domain.Subscriptions;

namespace Velos.Domain.Tests.Subscriptions;

/// <summary>Spec 027: a janela dos 6 meses (RN1), o "ainda cobrada" (RN2) e a próxima cobrança (RN4).</summary>
public class RecurringExpenseRulesTests
{
    [Theory]
    [InlineData("2026-12-12", "2026-07-01")]
    [InlineData("2027-03-05", "2026-10-01")]
    [InlineData("2027-01-31", "2026-08-01")]
    public void Rn1_the_window_is_the_current_month_and_the_five_before(string today, string start) =>
        Assert.Equal(Day(start), RecurringExpenseRules.WindowStart(Day(today)));

    [Theory]
    [InlineData("2027-01-10", "2026-12-01")]
    [InlineData("2026-12-31", "2026-11-01")]
    public void Rn2_still_charged_means_this_month_or_the_previous_one(string today, string since) =>
        Assert.Equal(Day(since), RecurringExpenseRules.ActiveSince(Day(today)));

    [Theory]
    [InlineData("2026-12-15", "2027-01-15")]
    [InlineData("2027-01-31", "2027-02-28")]
    [InlineData("2028-01-31", "2028-02-29")]
    public void Rn4_the_next_charge_is_one_month_after_the_last(string last, string next) =>
        Assert.Equal(Day(next), RecurringExpenseRules.NextCharge(Day(last)));

    [Fact]
    public void The_limits_are_the_ones_in_the_spec()
    {
        Assert.Equal(
            (6, 3, 25, 50),
            (RecurringExpenseRules.WindowMonths, RecurringExpenseRules.MinMonths,
             RecurringExpenseRules.MaxVariationPercent, RecurringExpenseRules.MaxItems));
    }

    private static DateOnly Day(string text) =>
        DateOnly.ParseExact(text, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
