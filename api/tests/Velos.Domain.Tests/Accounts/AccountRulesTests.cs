using Velos.Domain.Accounts;

namespace Velos.Domain.Tests.Accounts;

/// <summary>RN2 e RN3 da spec 002. Os mesmos casos valem para as checks da 0009 e para o Zod do front.</summary>
public class AccountRulesTests
{
    [Theory]
    [InlineData("Nubank")]
    [InlineData("  Nubank  ")]          // as pontas não contam
    [InlineData("a")]
    public void Valid_names_are_accepted(string name) =>
        Assert.True(AccountRules.IsValidName(name));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_names_are_refused(string? name) =>
        Assert.False(AccountRules.IsValidName(name));

    [Fact]
    public void Name_limit_is_40_characters_after_trimming()
    {
        Assert.True(AccountRules.IsValidName(new string('a', 40)));
        Assert.True(AccountRules.IsValidName($"  {new string('a', 40)}  "));
        Assert.False(AccountRules.IsValidName(new string('a', 41)));
    }

    [Theory]
    [InlineData(AccountType.Checking, 123_456, true)]
    [InlineData(AccountType.Checking, 0, true)]
    [InlineData(AccountType.Checking, -35_000, true)]       // cheque especial (P1)
    [InlineData(AccountType.Savings, 0, true)]
    [InlineData(AccountType.Savings, 1, true)]
    [InlineData(AccountType.Savings, -1, false)]
    [InlineData(AccountType.Cash, 1, true)]
    [InlineData(AccountType.Cash, -1, false)]
    [InlineData(AccountType.CreditCard, -64_090, true)]     // dívida
    [InlineData(AccountType.CreditCard, 0, true)]           // cartão sem dívida
    [InlineData(AccountType.CreditCard, 1, false)]
    public void Initial_balance_sign_depends_on_the_type(AccountType type, long cents, bool expected) =>
        Assert.Equal(expected, AccountRules.IsValidInitialBalance(type, cents));

    [Theory]
    [InlineData(AccountType.Checking)]
    [InlineData(AccountType.Savings)]
    [InlineData(AccountType.Cash)]
    public void Positive_balance_limit_is_999_999_999_99(AccountType type)
    {
        Assert.True(AccountRules.IsValidInitialBalance(type, 99_999_999_999));
        Assert.False(AccountRules.IsValidInitialBalance(type, 100_000_000_000));
    }

    [Theory]
    [InlineData(AccountType.Checking)]
    [InlineData(AccountType.CreditCard)]
    public void Negative_balance_limit_is_999_999_999_99(AccountType type)
    {
        Assert.True(AccountRules.IsValidInitialBalance(type, -99_999_999_999));
        Assert.False(AccountRules.IsValidInitialBalance(type, -100_000_000_000));
    }

    [Fact]
    public void Extreme_values_do_not_overflow()
    {
        Assert.False(AccountRules.IsValidInitialBalance(AccountType.Checking, long.MinValue));
        Assert.False(AccountRules.IsValidInitialBalance(AccountType.Checking, long.MaxValue));
    }

    [Fact]
    public void Unknown_type_is_refused() =>
        Assert.False(AccountRules.IsValidInitialBalance((AccountType)99, 0));

    // Spec 016, RN1: dados do cartão. Os mesmos limites das checks da 0015.

    [Theory]
    [InlineData(null, true)]
    [InlineData(1L, true)]
    [InlineData(250_000L, true)]
    [InlineData(99_999_999_999L, true)]
    [InlineData(0L, false)]
    [InlineData(-1L, false)]
    [InlineData(100_000_000_000L, false)]
    public void Credit_limit_is_optional_and_positive(long? cents, bool valid) =>
        Assert.Equal(valid, AccountRules.IsValidCreditLimit(cents));

    [Theory]
    [InlineData(null, null, true)]
    [InlineData(27, 7, true)]
    [InlineData(31, 31, true)]
    [InlineData(1, 1, true)]
    [InlineData(27, null, false)]
    [InlineData(null, 7, false)]
    [InlineData(0, 7, false)]
    [InlineData(27, 32, false)]
    public void Closing_and_due_days_go_together_from_1_to_31(int? closingDay, int? dueDay, bool valid) =>
        Assert.Equal(valid, AccountRules.IsValidCardDays(closingDay, dueDay, closingDaysBeforeDue: null));

    [Theory]
    [InlineData(null, 11, 7, true)]
    [InlineData(null, 1, 31, true)]
    [InlineData(null, 25, 1, true)]
    [InlineData(null, 0, 7, false)]
    [InlineData(null, 26, 7, false)]
    [InlineData(null, 11, null, false)]
    [InlineData(27, 11, 7, false)]
    public void Spec_026_days_before_due_go_from_1_to_25_and_never_with_a_closing_day(
        int? closingDay, int? daysBeforeDue, int? dueDay, bool valid) =>
        Assert.Equal(valid, AccountRules.IsValidCardDays(closingDay, dueDay, daysBeforeDue));

    [Theory]
    [InlineData(AccountType.CreditCard, 250_000L, 27, 7, true)]
    [InlineData(AccountType.Checking, null, null, null, true)]
    [InlineData(AccountType.Checking, 250_000L, null, null, false)]
    [InlineData(AccountType.Savings, null, 27, 7, false)]
    public void Card_fields_only_exist_on_credit_cards(AccountType type, long? limit, int? closingDay, int? dueDay, bool valid) =>
        Assert.Equal(valid, AccountRules.CardFieldsFitType(type, limit, closingDay, dueDay, closingDaysBeforeDue: null));

    [Fact]
    public void Spec_026_days_before_due_only_exist_on_credit_cards()
    {
        Assert.True(AccountRules.CardFieldsFitType(AccountType.CreditCard, null, null, 7, closingDaysBeforeDue: 11));
        Assert.False(AccountRules.CardFieldsFitType(AccountType.Checking, null, null, null, closingDaysBeforeDue: 11));
    }
}
