using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Velos.Application.Reminders;
using Velos.Infrastructure.Persistence;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// O <see cref="ReminderStore"/> no banco de teste (spec 018). A linha do lembrete não se apaga
/// (0022, achado VW-09): cada teste parte do estado que ele mesmo grava, e os aparelhos saem no fim.
/// </summary>
public class ReminderStoreTests
{
    private const string P256dh = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private const string Auth = "BTBZMqHH6r4Tts7J_aSIgg";

    [DatabaseFact(RequiresTestUser = true)]
    public async Task Saves_settings_and_devices_of_the_user_only()
    {
        await using var me = StoreTestContext.Me();
        var store = new ReminderStore(me.Session, NullLogger<ReminderStore>.Instance);
        var endpoint = $"https://web.push.apple.com/teste-{Guid.NewGuid():N}";
        await CleanUpAsync(me);
        try
        {
            Assert.True((await store.SaveSettingsAsync(me.UserId, new ReminderSettings(false, new TimeOnly(19, 30), MonthEnabled: false, MarketEnabled: false, SpendingEnabled: false, GoalEnabled: false, WeekSummaryEnabled: false, MonthSummaryEnabled: false), default)).IsSuccess);
            Assert.True((await store.SaveDeviceAsync(me.UserId, new PushDevice(endpoint, P256dh, Auth), default)).IsSuccess);

            // Gravar o aparelho não religa o lembrete nem muda a hora.
            Assert.Equal(new ReminderState(new ReminderSettings(false, new TimeOnly(19, 30), MonthEnabled: false, MarketEnabled: false, SpendingEnabled: false, GoalEnabled: false, WeekSummaryEnabled: false, MonthSummaryEnabled: false), 1), (await store.GetAsync(me.UserId, default)).Value);
            var device = Assert.Single((await store.ListDevicesAsync(me.UserId, default)).Value);
            Assert.Equal(endpoint, device.Endpoint);

            await using var stranger = StoreTestContext.Stranger();
            var strangerStore = new ReminderStore(stranger.Session, NullLogger<ReminderStore>.Instance);
            Assert.Empty((await strangerStore.ListDevicesAsync(me.UserId, default)).Value);
            Assert.False((await strangerStore.RemoveDeviceAsync(me.UserId, endpoint, default)).Value);

            Assert.True((await store.RemoveDeviceAsync(me.UserId, endpoint, default)).Value);
            Assert.False((await store.RemoveDeviceAsync(me.UserId, endpoint, default)).Value);
        }
        finally
        {
            await CleanUpAsync(me);
        }
    }

    [DatabaseFact(RequiresFreshUser = true)]
    public async Task The_first_device_creates_the_default_settings_switched_on()
    {
        await using var me = StoreTestContext.Fresh();
        var store = new ReminderStore(me.Session, NullLogger<ReminderStore>.Instance);
        try
        {
            Assert.Equal(new ReminderState(null, 0), (await store.GetAsync(me.UserId, default)).Value);

            var endpoint = $"https://web.push.apple.com/teste-{Guid.NewGuid():N}";
            Assert.True((await store.SaveDeviceAsync(me.UserId, new PushDevice(endpoint, P256dh, Auth), default)).IsSuccess);
            var created = (await store.GetAsync(me.UserId, default)).Value.Settings;
            Assert.True((await store.SaveSettingsAsync(me.UserId, new ReminderSettings(false, new TimeOnly(21, 0), MonthEnabled: false, MarketEnabled: false), default)).IsSuccess);

            Assert.Equal(new ReminderSettings(true, new TimeOnly(21, 0)), created);
        }
        finally
        {
            await CleanUpAsync(me);
        }
    }

    private static Task<int> CleanUpAsync(StoreTestContext me) =>
        me.Session.AsUserAsync((db, ct) =>
            db.Database.ExecuteSqlAsync($"delete from public.push_subscriptions where user_id = {me.UserId}", ct));
}
