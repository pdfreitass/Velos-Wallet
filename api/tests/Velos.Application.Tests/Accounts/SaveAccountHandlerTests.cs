using Velos.Application.Accounts;
using Velos.Application.Common;
using Velos.Domain.Accounts;

namespace Velos.Application.Tests.Accounts;

/// <summary>Criar e editar conta: RN1–RN3, CA1, CA1b, CA2, CA4, CA5 e CA11 da spec 002.</summary>
public class SaveAccountHandlerTests
{
    private static readonly Guid OtherUser = Guid.Parse("99999999-9999-9999-9999-999999999999");

    private readonly FakeUserContext _user = new();
    private readonly FakeAccountStore _store = new();

    private CreateAccountHandler Create => new(new AccountInputValidator(), _user, _store);

    private UpdateAccountHandler Update => new(new AccountInputValidator(), _user, _store);

    [Fact]
    public async Task Create_trims_the_name_and_uses_the_user_from_the_jwt()
    {
        var result = await Create.HandleAsync(new CreateAccountCommand("  Nubank ", AccountType.Checking, 123_456), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(["create:Nubank|Checking|123456"], _store.Calls);
        Assert.Equal([FakeUserContext.DefaultUserId], _store.UserIds);
    }

    [Theory]
    [InlineData(AccountType.Checking, -35_000)]      // CA1b: cheque especial
    [InlineData(AccountType.CreditCard, -64_090)]    // CA2: dívida
    [InlineData(AccountType.CreditCard, 0)]
    [InlineData(AccountType.Savings, 0)]
    public async Task Allowed_signs_are_saved_as_sent(AccountType type, long cents)
    {
        var result = await Create.HandleAsync(new CreateAccountCommand("Conta", type, cents), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(cents, _store.Find(result.Value)!.InitialBalanceCents);
    }

    [Theory]
    [InlineData(AccountType.Savings, -1, "O saldo inicial não pode ser negativo")]
    [InlineData(AccountType.Cash, -1, "O saldo inicial não pode ser negativo")]
    [InlineData(AccountType.CreditCard, 1, "No cartão, informe quanto você deve (o valor vira dívida)")]
    [InlineData(AccountType.Checking, 100_000_000_000, "O valor máximo é R$ 999.999.999,99")]
    [InlineData(AccountType.CreditCard, -100_000_000_000, "O valor máximo é R$ 999.999.999,99")]
    public async Task Wrong_balance_is_refused_with_the_field_message(AccountType type, long cents, string message)
    {
        var result = await Create.HandleAsync(new CreateAccountCommand("Conta", type, cents), default);

        Assert.Equal([message], Errors(result)["initialBalanceCents"]);
        Assert.Empty(_store.Calls);
    }

    [Theory]
    [InlineData("", "Informe o nome da conta")]
    [InlineData("   ", "Informe o nome da conta")]
    [InlineData("12345678901234567890123456789012345678901", "O nome pode ter no máximo 40 caracteres")]
    public async Task Wrong_name_is_refused_with_the_field_message(string name, string message)
    {
        var result = await Create.HandleAsync(new CreateAccountCommand(name, AccountType.Cash, 0), default);

        Assert.Equal([message], Errors(result)["name"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData((AccountType)99)]
    public async Task Missing_or_unknown_type_is_refused(AccountType? type)
    {
        var result = await Create.HandleAsync(new CreateAccountCommand("Conta", type, 0), default);

        Assert.Equal(["Escolha o tipo da conta"], Errors(result)["type"]);
        Assert.Empty(_store.Calls);
    }

    [Fact]
    public async Task Update_changes_name_and_balance_and_keeps_the_type()
    {
        var account = _store.Add(FakeUserContext.DefaultUserId, Account(AccountType.CreditCard, -10_000));

        var result = await Update.HandleAsync(new UpdateAccountCommand(account.Id, " Cartão Inter ", -20_000), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(account with { Name = "Cartão Inter", InitialBalanceCents = -20_000 }, _store.Find(account.Id));
    }

    [Fact]
    public async Task Update_validates_the_balance_against_the_saved_type()
    {
        var card = _store.Add(FakeUserContext.DefaultUserId, Account(AccountType.CreditCard, 0));

        var result = await Update.HandleAsync(new UpdateAccountCommand(card.Id, "Cartão", 5_000), default);

        Assert.Equal(["No cartão, informe quanto você deve (o valor vira dívida)"], Errors(result)["initialBalanceCents"]);
        Assert.DoesNotContain(_store.Calls, call => call.StartsWith("update:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Update_of_someone_elses_account_is_not_found_and_changes_nothing()
    {
        var theirs = _store.Add(OtherUser, Account(AccountType.Cash, 1_000));

        var result = await Update.HandleAsync(new UpdateAccountCommand(theirs.Id, "Minha agora", 0), default);

        Assert.Equal(AccountErrors.NotFound, result.Error);
        Assert.Equal(theirs, _store.Find(theirs.Id));
        Assert.All(_store.UserIds, id => Assert.Equal(FakeUserContext.DefaultUserId, id));
    }

    [Fact]
    public async Task Database_failure_is_passed_through()
    {
        _store.Failure = CommonErrors.DatabaseUnavailable;

        var result = await Create.HandleAsync(new CreateAccountCommand("Conta", AccountType.Cash, 0), default);

        Assert.Equal(CommonErrors.DatabaseUnavailable, result.Error);
    }

    // Spec 016, RN1: limite e dias do cartão.

    [Fact]
    public async Task Card_keeps_its_limit_and_days()
    {
        var result = await Create.HandleAsync(
            new CreateAccountCommand("Cartão", AccountType.CreditCard, -120_000, 250_000, 27, 7), default);

        var saved = _store.Find(result.Value)!;
        Assert.Equal((250_000L, 27, 7), (saved.CreditLimitCents!.Value, saved.ClosingDay!.Value, saved.DueDay!.Value));
    }

    [Fact]
    public async Task Card_fields_on_another_type_are_dropped()
    {
        var result = await Create.HandleAsync(new CreateAccountCommand("Corrente", AccountType.Checking, 0, 250_000, 27, 7), default);

        var saved = _store.Find(result.Value)!;
        Assert.Null(saved.CreditLimitCents);
        Assert.Null(saved.ClosingDay);
        Assert.Null(saved.DueDay);
    }

    [Theory]
    [InlineData(0L, null, null, "creditLimitCents", "O limite vai de R$ 0,01 a R$ 999.999.999,99")]
    [InlineData(100_000_000_000L, null, null, "creditLimitCents", "O limite vai de R$ 0,01 a R$ 999.999.999,99")]
    [InlineData(null, 27, null, "dueDay", "Informe também o dia de vencimento")]
    [InlineData(null, null, 7, "closingDay", "Informe também o fechamento da fatura")]
    [InlineData(null, 0, 7, "closingDay", "Escolha um dia de 1 a 31")]
    [InlineData(null, 27, 32, "dueDay", "Escolha um dia de 1 a 31")]
    public async Task Wrong_card_fields_are_refused(long? limit, int? closingDay, int? dueDay, string field, string message)
    {
        var result = await Create.HandleAsync(
            new CreateAccountCommand("Cartão", AccountType.CreditCard, 0, limit, closingDay, dueDay), default);

        Assert.Equal([message], Errors(result)[field]);
        Assert.Empty(_store.Calls);
    }

    /// <summary>Spec 026, RN1: a fatura que fecha N dias antes do vencimento.</summary>
    [Fact]
    public async Task Spec_026_a_card_can_close_days_before_the_due_date()
    {
        var result = await Create.HandleAsync(
            new CreateAccountCommand("Cresol", AccountType.CreditCard, 0, null, null, 7, ClosingDaysBeforeDue: 11), default);

        var saved = _store.Find(result.Value)!;
        Assert.Equal((null, 11, 7), (saved.ClosingDay, saved.ClosingDaysBeforeDue, saved.DueDay));
    }

    [Theory]
    [InlineData(27, 11, 7, "closingDaysBeforeDue", "Escolha só um jeito de fechar a fatura")]
    [InlineData(null, 0, 7, "closingDaysBeforeDue", "Escolha de 1 a 25 dias")]
    [InlineData(null, 26, 7, "closingDaysBeforeDue", "Escolha de 1 a 25 dias")]
    [InlineData(null, 11, null, "dueDay", "Informe também o dia de vencimento")]
    public async Task Spec_026_wrong_days_before_due_are_refused(
        int? closingDay, int? daysBeforeDue, int? dueDay, string field, string message)
    {
        var result = await Create.HandleAsync(
            new CreateAccountCommand("Cartão", AccountType.CreditCard, 0, null, closingDay, dueDay, daysBeforeDue), default);

        Assert.Equal([message], Errors(result)[field]);
        Assert.Empty(_store.Calls);
    }

    [Fact]
    public async Task Spec_026_days_before_due_on_another_type_are_dropped()
    {
        var result = await Create.HandleAsync(
            new CreateAccountCommand("Corrente", AccountType.Checking, 0, null, null, 7, ClosingDaysBeforeDue: 11), default);

        var saved = _store.Find(result.Value)!;
        Assert.Equal((null, null), (saved.ClosingDaysBeforeDue, saved.DueDay));
    }

    [Fact]
    public async Task Spec_026_update_switches_between_the_two_ways_of_closing()
    {
        var card = _store.Add(FakeUserContext.DefaultUserId, Account(AccountType.CreditCard, 0));

        Assert.True((await Update.HandleAsync(new UpdateAccountCommand(card.Id, "Cresol", 0, null, null, 7, 11), default)).IsSuccess);
        Assert.Equal((null, 11), (_store.Find(card.Id)!.ClosingDay, _store.Find(card.Id)!.ClosingDaysBeforeDue));

        Assert.True((await Update.HandleAsync(new UpdateAccountCommand(card.Id, "Cresol", 0, null, 27, 7), default)).IsSuccess);
        Assert.Equal((27, null), (_store.Find(card.Id)!.ClosingDay, _store.Find(card.Id)!.ClosingDaysBeforeDue));
    }

    [Fact]
    public async Task Update_changes_and_clears_the_card_fields()
    {
        var card = _store.Add(FakeUserContext.DefaultUserId, Account(AccountType.CreditCard, 0));

        Assert.True((await Update.HandleAsync(new UpdateAccountCommand(card.Id, "Cartão", 0, 250_000, 27, 7), default)).IsSuccess);
        Assert.Equal(27, _store.Find(card.Id)!.ClosingDay);

        Assert.True((await Update.HandleAsync(new UpdateAccountCommand(card.Id, "Cartão", 0), default)).IsSuccess);
        Assert.Null(_store.Find(card.Id)!.ClosingDay);
        Assert.Null(_store.Find(card.Id)!.CreditLimitCents);
    }

    internal static AccountSummary Account(AccountType type, long cents, string name = "Conta") =>
        new(Guid.NewGuid(), name, type, cents, cents);

    private static Dictionary<string, string[]> Errors<T>(Result<T> result)
    {
        Assert.Equal("validation_failed", result.Error!.Code);
        return Assert.IsType<Dictionary<string, string[]>>(result.Error.Details!["errors"]);
    }
}
