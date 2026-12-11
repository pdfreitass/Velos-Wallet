using Velos.Application.Abstractions;
using Velos.Application.Accounts;
using Velos.Application.Cards;
using Velos.Application.Common;
using Velos.Application.Tests.Accounts;
using Velos.Domain.Accounts;

namespace Velos.Application.Tests.Cards;

/// <summary>A fatura do cartão: RN3, RN4, RN10, RN13, CA1, CA11 e CA-seg da spec 016.</summary>
public class GetInvoiceHandlerTests
{
    // 10/12/2026 às 21h em São Paulo.
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid OtherUser = Guid.Parse("99999999-9999-9999-9999-999999999999");

    private readonly FakeUserContext _user = new();
    private readonly FakeAccountStore _accounts = new();
    private readonly FakeInvoiceStore _invoices = new();

    private GetInvoiceHandler Handler => new(_user, _accounts, _invoices, new FixedTimeProvider(Now));

    [Fact]
    public async Task Without_month_it_is_the_open_invoice_named_after_the_due_month()
    {
        var card = ExampleCard(FakeUserContext.DefaultUserId);

        var result = await Handler.HandleAsync(card.Id, null, default);

        Assert.True(result.IsSuccess);
        Assert.Equal(("2027-01", "2027-01"), (result.Value.Month, result.Value.OpenMonth));
        Assert.Equal((new DateOnly(2026, 11, 28), new DateOnly(2026, 12, 27), new DateOnly(2027, 1, 7)),
            (result.Value.PeriodStart, result.Value.ClosingDate, result.Value.DueDate));
        Assert.Equal((new DateOnly(2026, 11, 28), new DateOnly(2026, 12, 27)), _invoices.LastPeriod);
        Assert.Equal((250_000L, 130_000L), (result.Value.CreditLimitCents!.Value, result.Value.AvailableCents!.Value));
    }

    [Fact]
    public async Task A_given_month_is_that_invoice_and_keeps_the_open_month()
    {
        var card = ExampleCard(FakeUserContext.DefaultUserId);

        var result = await Handler.HandleAsync(card.Id, "2027-02", default);

        Assert.Equal(("2027-02", "2027-01"), (result.Value.Month, result.Value.OpenMonth));
        Assert.Equal((new DateOnly(2026, 12, 28), new DateOnly(2027, 1, 27)), _invoices.LastPeriod);
    }

    [Theory]
    [InlineData("2027-13")]
    [InlineData("janeiro")]
    [InlineData("1999-12")]
    public async Task Invalid_month_is_refused(string month)
    {
        var card = ExampleCard(FakeUserContext.DefaultUserId);

        var result = await Handler.HandleAsync(card.Id, month, default);

        Assert.Equal("validation_failed", result.Error!.Code);
        Assert.Null(_invoices.LastPeriod);
    }

    [Fact]
    public async Task Ca11_card_without_days_asks_for_them()
    {
        var card = _accounts.Add(FakeUserContext.DefaultUserId,
            new AccountSummary(Guid.NewGuid(), "Cartão", AccountType.CreditCard, 0, 0));

        var result = await Handler.HandleAsync(card.Id, null, default);

        Assert.Equal(InvoiceErrors.CardDaysMissing, result.Error);
    }

    [Fact]
    public async Task An_account_that_is_not_a_card_is_not_found()
    {
        var checking = _accounts.Add(FakeUserContext.DefaultUserId,
            new AccountSummary(Guid.NewGuid(), "Corrente", AccountType.Checking, 0, 0));

        Assert.Equal(AccountErrors.NotFound, (await Handler.HandleAsync(checking.Id, null, default)).Error);
    }

    [Fact]
    public async Task Someone_elses_card_is_not_found_and_nothing_is_read()
    {
        var theirs = ExampleCard(OtherUser);

        var result = await Handler.HandleAsync(theirs.Id, null, default);

        Assert.Equal(AccountErrors.NotFound, result.Error);
        Assert.Null(_invoices.LastPeriod);
    }

    private AccountSummary ExampleCard(Guid owner) => _accounts.Add(owner, new AccountSummary(
        Guid.NewGuid(), "Cartão", AccountType.CreditCard, -120_000, -120_000, 250_000, 27, 7, 120_000, 130_000));

    private sealed class FakeInvoiceStore : IInvoiceStore
    {
        public (DateOnly, DateOnly)? LastPeriod { get; private set; }

        public Task<Result<InvoicePeriod>> GetPeriodAsync(
            Guid userId, Guid cardId, DateOnly periodStart, DateOnly closingDate, CancellationToken cancellationToken)
        {
            LastPeriod = (periodStart, closingDate);
            return Task.FromResult(Result.Success(new InvoicePeriod(0, 0, [], [])));
        }

        /// <summary>A tela da fatura lê um período com as linhas; só o bloco do Início usa as somas em lote.</summary>
        public Task<Result<IReadOnlyList<InvoicePeriodTotals>>> GetTotalsAsync(
            Guid userId, IReadOnlyList<InvoicePeriodKey> periods, CancellationToken cancellationToken) =>
            throw new NotSupportedException("A tela da fatura usa GetPeriodAsync.");
    }
}
