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
}
