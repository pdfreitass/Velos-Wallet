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

    private DailyReminderJob Job => new(_store, _sender, new FixedTimeProvider(Now));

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

    [Fact]
    public async Task Without_vapid_key_nothing_is_claimed()
    {
        _sender.IsConfigured = false;
        _store.Due.Add(new DueReminder(Me, Thursday, 0));

        await Job.RunOnceAsync(default);

        Assert.Null(_store.ClaimedAt);
    }
}
