using Velos.Application.Common;
using Velos.Application.FixedItems;
using Velos.Domain.FixedItems;
using Velos.Domain.Transactions;

namespace Velos.Application.Tests.FixedItems;

/// <summary>Spec 030: o mês das contas fixas (RN3, RN4, RN6, RN8, RN9).</summary>
public class FixedMonthTests
{
    /// <summary>10/12/2026 em São Paulo.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 15, 0, 0, TimeSpan.Zero);

    private static readonly DateOnly December = new(2026, 12, 1);

    private readonly FakeFixedItemStore _store = new();

    private async Task<FixedMonth> ReadAsync(DateTimeOffset? now = null)
    {
        var result = await new GetFixedMonthHandler(new FakeUserContext(), _store, new FixedTimeProvider(now ?? Now)).HandleAsync(default);
        Assert.True(result.IsSuccess, result.Error?.Code);
        return result.Value;
    }

    [Fact]
    public async Task Ca1_the_missing_ones_come_by_date_and_the_totals_from_the_database()
    {
        _store.Month = new(
            [
                Row("Seguro", 3, skipped: true), Row("Academia", 20), Row("Internet", 5, paid: 9_990),
                Row("Luz", 10), Row("Aluguel", 5),
            ],
            9_990, 300_000);

        var month = await ReadAsync();

        Assert.Equal(("2026-12", 9_990, 300_000), (month.Month, month.ToPayCents, month.ToReceiveCents));
        Assert.Equal(
            [
                ("Aluguel", FixedItemStatus.Late), ("Luz", FixedItemStatus.Today), ("Academia", FixedItemStatus.Upcoming),
                ("Internet", FixedItemStatus.Done), ("Seguro", FixedItemStatus.Skipped),
            ],
            month.Items.Select(item => (item.Name, item.Status)));
        Assert.Equal(9_990, month.Items[3].Payment!.AmountCents);
        Assert.Empty(month.Previous);
        Assert.Empty(month.Inactive);
    }

    [Fact]
    public async Task Rn9_last_month_appears_until_it_is_settled()
    {
        var november = new DateOnly(2026, 11, 1);
        _store.Month = new(
            [
                Row("Luz", 31, startsOn: november, previousSettled: false),
                Row("Aluguel", 5, startsOn: november),
                Row("Academia", 5, startsOn: December, previousSettled: false),
                Row("Clube", 5, startsOn: november, previousSettled: false, paused: true),
            ],
            0, 0);

        var pending = Assert.Single((await ReadAsync()).Previous);

        Assert.Equal(("Luz", "2026-11", new DateOnly(2026, 11, 30), FixedItemStatus.Late), (pending.Name, pending.Month, pending.DueDate, pending.Status));
    }

    [Fact]
    public async Task Rn3_ca8_paused_and_not_started_ones_are_apart()
    {
        _store.Month = new(
            [Row("Clube", 5, paused: true), Row("Curso", 5, startsOn: new DateOnly(2027, 1, 1)), Row("Jornal", 5, paused: true, paid: 500)], 0, 0);

        var month = await ReadAsync();

        // A pausada que já foi paga neste mês continua a mostrar o pagamento, e só aparece uma vez.
        Assert.Equal(["Jornal"], month.Items.Select(item => item.Name));
        Assert.Equal([("Clube", true, "2026-12"), ("Curso", false, "2027-01")],
            month.Inactive.Select(item => (item.Name, item.IsPaused, item.StartsOn)));
    }

    [Fact]
    public async Task Rn6_a_very_similar_launch_is_suggested_only_once()
    {
        _store.Month = new([Row("Academia", 10), Row("Academia", 10), Row("Academia", 10, paid: 1)], 0, 0);
        var launch = Launch("COMPRA CARTAO ACADEMIA X", 10_500, new DateOnly(2026, 12, 9));
        _store.Unlinked.AddRange([launch, Launch("ACADEMIA X", 50_000, new DateOnly(2026, 12, 9)), Launch("Mercado", 9_990, new DateOnly(2026, 12, 9))]);

        var month = await ReadAsync();

        Assert.Equal([launch.Id, null, null], month.Items.Select(item => item.Suggestion?.TransactionId));
        Assert.True(month.Items[0].Suggestion!.IsLikely);
    }

    [Fact]
    public async Task Rn6_an_income_is_never_suggested_for_an_expense()
    {
        _store.Month = new([Row("Academia", 10)], 0, 0);
        _store.Unlinked.Add(Launch("Academia", 9_990, new DateOnly(2026, 12, 9), TransactionType.Income));

        Assert.Null(Assert.Single((await ReadAsync()).Items).Suggestion);
    }

    /// <summary>O pagamento de dezembro serve à de dezembro, e não à de janeiro.</summary>
    [Fact]
    public async Task Rn6_each_launch_goes_to_the_month_it_belongs_to()
    {
        _store.Month = new([Row("Academia", 28, startsOn: December, previousSettled: false)], 0, 0);
        _store.Unlinked.Add(Launch("Academia", 9_990, new DateOnly(2026, 12, 28)));

        var month = await ReadAsync(new DateTimeOffset(2027, 1, 20, 15, 0, 0, TimeSpan.Zero));

        Assert.NotNull(Assert.Single(month.Previous).Suggestion);
        Assert.Null(Assert.Single(month.Items).Suggestion);
    }

    [Fact]
    public async Task Nothing_missing_means_no_second_query()
    {
        _store.Month = new([Row("Internet", 5, paid: 9_990)], 0, 0);

        await ReadAsync();

        Assert.Equal(["month:2026-12-01"], _store.Calls);
    }

    [Fact]
    public async Task The_month_turns_in_sao_paulo_not_in_utc() =>
        Assert.Equal("2026-12", (await ReadAsync(new DateTimeOffset(2027, 1, 1, 2, 0, 0, TimeSpan.Zero))).Month);

    [Fact]
    public async Task A_database_failure_is_passed_on()
    {
        _store.Failure = CommonErrors.DatabaseUnavailable;
        var result = await new GetFixedMonthHandler(new FakeUserContext(), _store, new FixedTimeProvider(Now)).HandleAsync(default);
        Assert.Equal(CommonErrors.DatabaseUnavailable, result.Error);
    }

    [Fact]
    public async Task Rn6_the_most_similar_launches_come_first()
    {
        var item = new FixedItemDetail(Guid.NewGuid(), TransactionType.Expense, "Academia", 9_990, 10, Guid.NewGuid(), null, December, false);
        _store.Item = item;
        var day = new DateOnly(2026, 12, 9);
        _store.Unlinked.AddRange(
        [
            Launch("Mercado", 9_000, day), Launch("Pix para Maria", 9_990, day), Launch("ACADEMIA matrícula", 50_000, day),
            Launch("Academia", 9_990, day), Launch("Salário", 9_990, day, TransactionType.Income),
        ]);

        var result = await new ListFixedItemCandidatesHandler(new FakeUserContext(), _store, new FixedTimeProvider(Now))
            .HandleAsync(item.Id, "2026-12", default);

        Assert.Equal(
            [("Academia", true), ("ACADEMIA matrícula", false), ("Pix para Maria", false), ("Mercado", false)],
            result.Value.Select(candidate => (candidate.Description!, candidate.IsLikely)));
    }

    internal static FixedItemRow Row(
        string name, int dueDay, DateOnly? startsOn = null, bool paused = false, long? paid = null, bool skipped = false,
        bool previousSettled = true) =>
        new(Guid.NewGuid(), TransactionType.Expense, name, 9_990, dueDay, "Conta", null, startsOn ?? December, paused,
            paid is { } cents ? new(new FixedItemPayment(Guid.NewGuid(), cents, new DateOnly(2026, 12, 5))) : skipped ? new(null) : null,
            previousSettled);

    private static UnlinkedTransaction Launch(string description, long cents, DateOnly date, TransactionType type = TransactionType.Expense) =>
        new(Guid.NewGuid(), type, cents, date, description, "Conta", null);
}
