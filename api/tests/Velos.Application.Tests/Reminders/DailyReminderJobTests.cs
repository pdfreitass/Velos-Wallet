using Velos.Domain.Reminders;
using Velos.Domain.Indicators;
using Velos.Application.Reminders;
using Velos.Application.Tests.Accounts;

namespace Velos.Application.Tests.Reminders;

/// <summary>Um ciclo do agendador: RN1, RN5, RN6, RN8 e CA8 da spec 018.</summary>
public class DailyReminderJobTests
{
    // 10/12/2026 (quinta) às 21h em São Paulo.
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Thursday = new(2026, 12, 10);
    private static readonly Guid Me = FakeUserContext.DefaultUserId;
    private static readonly Guid Other = Guid.Parse("99999999-9999-9999-9999-999999999999");

    private readonly FakeReminderJobStore _store = new();
    private readonly FakePushSender _sender = new();
    private readonly FakeIndicatorsProvider _indicators = new();

    private DailyReminderJob Job => JobAt(Now);

    private DailyReminderJob JobAt(DateTimeOffset now) => new(_store, _sender, _indicators, new FixedTimeProvider(now));

    [Fact]
    public async Task Each_due_person_gets_the_text_of_their_day_on_every_device()
    {
        _store.Due.Add(new DueReminder(Me, Thursday, EntriesToday: 0));
        _store.Due.Add(new DueReminder(Other, Thursday, EntriesToday: 3));
        _store.Targets.Add(PushSamples.Target(Me));
        _store.Targets.Add(PushSamples.Target(Me, PushSamples.ChromeEndpoint));
        _store.Targets.Add(PushSamples.Target(Other, "https://web.push.apple.com/outro"));

        var summary = await Job.RunOnceAsync(default);

        Assert.Equal(new ReminderRunSummary(Users: 2, Delivered: 3, Gone: 0, Failed: 0), summary);
        Assert.Equal(Now, _store.ClaimedAt);
        var otherText = Assert.Single(_sender.Sent, sent => sent.Target.UserId == Other).Message.Body;
        Assert.Contains("3 lançamentos", otherText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nobody_due_sends_nothing()
    {
        var summary = await Job.RunOnceAsync(default);

        Assert.Equal(ReminderRunSummary.Empty, summary);
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task An_expired_device_is_forgotten_and_a_failure_does_not_stop_the_others()
    {
        _store.Due.Add(new DueReminder(Me, Thursday, 1));
        _store.Targets.Add(PushSamples.Target(Me));
        _store.Targets.Add(PushSamples.Target(Me, PushSamples.ChromeEndpoint));
        _store.Targets.Add(PushSamples.Target(Me, "https://web.push.apple.com/terceiro"));
        _sender.Outcomes[PushSamples.AppleEndpoint] = PushOutcome.Gone;
        _sender.Outcomes[PushSamples.ChromeEndpoint] = PushOutcome.Failed;

        var summary = await Job.RunOnceAsync(default);

        Assert.Equal(new ReminderRunSummary(1, Delivered: 1, Gone: 1, Failed: 1), summary);
        Assert.Equal([PushSamples.AppleEndpoint], _store.Forgotten);
    }

    [Fact]
    public async Task An_unexpected_error_on_one_device_does_not_leave_the_others_without_the_reminder()
    {
        // Revisão da spec 018: quem foi marcado já não volta hoje, então o ciclo não pode parar a meio.
        _store.Due.Add(new DueReminder(Me, Thursday, 0));
        _store.Due.Add(new DueReminder(Other, Thursday, 0));
        _store.Targets.Add(PushSamples.Target(Me));
        _store.Targets.Add(PushSamples.Target(Other, PushSamples.ChromeEndpoint));
        _sender.Throws.Add(PushSamples.AppleEndpoint);

        var error = await Assert.ThrowsAsync<AggregateException>(() => Job.RunOnceAsync(default));

        Assert.Equal(2, _sender.Sent.Count);
        Assert.Single(error.InnerExceptions);
        Assert.Contains("1 entregues", error.Message, StringComparison.Ordinal);
    }

    // Spec 020. 14/12/2026 é segunda; 10:30 em São Paulo = 13:30 UTC.
    private static readonly DateTimeOffset MondayMorning = new(2026, 12, 14, 13, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly Monday = new(2026, 12, 14);

    [Fact]
    public async Task Weekday_morning_sends_the_market_notice_with_the_indicators()
    {
        _indicators.Items.Add(new Indicator(IndicatorKind.Selic, 13.75m, Monday));
        _store.MarketDue.Add(new DueReminder(Me, Monday, 0));
        _store.Targets.Add(PushSamples.Target(Me));

        var summary = await JobAt(MondayMorning).RunOnceAsync(default);

        Assert.Equal(new ReminderRunSummary(1, Delivered: 1, Gone: 0, Failed: 0), summary);
        var (_, message) = Assert.Single(_sender.Sent);
        Assert.Equal("Bom dia! Selic 13,75%.", message.Body);
        Assert.Equal([ReminderKind.Market, ReminderKind.Month, ReminderKind.Day], _store.ClaimedKinds);   // fora da tarde: sem alerta
    }

    [Fact]
    public async Task Without_indicators_nobody_is_marked_for_the_market_notice()
    {
        _store.MarketDue.Add(new DueReminder(Me, Monday, 0));
        _store.Targets.Add(PushSamples.Target(Me));

        await JobAt(MondayMorning).RunOnceAsync(default);

        Assert.DoesNotContain(ReminderKind.Market, _store.ClaimedKinds);   // RN3
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task Outside_the_market_window_the_central_bank_is_not_asked()
    {
        await Job.RunOnceAsync(default);   // quinta às 21h

        Assert.Equal(0, _indicators.Calls);
        // Spec 024: fora das 15h–18h o alerta de gasto nem vai ao banco (a soma é a parte cara).
        Assert.Equal([ReminderKind.Month, ReminderKind.Day], _store.ClaimedKinds);
    }

    [Fact]
    public async Task A_failing_notice_does_not_stop_the_next_ones()
    {
        var mondayNight = new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero);   // segunda 21h em SP
        _store.FailingClaims.Add(ReminderKind.Month);
        _store.Due.Add(new DueReminder(Me, Monday, 0));
        _store.Targets.Add(PushSamples.Target(Me));

        var error = await Assert.ThrowsAsync<AggregateException>(() => JobAt(mondayNight).RunOnceAsync(default));

        Assert.Single(error.InnerExceptions);
        Assert.Single(_sender.Sent);   // o "lançar o dia" saiu
    }

    /// <summary>
    /// Spec 024, RN2: o alerta é tentado antes do aviso das 15h. Quem o recebe já sai marcado no banco
    /// para o das 15h (0026), então o mesmo ciclo não o manda duas vezes.
    /// </summary>
    [Fact]
    public async Task Spending_alert_goes_before_the_three_pm_notice_with_its_own_text()
    {
        var mondayAfternoon = new DateTimeOffset(2026, 12, 14, 18, 0, 0, TimeSpan.Zero);   // 15h em SP
        _store.SpendingDue.Add(new DueReminder(Me, Monday, 0));
        _store.Targets.Add(PushSamples.Target(Me));

        var summary = await JobAt(mondayAfternoon).RunOnceAsync(default);

        Assert.Equal(new ReminderRunSummary(1, Delivered: 1, Gone: 0, Failed: 0), summary);
        Assert.Equal([ReminderKind.Spending, ReminderKind.Month, ReminderKind.Day], _store.ClaimedKinds);
        var (_, message) = Assert.Single(_sender.Sent);
        Assert.Equal(ReminderMessages.Spending(Monday), message);
    }

    /// <summary>Spec 024, RN3: ao meio-dia, o aviso de meta com o texto do tipo que o banco escolheu.</summary>
    [Fact]
    public async Task Goal_notice_goes_at_lunch_with_the_text_of_its_kind()
    {
        var mondayNoon = new DateTimeOffset(2026, 12, 14, 15, 0, 0, TimeSpan.Zero);   // 12h em SP
        _store.GoalDue.Add(new DueReminder(Me, Monday, 0, GoalNotice.DeadlineSoon));
        _store.Targets.Add(PushSamples.Target(Me));

        var summary = await JobAt(mondayNoon).RunOnceAsync(default);

        Assert.Equal(new ReminderRunSummary(1, Delivered: 1, Gone: 0, Failed: 0), summary);
        Assert.Equal([ReminderKind.Month, ReminderKind.Goal, ReminderKind.Day], _store.ClaimedKinds);
        var (_, message) = Assert.Single(_sender.Sent);
        Assert.Equal(ReminderMessages.Goal(GoalNotice.DeadlineSoon, Monday), message);
    }

    [Fact]
    public async Task Outside_lunch_the_goal_claim_is_not_run()
    {
        var mondayAfternoon = new DateTimeOffset(2026, 12, 14, 18, 0, 0, TimeSpan.Zero);   // 15h em SP

        await JobAt(mondayAfternoon).RunOnceAsync(default);

        Assert.DoesNotContain(ReminderKind.Goal, _store.ClaimedKinds);
    }

    /// <summary>Spec 024, RN4: na segunda às 8h, o resumo da semana anterior; o toque abre essa semana.</summary>
    [Fact]
    public async Task Week_summary_goes_on_monday_morning_and_opens_the_week_before()
    {
        var mondayEight = new DateTimeOffset(2026, 12, 14, 11, 0, 0, TimeSpan.Zero);   // 08h em SP
        _store.WeekSummaryDue.Add(new DueReminder(Me, Monday, 0));
        _store.Targets.Add(PushSamples.Target(Me));

        var summary = await JobAt(mondayEight).RunOnceAsync(default);

        Assert.Equal(new ReminderRunSummary(1, Delivered: 1, Gone: 0, Failed: 0), summary);
        Assert.Equal([ReminderKind.Month, ReminderKind.WeekSummary, ReminderKind.Day], _store.ClaimedKinds);
        var (_, message) = Assert.Single(_sender.Sent);
        Assert.Equal(ReminderMessages.WeekSummary(Monday), message);
        Assert.Equal("/resumo/semana?inicio=2026-12-07", message.Url);
    }

    /// <summary>Decisão 4 do plano: na segunda que cai no dia 1, os dois resumos; o do mês abre o mês que fechou.</summary>
    [Fact]
    public async Task On_a_monday_that_is_day_one_both_summaries_go()
    {
        var firstMonday = new DateOnly(2027, 2, 1);
        var eightThirty = new DateTimeOffset(2027, 2, 1, 11, 30, 0, TimeSpan.Zero);   // 08h30 em SP
        _store.WeekSummaryDue.Add(new DueReminder(Me, firstMonday, 0));
        _store.MonthSummaryDue.Add(new DueReminder(Me, firstMonday, 0));
        _store.Targets.Add(PushSamples.Target(Me));

        await JobAt(eightThirty).RunOnceAsync(default);

        Assert.Equal(
            [ReminderKind.Month, ReminderKind.WeekSummary, ReminderKind.MonthSummary, ReminderKind.Day], _store.ClaimedKinds);
        Assert.Equal(["/resumo/semana?inicio=2027-01-25", "/painel?mes=2027-01"], _sender.Sent.Select(sent => sent.Message.Url));
    }

    /// <summary>Fora da segunda e do dia 1 das 8h às 10h, os claims dos resumos nem são chamados.</summary>
    [Theory]
    [InlineData("2026-12-14T13:00:00Z")]   // segunda 10h
    [InlineData("2026-12-15T11:00:00Z")]   // terça 8h
    [InlineData("2026-12-02T11:00:00Z")]   // dia 2, 8h
    public async Task Outside_their_mornings_the_summary_claims_are_not_run(string utc)
    {
        await JobAt(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture)).RunOnceAsync(default);

        Assert.DoesNotContain(ReminderKind.WeekSummary, _store.ClaimedKinds);
        Assert.DoesNotContain(ReminderKind.MonthSummary, _store.ClaimedKinds);
    }

    [Fact]
    public async Task A_failing_week_summary_does_not_stop_the_month_summary()
    {
        var firstMonday = new DateOnly(2027, 2, 1);
        _store.FailingClaims.Add(ReminderKind.WeekSummary);
        _store.MonthSummaryDue.Add(new DueReminder(Me, firstMonday, 0));
        _store.Targets.Add(PushSamples.Target(Me));

        var error = await Assert.ThrowsAsync<AggregateException>(
            () => JobAt(new DateTimeOffset(2027, 2, 1, 11, 0, 0, TimeSpan.Zero)).RunOnceAsync(default));

        Assert.Single(error.InnerExceptions);
        var (_, message) = Assert.Single(_sender.Sent);
        Assert.Equal(ReminderMessages.MonthSummary(firstMonday), message);
    }

    /// <summary>Um aviso de meta sem o tipo é um erro, nunca um texto trocado; o "lançar o dia" sai.</summary>
    [Fact]
    public async Task A_goal_due_without_its_kind_fails_alone_and_sends_nothing_wrong()
    {
        var mondayNoon = new DateTimeOffset(2026, 12, 14, 15, 0, 0, TimeSpan.Zero);
        _store.GoalDue.Add(new DueReminder(Me, Monday, 0));
        _store.Due.Add(new DueReminder(Other, Monday, 0));
        _store.Targets.Add(PushSamples.Target(Me));
        _store.Targets.Add(PushSamples.Target(Other, "https://web.push.apple.com/outro"));

        var error = await Assert.ThrowsAsync<AggregateException>(() => JobAt(mondayNoon).RunOnceAsync(default));

        Assert.Single(error.InnerExceptions);
        var (target, _) = Assert.Single(_sender.Sent);
        Assert.Equal(Other, target.UserId);
    }

    /// <summary>Spec 029, RN6 e RN7: às 18h, o aviso com a situação que o banco escolheu; o toque abre Limites.</summary>
    [Theory]
    [InlineData(LimitNotice.Near, "perto")]
    [InlineData(LimitNotice.Over, "passou")]
    public async Task Limit_notice_goes_in_the_evening_with_the_text_of_its_kind(LimitNotice notice, string word)
    {
        var mondayEvening = new DateTimeOffset(2026, 12, 14, 21, 0, 0, TimeSpan.Zero);   // 18h em SP
        _store.LimitDue.Add(new DueReminder(Me, Monday, 0, Limit: notice));
        _store.Targets.Add(PushSamples.Target(Me));

        var summary = await JobAt(mondayEvening).RunOnceAsync(default);

        Assert.Equal(new ReminderRunSummary(1, Delivered: 1, Gone: 0, Failed: 0), summary);
        Assert.Equal([ReminderKind.Month, ReminderKind.Limit, ReminderKind.Day], _store.ClaimedKinds);
        var (_, message) = Assert.Single(_sender.Sent);
        Assert.Equal("Limites de gasto", message.Title);
        Assert.Contains(word, message.Body, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("/limites", message.Url);
    }

    /// <summary>Fora das 18h–20h o claim, que soma os gastos do mês, nem é chamado.</summary>
    [Theory]
    [InlineData("2026-12-14T20:59:00Z")]   // 17h59 em SP
    [InlineData("2026-12-14T23:00:00Z")]   // 20h em SP
    public async Task Outside_the_evening_the_limit_claim_is_not_run(string utc)
    {
        await JobAt(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture)).RunOnceAsync(default);

        Assert.DoesNotContain(ReminderKind.Limit, _store.ClaimedKinds);
    }

    /// <summary>Um aviso de limite sem a situação é um erro, nunca um texto trocado; o "lançar o dia" sai.</summary>
    [Fact]
    public async Task A_limit_due_without_its_kind_fails_alone_and_sends_nothing_wrong()
    {
        var mondayEvening = new DateTimeOffset(2026, 12, 14, 21, 0, 0, TimeSpan.Zero);
        _store.LimitDue.Add(new DueReminder(Me, Monday, 0));
        _store.Due.Add(new DueReminder(Other, Monday, 0));
        _store.Targets.Add(PushSamples.Target(Me));
        _store.Targets.Add(PushSamples.Target(Other, "https://web.push.apple.com/outro"));

        var error = await Assert.ThrowsAsync<AggregateException>(() => JobAt(mondayEvening).RunOnceAsync(default));

        Assert.Single(error.InnerExceptions);
        var (target, _) = Assert.Single(_sender.Sent);
        Assert.Equal(Other, target.UserId);
    }

    [Fact]
    public async Task A_failing_spending_alert_does_not_stop_the_three_pm_notice()
    {
        var mondayAfternoon = new DateTimeOffset(2026, 12, 14, 18, 0, 0, TimeSpan.Zero);
        _store.FailingClaims.Add(ReminderKind.Spending);
        _store.MonthDue.Add(new DueReminder(Me, Monday, 0));
        _store.Targets.Add(PushSamples.Target(Me));

        var error = await Assert.ThrowsAsync<AggregateException>(() => JobAt(mondayAfternoon).RunOnceAsync(default));

        Assert.Single(error.InnerExceptions);
        var (_, message) = Assert.Single(_sender.Sent);
        Assert.Equal(ReminderMessages.Month(Monday), message);
    }

    [Fact]
    public async Task Indicators_failing_still_lets_the_month_and_day_notices_run()
    {
        _indicators.Throws = true;
        _store.MonthDue.Add(new DueReminder(Me, Monday, 0));
        _store.Targets.Add(PushSamples.Target(Me));

        await Assert.ThrowsAsync<AggregateException>(() => JobAt(MondayMorning).RunOnceAsync(default));

        Assert.Equal([ReminderKind.Month, ReminderKind.Day], _store.ClaimedKinds);
        Assert.Single(_sender.Sent);
    }

    [Fact]
    public async Task Month_notice_names_the_month_and_opens_home()
    {
        _store.MonthDue.Add(new DueReminder(Me, Thursday, 0));
        _store.Targets.Add(PushSamples.Target(Me));

        await Job.RunOnceAsync(default);

        var (_, message) = Assert.Single(_sender.Sent);
        Assert.Contains("dezembro", message.Body, StringComparison.Ordinal);
        Assert.Equal("/painel", message.Url);
    }

    [Fact]
    public async Task Without_vapid_key_nothing_is_claimed()
    {
        _sender.IsConfigured = false;
        _store.Due.Add(new DueReminder(Me, Thursday, 0));

        await Job.RunOnceAsync(default);

        Assert.Null(_store.ClaimedAt);
    }
}
