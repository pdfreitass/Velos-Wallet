using Velos.Domain.Reminders;

namespace Velos.Domain.Tests.Reminders;

/// <summary>RN3 da spec 018. Os mesmos casos valem para a check da 0017 e para o Zod do front.</summary>
public class ReminderRulesTests
{
    [Theory]
    [InlineData(8, 0, true)]
    [InlineData(21, 0, true)]
    [InlineData(21, 30, true)]
    [InlineData(12, 30, true)]
    [InlineData(7, 30, false)]
    [InlineData(22, 0, false)]
    [InlineData(21, 15, false)]
    [InlineData(0, 0, false)]
    public void Time_is_between_8_and_21_30_in_half_hour_steps(int hour, int minute, bool valid) =>
        Assert.Equal(valid, ReminderRules.IsValidTime(new TimeOnly(hour, minute)));

    [Fact]
    public void Seconds_are_not_accepted() => Assert.False(ReminderRules.IsValidTime(new TimeOnly(21, 0, 1)));

    [Fact]
    public void The_options_are_every_valid_time_in_order()
    {
        var times = ReminderRules.AllowedTimes;

        Assert.Equal(28, times.Count);
        Assert.Equal(new TimeOnly(8, 0), times[0]);
        Assert.Equal(new TimeOnly(21, 30), times[^1]);
        Assert.All(times, time => Assert.True(ReminderRules.IsValidTime(time)));
        Assert.Contains(ReminderRules.DefaultTime, times);
    }

    [Fact]
    public void Quiet_hours_start_after_the_latest_option() =>
        Assert.True(ReminderRules.LatestTime < ReminderRules.QuietFrom);

    [Theory]
    [InlineData("2026-12-14 10:00", true)]   // segunda
    [InlineData("2026-12-18 11:59", true)]   // sexta
    [InlineData("2026-12-14 09:59", false)]
    [InlineData("2026-12-14 12:00", false)]
    [InlineData("2026-12-19 10:30", false)]  // sábado
    [InlineData("2026-12-20 10:30", false)]  // domingo
    public void Market_window_is_weekday_mornings(string local, bool expected) =>
        Assert.Equal(expected, ReminderRules.IsMarketWindow(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData("2026-12-14 15:00", true)]
    [InlineData("2026-12-19 17:59", true)]   // sábado também
    [InlineData("2026-12-14 14:59", false)]
    [InlineData("2026-12-14 18:00", false)]
    public void Afternoon_window_is_three_to_six_every_day(string local, bool expected) =>
        Assert.Equal(expected, ReminderRules.IsAfternoonWindow(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData("2026-12-14 12:00", true)]
    [InlineData("2026-12-20 13:59", true)]   // domingo também
    [InlineData("2026-12-14 11:59", false)]
    [InlineData("2026-12-14 14:00", false)]
    public void Lunch_window_is_noon_to_two_every_day(string local, bool expected) =>
        Assert.Equal(expected, ReminderRules.IsLunchWindow(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture)));

    /// <summary>Spec 029, RN6: a mesma janela da 0030.</summary>
    [Theory]
    [InlineData("2026-12-14 18:00", true)]
    [InlineData("2026-12-20 19:59", true)]   // domingo também
    [InlineData("2026-12-14 17:59", false)]
    [InlineData("2026-12-14 20:00", false)]
    public void Evening_window_is_six_to_eight_every_day(string local, bool expected) =>
        Assert.Equal(expected, ReminderRules.IsEveningWindow(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData("2026-12-14 08:00", true)]    // segunda
    [InlineData("2026-12-14 09:59", true)]
    [InlineData("2026-12-14 07:59", false)]
    [InlineData("2026-12-14 10:00", false)]
    [InlineData("2026-12-15 08:30", false)]   // terça
    public void Week_summary_time_is_monday_from_eight_to_ten(string local, bool expected) =>
        Assert.Equal(expected, ReminderRules.IsWeekSummaryTime(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData("2026-12-01 08:00", true)]
    [InlineData("2027-02-01 09:59", true)]
    [InlineData("2026-12-01 07:59", false)]
    [InlineData("2026-12-01 10:00", false)]
    [InlineData("2026-12-02 08:30", false)]
    public void Month_summary_time_is_day_one_from_eight_to_ten(string local, bool expected) =>
        Assert.Equal(expected, ReminderRules.IsMonthSummaryTime(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture)));
}
