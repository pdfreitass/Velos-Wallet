using System.Text.RegularExpressions;
using Velos.Domain.Reminders;

namespace Velos.Domain.Tests.Reminders;

/// <summary>RN4–RN6 e CA-priv da spec 018.</summary>
public partial class ReminderMessagesTests
{
    private static readonly DateOnly Thursday = new(2026, 12, 10);

    private static readonly int[] EntryCounts = [0, 2];

    [Fact]
    public void Nothing_logged_today_asks_to_log_and_opens_the_new_transaction_form()
    {
        var message = ReminderMessages.Daily(Thursday, entriesToday: 0);

        Assert.Equal("Velos Wallet", message.Title);
        Assert.Equal("/transacoes/nova", message.Url);
        Assert.DoesNotMatch(AnyDigit(), message.Body);
    }

    [Theory]
    [InlineData(1, "1 lançamento")]
    [InlineData(3, "3 lançamentos")]
    [InlineData(12, "12 lançamentos")]
    public void Some_entries_today_are_counted_in_the_text(int entries, string expected)
    {
        var message = ReminderMessages.Daily(Thursday, entries);

        Assert.Contains(expected, message.Body, StringComparison.Ordinal);
        Assert.Equal("/transacoes/nova", message.Url);
    }

    [Fact]
    public void One_entry_is_singular()
    {
        var body = ReminderMessages.Daily(Thursday, 1).Body;

        Assert.DoesNotContain("1 lançamentos", body, StringComparison.Ordinal);
    }

    [Fact]
    public void Sunday_invites_to_review_the_week_and_opens_the_transactions()
    {
        var sunday = new DateOnly(2026, 12, 13);

        var message = ReminderMessages.Daily(sunday, entriesToday: 5);

        Assert.Equal(DayOfWeek.Sunday, sunday.DayOfWeek);
        Assert.Equal("/transacoes", message.Url);
        Assert.Contains("semana", message.Body, StringComparison.Ordinal);
    }

    [Fact]
    public void The_text_varies_across_days_but_is_the_same_for_the_same_day()
    {
        var week = Enumerable.Range(0, 6).Select(offset => ReminderMessages.Daily(Thursday.AddDays(offset), 0).Body).ToList();

        Assert.True(week.Distinct().Count() > 1);
        Assert.Equal(ReminderMessages.Daily(Thursday, 0), ReminderMessages.Daily(Thursday, 0));
    }

    [Fact]
    public void No_text_ever_carries_money_or_digits()
    {
        foreach (var template in ReminderMessages.AllTemplates)
        {
            Assert.DoesNotContain("R$", template, StringComparison.Ordinal);
            // {0} é o lugar do número de lançamentos (RN4): o único número permitido.
            Assert.DoesNotMatch(AnyDigit(), template.Replace("{0}", string.Empty, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Every_destination_is_a_path_of_the_app()
    {
        var urls = Enumerable.Range(0, 7)
            .SelectMany(offset => EntryCounts.Select(entries => ReminderMessages.Daily(Thursday.AddDays(offset), entries).Url))
            .Append(ReminderMessages.Test().Url);

        Assert.All(urls, url => Assert.StartsWith("/", url, StringComparison.Ordinal));
        Assert.All(urls, url => Assert.False(url.StartsWith("//", StringComparison.Ordinal)));
    }

    [Fact]
    public void Negative_count_is_a_bug() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ReminderMessages.Daily(Thursday, -1));

    [GeneratedRegex("[0-9]")]
    private static partial Regex AnyDigit();
}
