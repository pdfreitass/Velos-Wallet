using Velos.Application.Reminders;
using Velos.Application.Tests.Accounts;

namespace Velos.Application.Tests.Reminders;

/// <summary>A página Lembretes: RN3, RN7–RN9, CA6 e CA7 da spec 018.</summary>
public class ReminderHandlersTests
{
    private static readonly Guid Me = FakeUserContext.DefaultUserId;

    private readonly FakeUserContext _user = new();
    private readonly FakeReminderStore _store = new();
    private readonly FakePushSender _sender = new();

    [Fact]
    public async Task Without_saved_settings_the_default_is_on_at_21_with_the_public_key()
    {
        var result = await new GetReminderSettingsHandler(_user, _store, _sender).HandleAsync(default);

        Assert.True(result.IsSuccess);
        Assert.Equal(new ReminderSettingsView(true, "21:00", MonthEnabled: true, MarketEnabled: true, SpendingEnabled: true, GoalEnabled: true, WeekSummaryEnabled: true, MonthSummaryEnabled: true, LimitEnabled: true, 0, "BPUBLICA"), result.Value);
    }

    [Fact]
    public async Task Without_vapid_key_the_page_gets_no_public_key()
    {
        _sender.IsConfigured = false;

        var result = await new GetReminderSettingsHandler(_user, _store, _sender).HandleAsync(default);

        Assert.Null(result.Value.PublicKey);
    }

    [Theory]
    [InlineData("08:00")]
    [InlineData("21:30")]
    [InlineData("19:00")]
    public async Task A_valid_time_is_saved(string time)
    {
        var result = await new SaveReminderSettingsHandler(new ReminderSettingsInputValidator(), _user, _store)
            .HandleAsync(new ReminderSettingsInput(false, time), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(new ReminderSettings(false, TimeOnly.Parse(time, System.Globalization.CultureInfo.InvariantCulture)), _store.Settings);
    }

    [Fact]
    public async Task Each_notice_is_saved_on_its_own()
    {
        var result = await new SaveReminderSettingsHandler(new ReminderSettingsInputValidator(), _user, _store)
            .HandleAsync(new ReminderSettingsInput(true, "21:00", MonthEnabled: false, MarketEnabled: true, SpendingEnabled: false, GoalEnabled: false, WeekSummaryEnabled: false, MonthSummaryEnabled: true, LimitEnabled: false), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(new ReminderSettings(true, new TimeOnly(21, 0), MonthEnabled: false, MarketEnabled: true, SpendingEnabled: false, GoalEnabled: false, WeekSummaryEnabled: false, MonthSummaryEnabled: true, LimitEnabled: false), _store.Settings);
    }

    [Fact]
    public async Task A_request_without_the_new_notices_keeps_what_was_saved()
    {
        _store.Settings = new ReminderSettings(true, new TimeOnly(21, 0), MonthEnabled: false, MarketEnabled: false, SpendingEnabled: false, GoalEnabled: false, WeekSummaryEnabled: false, MonthSummaryEnabled: false);

        var result = await new SaveReminderSettingsHandler(new ReminderSettingsInputValidator(), _user, _store)
            .HandleAsync(new ReminderSettingsInput(true, "20:00"), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(new ReminderSettings(true, new TimeOnly(20, 0), MonthEnabled: false, MarketEnabled: false, SpendingEnabled: false, GoalEnabled: false, WeekSummaryEnabled: false, MonthSummaryEnabled: false), _store.Settings);
    }

    /// <summary>Spec 024: um app aberto antes do alerta de gasto manda os outros três e não o religa.</summary>
    [Fact]
    public async Task A_request_without_the_spending_alert_keeps_it_off()
    {
        _store.Settings = new ReminderSettings(true, new TimeOnly(21, 0), SpendingEnabled: false);

        await new SaveReminderSettingsHandler(new ReminderSettingsInputValidator(), _user, _store)
            .HandleAsync(new ReminderSettingsInput(true, "21:00", MonthEnabled: true, MarketEnabled: true), default);

        Assert.False(_store.Settings!.SpendingEnabled);
    }

    /// <summary>Spec 024 (b): um app aberto antes dos avisos de meta manda os outros quatro e não os religa.</summary>
    [Fact]
    public async Task A_request_without_the_goal_notices_keeps_them_off()
    {
        _store.Settings = new ReminderSettings(true, new TimeOnly(21, 0), GoalEnabled: false);

        await new SaveReminderSettingsHandler(new ReminderSettingsInputValidator(), _user, _store)
            .HandleAsync(new ReminderSettingsInput(true, "21:00", MonthEnabled: true, MarketEnabled: true, SpendingEnabled: true), default);

        Assert.False(_store.Settings!.GoalEnabled);
    }

    [Fact]
    public async Task A_request_without_the_summaries_keeps_them_as_they_were()
    {
        _store.Settings = new ReminderSettings(true, new TimeOnly(21, 0), WeekSummaryEnabled: false, MonthSummaryEnabled: true);

        await new SaveReminderSettingsHandler(new ReminderSettingsInputValidator(), _user, _store)
            .HandleAsync(new ReminderSettingsInput(true, "21:00", MonthEnabled: true, MarketEnabled: true, SpendingEnabled: true, GoalEnabled: true), default);

        Assert.False(_store.Settings!.WeekSummaryEnabled);
        Assert.True(_store.Settings.MonthSummaryEnabled);
    }

    /// <summary>Spec 029, RN8: um app aberto antes dos avisos de limite manda os outros sete e não os religa.</summary>
    [Fact]
    public async Task A_request_without_the_limit_notices_keeps_them_off()
    {
        _store.Settings = new ReminderSettings(true, new TimeOnly(21, 0), LimitEnabled: false);

        await new SaveReminderSettingsHandler(new ReminderSettingsInputValidator(), _user, _store)
            .HandleAsync(new ReminderSettingsInput(true, "21:00", MonthEnabled: true, MarketEnabled: true, SpendingEnabled: true, GoalEnabled: true, WeekSummaryEnabled: true, MonthSummaryEnabled: true), default);

        Assert.False(_store.Settings!.LimitEnabled);
    }

    [Fact]
    public async Task Without_anything_saved_the_new_notices_start_on()
    {
        await new SaveReminderSettingsHandler(new ReminderSettingsInputValidator(), _user, _store)
            .HandleAsync(new ReminderSettingsInput(false, "21:00"), default);

        Assert.Equal(new ReminderSettings(false, new TimeOnly(21, 0), MonthEnabled: true, MarketEnabled: true, SpendingEnabled: true, GoalEnabled: true, WeekSummaryEnabled: true, MonthSummaryEnabled: true, LimitEnabled: true), _store.Settings);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("22:00")]
    [InlineData("07:30")]
    [InlineData("21:15")]
    [InlineData("9:00")]
    [InlineData("21:00:00")]
    [InlineData("nove da noite")]
    public async Task An_invalid_time_is_refused_with_the_form_message(string? time)
    {
        var result = await new SaveReminderSettingsHandler(new ReminderSettingsInputValidator(), _user, _store)
            .HandleAsync(new ReminderSettingsInput(true, time), default);

        Assert.Equal("validation_failed", result.Error!.Code);
        var errors = (Dictionary<string, string[]>)result.Error.Details!["errors"]!;
        Assert.Equal(["Escolha um horário entre 08:00 e 21:30"], errors["time"]);
        Assert.Null(_store.Settings);
    }

    [Fact]
    public async Task A_browser_subscription_is_saved()
    {
        var result = await SaveDevice(PushSamples.Device());

        Assert.True(result.IsSuccess);
        Assert.Single(_store.Devices);
    }

    [Theory]
    [InlineData("https://exemplo.com/push", PushSamples.P256dh, PushSamples.Auth)]
    [InlineData("http://web.push.apple.com/x", PushSamples.P256dh, PushSamples.Auth)]
    [InlineData(PushSamples.AppleEndpoint, PushSamples.Auth, PushSamples.Auth)]
    [InlineData(PushSamples.AppleEndpoint, PushSamples.P256dh, PushSamples.P256dh)]
    [InlineData("", "", "")]
    public async Task Unknown_push_service_or_wrong_keys_are_refused_and_nothing_is_saved(string endpoint, string p256dh, string auth)
    {
        var result = await SaveDevice(new PushDevice(endpoint, p256dh, auth));

        Assert.Equal("validation_failed", result.Error!.Code);
        Assert.Empty(_store.Devices);
    }

    [Fact]
    public async Task Without_vapid_key_no_device_is_saved()
    {
        _sender.IsConfigured = false;

        var result = await SaveDevice(PushSamples.Device());

        Assert.Equal("push_unavailable", result.Error!.Code);
        Assert.Empty(_store.Devices);
    }

    [Fact]
    public async Task Removing_a_device_is_idempotent()
    {
        await SaveDevice(PushSamples.Device());
        var handler = new RemovePushDeviceHandler(_user, _store);

        Assert.True((await handler.HandleAsync(PushSamples.AppleEndpoint, default)).IsSuccess);
        Assert.True((await handler.HandleAsync(PushSamples.AppleEndpoint, default)).IsSuccess);
        Assert.Empty(_store.Devices);
    }

    [Fact]
    public async Task Removing_without_endpoint_is_refused() =>
        Assert.Equal("validation_failed", (await new RemovePushDeviceHandler(_user, _store).HandleAsync(null, default)).Error!.Code);

    [Fact]
    public async Task Test_push_goes_to_every_device_with_the_test_text()
    {
        _store.Devices.Add(PushSamples.Target(Me));
        _store.Devices.Add(PushSamples.Target(Me, PushSamples.ChromeEndpoint));

        var result = await new SendTestPushHandler(_user, _store, _sender).HandleAsync(default);

        Assert.Equal(2, result.Value);
        Assert.All(_sender.Sent, sent => Assert.Equal("/transacoes/nova", sent.Message.Url));
    }

    [Fact]
    public async Task Test_push_without_devices_asks_to_activate_first()
    {
        var result = await new SendTestPushHandler(_user, _store, _sender).HandleAsync(default);

        Assert.Equal("push_no_devices", result.Error!.Code);
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task Test_push_removes_an_expired_device_and_fails_when_none_accepted()
    {
        _store.Devices.Add(PushSamples.Target(Me));
        _sender.Outcomes[PushSamples.AppleEndpoint] = PushOutcome.Gone;

        var result = await new SendTestPushHandler(_user, _store, _sender).HandleAsync(default);

        Assert.Equal("push_not_delivered", result.Error!.Code);
        Assert.Equal([PushSamples.AppleEndpoint], _store.Removed);
    }

    private Task<Velos.Application.Common.Result<Velos.Application.Common.Unit>> SaveDevice(PushDevice device) =>
        new SavePushDeviceHandler(new PushDeviceValidator(), _user, _store, _sender).HandleAsync(device, default);
}
