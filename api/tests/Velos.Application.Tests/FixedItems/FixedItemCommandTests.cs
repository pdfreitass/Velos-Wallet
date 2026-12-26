using Velos.Application.Common;
using Velos.Application.FixedItems;
using Velos.Application.Tests.Transactions;
using Velos.Domain.Categories;
using Velos.Domain.Transactions;

namespace Velos.Application.Tests.FixedItems;

/// <summary>Spec 030: cadastrar, mudar, pausar (RN3, RN10, RN12) e mexer num mês (RN5 a RN7).</summary>
public class FixedItemCommandTests
{
    private static readonly Guid Me = FakeUserContext.DefaultUserId;
    private static readonly FakeUserContext User = new();

    /// <summary>10/12/2026 em São Paulo.</summary>
    private static readonly FixedTimeProvider Time = new(new DateTimeOffset(2026, 12, 10, 15, 0, 0, TimeSpan.Zero));

    private readonly FakeFixedItemStore _store = new();
    private readonly FakeTransactionStore _references = new();
    private readonly Guid _account;
    private readonly Guid _sport;

    public FixedItemCommandTests()
    {
        _account = _references.AddAccount(Me);
        _sport = _references.AddCategory(Me, CategoryType.Expense);
        _store.Item = new(Guid.NewGuid(), TransactionType.Expense, "Academia", 9_990, 5, _account, _sport, new DateOnly(2026, 11, 1), true);
    }

    private SaveFixedItemCommand Command() => new(TransactionType.Expense, "  Academia ", 9_990, 5, _account, _sport, null);

    private Task<Result<Guid>> CreateAsync(SaveFixedItemCommand command) =>
        new CreateFixedItemHandler(new FixedItemInputValidator(), User, _store, _references, Time).HandleAsync(command, default);

    private Task<Result<Unit>> UpdateAsync(SaveFixedItemCommand command, Guid? id = null) =>
        new UpdateFixedItemHandler(new FixedItemInputValidator(), User, _store, _references).HandleAsync(id ?? _store.Item!.Id, command, default);

    private ChangeFixedMonthHandler Changer() => new(User, _store, Time);

    [Fact]
    public async Task Rn3_without_a_month_it_starts_next_month_because_the_day_has_passed()
    {
        Assert.True((await CreateAsync(Command())).IsSuccess);

        Assert.Equal(["create:Expense|2027-01-01"], _store.Calls);
        Assert.Equal(new FixedItemData("Academia", 9_990, 5, _account, _sport), _store.Saved);
    }

    [Theory]
    [InlineData("2026-12")]
    [InlineData("2027-01")]
    public async Task Rn3_the_person_may_choose_this_month_or_the_next(string month)
    {
        Assert.True((await CreateAsync(Command() with { StartsOn = month })).IsSuccess);
        Assert.Equal([$"create:Expense|{month}-01"], _store.Calls);
    }

    [Theory]
    [InlineData("2026-11")]
    [InlineData("2027-02")]
    [InlineData("dezembro")]
    public async Task Rn3_any_other_month_is_refused(string month) =>
        AssertField("startsOn", (await CreateAsync(Command() with { StartsOn = month })).Error);

    [Fact]
    public async Task The_category_is_optional()
    {
        Assert.True((await CreateAsync(Command() with { CategoryId = null })).IsSuccess);
        Assert.Null(_store.Saved!.CategoryId);
    }

    public static TheoryData<string, SaveFixedItemCommand> Refused => new()
    {
        { "type", new(TransactionType.Transfer, "Academia", 1, 5, Guid.NewGuid(), null, null) },
        { "type", new(null, "Academia", 1, 5, Guid.NewGuid(), null, null) },
        { "name", new(TransactionType.Expense, "   ", 1, 5, Guid.NewGuid(), null, null) },
        { "name", new(TransactionType.Expense, new string('a', 101), 1, 5, Guid.NewGuid(), null, null) },
        { "amountCents", new(TransactionType.Expense, "Academia", 0, 5, Guid.NewGuid(), null, null) },
        { "amountCents", new(TransactionType.Expense, "Academia", 100_000_000_000, 5, Guid.NewGuid(), null, null) },
        { "dueDay", new(TransactionType.Expense, "Academia", 1, 0, Guid.NewGuid(), null, null) },
        { "dueDay", new(TransactionType.Expense, "Academia", 1, 32, Guid.NewGuid(), null, null) },
        { "accountId", new(TransactionType.Expense, "Academia", 1, 5, null, null, null) },
        { "accountId", new(TransactionType.Expense, "Academia", 1, 5, Guid.NewGuid(), null, null) },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task Rn12_bad_input_is_refused_with_the_field(string field, SaveFixedItemCommand command)
    {
        AssertField(field, (await CreateAsync(command)).Error);
        Assert.Empty(_store.Calls);
    }

    [Fact]
    public async Task A_category_of_the_other_type_or_of_someone_else_is_refused()
    {
        var salary = _references.AddCategory(Me, CategoryType.Income);
        var theirs = _references.AddCategory(Guid.NewGuid(), CategoryType.Expense);

        AssertField("categoryId", (await CreateAsync(Command() with { CategoryId = salary })).Error);
        AssertField("categoryId", (await CreateAsync(Command() with { CategoryId = theirs })).Error);
        Assert.True((await CreateAsync(Command() with { Type = TransactionType.Income, CategoryId = salary })).IsSuccess);
    }

    /// <summary>O tipo do pedido não conta na edição: vale o gravado.</summary>
    [Fact]
    public async Task Rn10_editing_never_changes_the_type()
    {
        var salary = _references.AddCategory(Me, CategoryType.Income);

        AssertField("categoryId", (await UpdateAsync(Command() with { Type = TransactionType.Income, CategoryId = salary })).Error);
        Assert.True((await UpdateAsync(Command() with { Type = TransactionType.Income, AmountCents = 12_000 })).IsSuccess);
        Assert.Equal(12_000, _store.Saved!.AmountCents);
    }

    [Fact]
    public async Task An_unknown_item_is_not_found()
    {
        var id = Guid.NewGuid();
        Assert.Equal(FixedItemErrors.NotFound, (await UpdateAsync(Command(), id)).Error);
        Assert.Equal(FixedItemErrors.NotFound, (await new GetFixedItemHandler(User, _store).HandleAsync(id, default)).Error);
        Assert.Equal(FixedItemErrors.NotFound, (await new DeleteFixedItemHandler(User, _store).HandleAsync(id, default)).Error);
        Assert.Equal(FixedItemErrors.NotFound, (await new PauseFixedItemHandler(User, _store, Time).HandleAsync(id, true, default)).Error);
        Assert.Equal(FixedItemErrors.NotFound, (await new PauseFixedItemHandler(User, _store, Time).HandleAsync(id, false, default)).Error);
    }

    /// <summary>Voltar de uma pausa não transforma os meses parados em atraso.</summary>
    [Fact]
    public async Task Rn10_resuming_starts_again_from_the_next_due_date()
    {
        var handler = new PauseFixedItemHandler(User, _store, Time);
        Assert.True((await handler.HandleAsync(_store.Item!.Id, false, default)).IsSuccess);
        Assert.Equal(["get", "resume:2027-01-01"], _store.Calls);
    }

    [Fact]
    public async Task Rn5_settling_sends_the_amount_and_the_date_of_the_person()
    {
        Assert.True((await Changer().SettleAsync(_store.Item!.Id, "2026-11", 11_000, new DateOnly(2026, 12, 2), default)).IsSuccess);
        Assert.Equal(["settle:2026-11-01|11000|2026-12-02"], _store.Calls);
    }

    [Theory]
    [InlineData("amountCents", 0, "2026-12-10")]
    [InlineData("amountCents", 100_000_000_000, "2026-12-10")]
    [InlineData("date", 1, "2026-12-11")]
    [InlineData("date", 1, "1999-12-31")]
    [InlineData("date", 1, null)]
    public async Task Rn5_a_bad_amount_or_a_future_date_is_refused(string field, long cents, string? date)
    {
        DateOnly? day = date is null ? null : DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture);
        AssertField(field, (await Changer().SettleAsync(_store.Item!.Id, "2026-12", cents, day, default)).Error);
        Assert.Empty(_store.Calls);
    }

    /// <summary>Só o mês atual e o anterior aparecem na tela (RN9); os outros não se mexem.</summary>
    [Theory]
    [InlineData("2026-10")]
    [InlineData("2027-01")]
    [InlineData("")]
    [InlineData("x")]
    public async Task Only_this_month_and_the_last_one_can_change(string month)
    {
        var id = _store.Item!.Id;
        AssertField("month", (await Changer().SettleAsync(id, month, 1, new DateOnly(2026, 12, 1), default)).Error);
        AssertField("month", (await Changer().LinkAsync(id, month, Guid.NewGuid(), default)).Error);
        AssertField("month", (await Changer().SkipAsync(id, month, default)).Error);
        AssertField("month", (await Changer().UndoAsync(id, month, default)).Error);
        AssertField("month", (await new ListFixedItemCandidatesHandler(User, _store, Time).HandleAsync(id, month, default)).Error);
        Assert.Empty(_store.Calls);
    }

    public static TheoryData<FixedMonthChange, AppError> Problems => new()
    {
        { FixedMonthChange.NotFound, FixedItemErrors.NotFound },
        { FixedMonthChange.AlreadySettled, FixedItemErrors.AlreadySettled },
        { FixedMonthChange.NotDue, FixedItemErrors.NotDue },
        { FixedMonthChange.TransactionUnavailable, FixedItemErrors.TransactionUnavailable },
    };

    [Theory]
    [MemberData(nameof(Problems))]
    public async Task What_the_database_refuses_becomes_a_clear_error(FixedMonthChange change, AppError expected)
    {
        _store.Change = change;
        Assert.Equal(expected, (await Changer().LinkAsync(_store.Item!.Id, "2026-12", Guid.NewGuid(), default)).Error);
    }

    private static void AssertField(string field, AppError? error)
    {
        Assert.NotNull(error);
        Assert.Contains(field, ((IReadOnlyDictionary<string, string[]>)error.Details!["errors"]!).Keys);
    }
}
