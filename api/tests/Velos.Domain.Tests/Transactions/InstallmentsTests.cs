using Velos.Domain.Transactions;

namespace Velos.Domain.Tests.Transactions;

/// <summary>RN5 e RN6 da spec 016. Os mesmos casos valem para o <c>splitInstallments</c> do front.</summary>
public class InstallmentsTests
{
    [Fact]
    public void Ca1_650_in_2x_is_two_parcels_of_325()
    {
        Assert.Equal([32_500L, 32_500L], Installments.Split(65_000, 2));
    }

    [Fact]
    public void Ca2_leftover_cents_go_to_the_first_parcel()
    {
        Assert.Equal([3_334L, 3_333L, 3_333L], Installments.Split(10_000, 3));
    }

    [Theory]
    [InlineData(65_000, 2)]
    [InlineData(10_000, 3)]
    [InlineData(1_527_41, 24)]
    [InlineData(2, 2)]
    [InlineData(99_999_999_999, 24)]
    [InlineData(100, 7)]
    public void Parcels_always_add_up_to_the_total(long total, int count)
    {
        var parcels = Installments.Split(total, count);

        Assert.Equal(count, parcels.Count);
        Assert.Equal(total, parcels.Sum());
        Assert.All(parcels, parcel => Assert.True(parcel > 0));
    }

    [Fact]
    public void Ca3_dates_keep_the_purchase_day_and_clamp_to_the_end_of_the_month()
    {
        Assert.Equal(
            [new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 31)],
            Installments.Dates(new DateOnly(2027, 1, 31), 3));

        Assert.Equal(new DateOnly(2028, 2, 29), Installments.Dates(new DateOnly(2028, 1, 31), 2)[1]);   // bissexto
    }

    [Fact]
    public void Ca1_dates_are_one_month_apart_from_the_purchase()
    {
        Assert.Equal([new DateOnly(2026, 12, 10), new DateOnly(2027, 1, 10)], Installments.Dates(new DateOnly(2026, 12, 10), 2));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(24, true)]
    [InlineData(1, false)]
    [InlineData(25, false)]
    [InlineData(0, false)]
    public void Count_goes_from_2_to_24(int count, bool valid) =>
        Assert.Equal(valid, Installments.IsValidCount(count));

    [Fact]
    public void A_total_smaller_than_the_count_cannot_be_split()
    {
        // 1 centavo em 2x daria uma parcela de zero, que o banco recusa (amount_cents > 0).
        Assert.False(Installments.CanSplit(1, 2));
        Assert.True(Installments.CanSplit(2, 2));
    }
}
