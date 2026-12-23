using Velos.Domain.Categories;

namespace Velos.Domain.Tests.Categories;

/// <summary>RN3 da spec 029: as bordas de 80% e de 100%, em centavos inteiros (CA1, CA2).</summary>
public class LimitRulesTests
{
    [Theory]
    [InlineData(0, 50_000, LimitStatus.Within)]
    [InlineData(32_000, 50_000, LimitStatus.Within)]
    [InlineData(39_999, 50_000, LimitStatus.Within)]
    [InlineData(40_000, 50_000, LimitStatus.Near)]
    [InlineData(50_000, 50_000, LimitStatus.Near)]
    [InlineData(50_001, 50_000, LimitStatus.Over)]
    [InlineData(1, 1, LimitStatus.Near)]
    [InlineData(2, 1, LimitStatus.Over)]
    public void The_status_changes_exactly_at_eighty_and_one_hundred_percent(long spent, long limit, LimitStatus expected) =>
        Assert.Equal(expected, LimitRules.StatusOf(spent, limit));

    [Fact]
    public void Huge_sums_do_not_overflow()
    {
        Assert.Equal(LimitStatus.Over, LimitRules.StatusOf(long.MaxValue, LimitRules.MaxLimitCents));
        Assert.Equal(LimitStatus.Near, LimitRules.StatusOf(long.MaxValue, long.MaxValue));
    }

    [Theory]
    [InlineData(-1, 100)]
    [InlineData(0, 0)]
    [InlineData(0, -5)]
    public void Impossible_amounts_are_refused(long spent, long limit) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => LimitRules.StatusOf(spent, limit));
}
