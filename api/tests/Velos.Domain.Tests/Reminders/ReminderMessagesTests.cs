using System.Text.RegularExpressions;
using Velos.Domain.Indicators;
using Velos.Domain.Reminders;

namespace Velos.Domain.Tests.Reminders;

/// <summary>RN4–RN6 e CA-priv da spec 018; RN3, RN4 e CA3–CA4 da spec 020; RN1 e CA1 da spec 024; RN7 da spec 029.</summary>
public partial class ReminderMessagesTests
{
    private static readonly DateOnly Thursday = new(2026, 12, 10);

    private static readonly int[] EntryCounts = [0, 2];

    private static readonly DateOnly Monday = new(2026, 12, 14);

    private static readonly DateOnly FirstOfDecember = new(2026, 12, 1);

    [Fact]
    public void Nothing_logged_today_asks_to_log_and_opens_the_new_transaction_form()
    {
        var message = ReminderMessages.Daily(Thursday, entriesToday: 0);

        Assert.Equal("Lembrete do dia", message.Title);
        Assert.Equal("/transacoes/nova", message.Url);
        Assert.DoesNotMatch(AnyDigit(), message.Body);
    }

    /// <summary>
    /// No iPhone o sistema já mostra "from Velos" embaixo do título: o título diz qual aviso é, sem
    /// repetir o nome do app e sem valores.
    /// </summary>
    [Fact]
    public void Each_notice_has_its_own_title_without_the_app_name()
    {
        (string Expected, string Actual)[] titles =
        [
            ("Lembrete do dia", ReminderMessages.Daily(Thursday, 0).Title),
            ("Lembrete do dia", ReminderMessages.Daily(new DateOnly(2026, 12, 13), 0).Title),   // domingo
            ("Gastos do mês", ReminderMessages.Month(Thursday).Title),
            ("Alerta de gastos", ReminderMessages.Spending(Thursday).Title),
            ("Metas", ReminderMessages.Goal(GoalNotice.NearlyThere, Thursday).Title),
            ("Metas", ReminderMessages.Goal(GoalNotice.DeadlineSoon, Thursday).Title),
            ("Metas", ReminderMessages.Goal(GoalNotice.Stalled, Thursday).Title),
            ("Resumo da semana", ReminderMessages.WeekSummary(Monday).Title),
            ("Resumo do mês", ReminderMessages.MonthSummary(FirstOfDecember).Title),
            ("Limites de gasto", ReminderMessages.Limit(LimitNotice.Near, Thursday).Title),
            ("Limites de gasto", ReminderMessages.Limit(LimitNotice.Over, Thursday).Title),
            ("Mercado", ReminderMessages.Market([new Indicator(IndicatorKind.Selic, 13.75m, Thursday)])!.Title),
            ("Teste de notificação", ReminderMessages.Test().Title),
        ];

        Assert.All(titles, pair => Assert.Equal(pair.Expected, pair.Actual));
        Assert.All(titles, pair => Assert.DoesNotContain("Velos", pair.Actual, StringComparison.Ordinal));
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
            .Append(ReminderMessages.Test().Url)
            .Append(ReminderMessages.WeekSummary(Monday).Url)
            .Append(ReminderMessages.MonthSummary(FirstOfDecember).Url);

        Assert.All(urls, url => Assert.StartsWith("/", url, StringComparison.Ordinal));
        Assert.All(urls, url => Assert.False(url.StartsWith("//", StringComparison.Ordinal)));
    }

    [Fact]
    public void Negative_count_is_a_bug() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ReminderMessages.Daily(Thursday, -1));

    [Fact]
    public void Spending_alert_names_the_month_without_values_varies_by_day_and_opens_home()
    {
        var message = ReminderMessages.Spending(Thursday);

        Assert.Contains("dezembro", message.Body, StringComparison.Ordinal);
        Assert.Contains("média", message.Body, StringComparison.Ordinal);
        Assert.DoesNotMatch(AnyDigit(), message.Body);
        Assert.DoesNotContain("R$", message.Body, StringComparison.Ordinal);
        Assert.Equal("/painel", message.Url);
        Assert.Equal(message, ReminderMessages.Spending(Thursday));
        Assert.NotEqual(message.Body, ReminderMessages.Spending(Thursday.AddDays(1)).Body);
    }

    /// <summary>Spec 024, RN3 e RN1: cada tipo tem o seu texto, sem valor nem nome de meta, e abre Metas.</summary>
    [Theory]
    [InlineData(GoalNotice.NearlyThere, "quase lá")]
    [InlineData(GoalNotice.DeadlineSoon, "prazo")]
    [InlineData(GoalNotice.Stalled, "parada")]
    public void Goal_notice_has_its_own_text_without_values_varies_by_day_and_opens_goals(GoalNotice notice, string firstWords)
    {
        var message = ReminderMessages.Goal(notice, Thursday);
        var week = Enumerable.Range(0, 3).Select(offset => ReminderMessages.Goal(notice, Thursday.AddDays(offset)).Body).ToList();

        Assert.Contains(week, body => body.Contains(firstWords, StringComparison.Ordinal));
        Assert.Contains("meta", message.Body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotMatch(AnyDigit(), message.Body);
        Assert.DoesNotContain("R$", message.Body, StringComparison.Ordinal);
        Assert.Equal("/metas", message.Url);
        Assert.Equal(message, ReminderMessages.Goal(notice, Thursday));
        Assert.Equal(3, week.Distinct().Count());
    }

    [Fact]
    public void The_three_goal_notices_never_share_a_text()
    {
        var bodies = Enum.GetValues<GoalNotice>()
            .SelectMany(notice => Enumerable.Range(0, 3).Select(offset => ReminderMessages.Goal(notice, Thursday.AddDays(offset)).Body))
            .ToList();

        Assert.Equal(9, bodies.Distinct().Count());
        Assert.All(bodies, body => Assert.Contains(body, ReminderMessages.AllTemplates));
    }

    /// <summary>
    /// Spec 029, RN7: em qualquer dia, o texto diz se está perto ou se passou, sem valor nem categoria, e o
    /// toque abre Limites, onde se vê qual é.
    /// </summary>
    [Theory]
    [InlineData(LimitNotice.Near, "perto", "passou")]
    [InlineData(LimitNotice.Over, "passou", "perto")]
    public void Limit_notice_says_near_or_over_without_values_and_opens_limits(LimitNotice notice, string says, string neverSays)
    {
        var messages = Enumerable.Range(0, 3).Select(offset => ReminderMessages.Limit(notice, Thursday.AddDays(offset))).ToList();

        Assert.Equal(3, messages.Select(message => message.Body).Distinct().Count());
        Assert.All(messages, message =>
        {
            Assert.Contains(says, message.Body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(neverSays, message.Body, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("limite", message.Body, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("/limites", message.Url);
            // Os textos passam pelo teste de privacidade (No_text_ever_carries_money_or_digits).
            Assert.Contains(message.Body, ReminderMessages.AllTemplates);
        });
    }

    /// <summary>Spec 024, RN4 e RN1: na segunda, o resumo da semana anterior, sem valor; o toque abre a semana.</summary>
    [Fact]
    public void Week_summary_opens_the_week_before_without_values_and_varies_by_week()
    {
        var message = ReminderMessages.WeekSummary(Monday);
        var bodies = Enumerable.Range(0, 3).Select(week => ReminderMessages.WeekSummary(Monday.AddDays(7 * week)).Body).ToList();

        Assert.Equal("/resumo/semana?inicio=2026-12-07", message.Url);
        Assert.Equal("/resumo/semana?inicio=2026-12-28", ReminderMessages.WeekSummary(new DateOnly(2027, 1, 4)).Url);
        Assert.Contains("semana", message.Body, StringComparison.Ordinal);
        Assert.Equal(3, bodies.Distinct().Count());
        Assert.All(bodies, body => Assert.Contains(body, ReminderMessages.AllTemplates));
        Assert.Equal(message, ReminderMessages.WeekSummary(Monday));
    }

    [Fact]
    public void Week_summary_outside_a_monday_is_a_bug() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ReminderMessages.WeekSummary(Thursday));

    /// <summary>Spec 024, RN5 e RN1: no dia 1, o mês que fechou pelo nome, sem valor; o toque abre o Início dele.</summary>
    [Fact]
    public void Month_summary_names_the_closed_month_without_values_and_opens_its_home()
    {
        var message = ReminderMessages.MonthSummary(FirstOfDecember);
        var january = ReminderMessages.MonthSummary(new DateOnly(2027, 1, 1));
        var bodies = Enumerable.Range(1, 3).Select(month => ReminderMessages.MonthSummary(new DateOnly(2027, month, 1)).Body).ToList();

        Assert.Equal("/painel?mes=2026-11", message.Url);
        Assert.Contains("ovembro", message.Body, StringComparison.Ordinal);
        Assert.Equal("/painel?mes=2026-12", january.Url);
        Assert.Contains("ezembro", january.Body, StringComparison.Ordinal);
        Assert.Equal(3, bodies.Distinct().Count());
        Assert.All(bodies, body => Assert.DoesNotMatch(AnyDigit(), body));
        // O nome do mês no começo da frase vem com maiúscula, no meio com minúscula.
        Assert.All(bodies, body => Assert.Matches("^[A-ZÁÉÍÓÚÂÊÔÃÕÇ]", body));
        Assert.DoesNotContain(bodies, body => body.Contains(" Dezembro", StringComparison.Ordinal) || body.Contains(" Janeiro", StringComparison.Ordinal));
    }

    [Fact]
    public void Month_summary_outside_day_one_is_a_bug() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ReminderMessages.MonthSummary(Thursday));

    [Fact]
    public void Spending_alert_templates_are_checked_for_privacy_too() =>
        Assert.Contains(ReminderMessages.AllTemplates, t => t.Contains("média mensal", StringComparison.Ordinal));

    [Fact]
    public void Month_notice_names_the_month_without_values_and_opens_home()
    {
        var message = ReminderMessages.Month(Thursday);

        Assert.Contains("dezembro", message.Body, StringComparison.Ordinal);
        Assert.DoesNotMatch(AnyDigit(), message.Body);
        Assert.Equal("/painel", message.Url);
        Assert.Contains("março", ReminderMessages.Month(new DateOnly(2027, 3, 2)).Body, StringComparison.Ordinal);
    }

    [Fact]
    public void Market_notice_shows_public_numbers_with_comma_and_the_dollar_date()
    {
        Indicator[] indicators =
        [
            new(IndicatorKind.Selic, 13.75m, Thursday),
            new(IndicatorKind.Cdi, 13.65m, Thursday),
            new(IndicatorKind.Ipca12Months, 4.63m, new DateOnly(2026, 10, 1)),
            new(IndicatorKind.Dollar, 5.7344m, Thursday),
        ];

        var message = ReminderMessages.Market(indicators);

        Assert.NotNull(message);
        Assert.Equal("Bom dia! Dólar R$ 5,73 (10/12) · Selic 13,75% · IPCA 4,63% em 12 meses.", message.Body);
        Assert.Equal("/painel", message.Url);
    }

    [Fact]
    public void Market_notice_skips_what_is_missing_and_does_not_go_without_data()
    {
        var onlySelic = ReminderMessages.Market([new Indicator(IndicatorKind.Selic, 13.755m, Thursday)]);

        Assert.Equal("Bom dia! Selic 13,76%.", onlySelic?.Body);
        Assert.Null(ReminderMessages.Market([]));
        Assert.Null(ReminderMessages.Market([new Indicator(IndicatorKind.Cdi, 13.65m, Thursday)]));
    }

    [GeneratedRegex("[0-9]")]
    private static partial Regex AnyDigit();
}
