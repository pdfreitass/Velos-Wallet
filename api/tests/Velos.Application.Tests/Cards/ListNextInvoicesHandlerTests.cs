using System.Globalization;
using Velos.Application.Abstractions;
using Velos.Application.Accounts;
using Velos.Application.Cards;
using Velos.Application.Common;
using Velos.Application.Tests.Accounts;
using Velos.Domain.Accounts;
using Velos.Domain.Cards;

namespace Velos.Application.Tests.Cards;

/// <summary>O bloco "Faturas" do Início: RN1, RN2, RN3, RN5 e CA-seg da spec 023.</summary>
public class ListNextInvoicesHandlerTests
{
    // 1º/12/2026 ao meio-dia em São Paulo.
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid Me = FakeUserContext.DefaultUserId;
    private static readonly Guid OtherUser = Guid.Parse("99999999-9999-9999-9999-999999999999");

    private readonly FakeAccountStore _accounts = new();
    private readonly FakePeriodStore _invoices = new();

    private ListNextInvoicesHandler Handler => HandlerOn(Now);

    private ListNextInvoicesHandler HandlerOn(DateTimeOffset now) =>
        new(new FakeUserContext(), _accounts, _invoices, new FixedTimeProvider(now));

    /// <summary>
    /// Bordas do calendário: os dois períodos lidos (fechada e aberta) encostam um no outro, sem furo
    /// nem sobreposição, e a fatura escolhida é a certa. O pagamento feito no próprio dia do
    /// fechamento cai no período da fechada (spec 016, RN3), por isso não abate (RN3 da spec 023).
    /// </summary>
    [Theory]
    // Hoje é o dia do fechamento: a aberta é a que fecha hoje; a fechada já venceu em 7/12.
    [InlineData("2026-12-27", 27, 7, "2026-10-28", "2026-11-27", "2026-11-28", "2026-12-27", "2027-01", "open")]
    // Virada de ano: em 5/1 a fatura que fechou em 27/12 ainda não venceu (vence 7/1).
    [InlineData("2027-01-05", 27, 7, "2026-11-28", "2026-12-27", "2026-12-28", "2027-01-27", "2027-01", "closed")]
    // Fechamento no dia 31: em fevereiro vale o dia 28; a de janeiro venceu em 10/2.
    [InlineData("2027-02-15", 31, 10, "2027-01-01", "2027-01-31", "2027-02-01", "2027-02-28", "2027-03", "open")]
    // Vencimento maior que o fechamento (vence no mesmo mês): a de dezembro fechou em 5/12 e vence em 28/12.
    [InlineData("2026-12-20", 5, 28, "2026-11-06", "2026-12-05", "2026-12-06", "2027-01-05", "2026-12", "closed")]
    public async Task Calendar_edges_read_adjacent_periods_and_pick_the_right_invoice(
        string today, int closingDay, int dueDay,
        string closedStart, string closedEnd, string openStart, string openEnd,
        string expectedMonth, string expectedStatus)
    {
        var card = Card(Me, "Cartão", closingDay, dueDay);
        _invoices.Set(card.Id, Day(closedStart), totalCents: 10_000, paymentsCents: 0);
        var noonInSaoPaulo = new DateTimeOffset(Day(today).ToDateTime(new TimeOnly(15, 0)), TimeSpan.Zero);

        var view = Assert.Single((await HandlerOn(noonInSaoPaulo).HandleAsync(default)).Value);

        Assert.Equal(
            [(card.Id, Day(closedStart), Day(closedEnd)), (card.Id, Day(openStart), Day(openEnd))],
            _invoices.Reads);
        Assert.Equal((expectedMonth, expectedStatus), (view.Month, view.Status.ToString().ToLowerInvariant()));
    }

    [Fact]
    public async Task Ca1_the_closed_invoice_not_yet_due_is_shown_with_what_is_left_to_pay()
    {
        var card = Card(Me, "Nubank", closingDay: 27, dueDay: 7);
        _invoices.Set(card.Id, new DateOnly(2026, 10, 28), totalCents: 120_000, paymentsCents: 0);
        _invoices.Set(card.Id, new DateOnly(2026, 11, 28), totalCents: 8_000, paymentsCents: 50_000);

        var result = await Handler.HandleAsync(default);

        var view = Assert.Single(result.Value);
        Assert.Equal((card.Id, "Nubank", "2026-12", NextInvoiceStatus.Closed), (view.AccountId, view.AccountName, view.Month, view.Status));
        Assert.Equal((new DateOnly(2026, 11, 27), new DateOnly(2026, 12, 7)), (view.ClosingDate, view.DueDate));
        Assert.Equal((70_000L, 120_000L, 50_000L), (view.AmountCents, view.TotalCents, view.PaidCents));
        Assert.Equal(
            [(card.Id, new DateOnly(2026, 10, 28), new DateOnly(2026, 11, 27)), (card.Id, new DateOnly(2026, 11, 28), new DateOnly(2026, 12, 27))],
            _invoices.Reads);
        Assert.Equal([Me], _invoices.UserIds);
    }

    /// <summary>Custo (revisão de segurança): todos os cartões numa consulta de somas, nunca as linhas.</summary>
    [Fact]
    public async Task All_cards_are_summed_in_a_single_call_as_the_owner()
    {
        Card(Me, "Inter", closingDay: 10, dueDay: 20);
        Card(Me, "Nubank", closingDay: 27, dueDay: 7);
        Card(Me, "Caixa", closingDay: 27, dueDay: 7);

        var result = await Handler.HandleAsync(default);

        Assert.Equal(3, result.Value.Count);
        Assert.Equal([Me], _invoices.UserIds);
        Assert.Equal(6, _invoices.Reads.Count);
    }

    [Fact]
    public async Task Ca3_after_the_due_date_the_open_invoice_is_shown()
    {
        var card = Card(Me, "Inter", closingDay: 10, dueDay: 20); // a fechada venceu em 20/11
        _invoices.Set(card.Id, new DateOnly(2026, 10, 11), totalCents: 90_000, paymentsCents: 0);
        _invoices.Set(card.Id, new DateOnly(2026, 11, 11), totalCents: 15_000, paymentsCents: 0);

        var view = Assert.Single((await Handler.HandleAsync(default)).Value);

        Assert.Equal(("2026-12", NextInvoiceStatus.Open, 15_000L), (view.Month, view.Status, view.AmountCents));
        Assert.Equal((new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 20)), (view.ClosingDate, view.DueDate));
    }

    /// <summary>Spec 026: em 30/11 a Cresol (vence dia 7, fecha 11 dias antes) já fechou dezembro em 26/11.</summary>
    [Fact]
    public async Task Spec_026_a_card_that_closes_days_before_the_due_date_enters_with_its_own_calendar()
    {
        var card = _accounts.Add(Me, new AccountSummary(
            Guid.NewGuid(), "Cresol", AccountType.CreditCard, 0, 0, null, null, 7, 0, null, ClosingDaysBeforeDue: 11));
        _invoices.Set(card.Id, Day("2026-10-28"), totalCents: 10_000, paymentsCents: 0);
        var noonOnNov30 = new DateTimeOffset(2026, 11, 30, 15, 0, 0, TimeSpan.Zero);

        var view = Assert.Single((await HandlerOn(noonOnNov30).HandleAsync(default)).Value);

        Assert.Equal(
            [(card.Id, Day("2026-10-28"), Day("2026-11-26")), (card.Id, Day("2026-11-27"), Day("2026-12-27"))],
            _invoices.Reads);
        Assert.Equal("2026-12", view.Month);
    }

    [Fact]
    public async Task Ca4_only_cards_with_both_days_enter()
    {
        _accounts.Add(Me, new AccountSummary(Guid.NewGuid(), "Corrente", AccountType.Checking, 0, 0));
        _accounts.Add(Me, new AccountSummary(Guid.NewGuid(), "Cartão sem dias", AccountType.CreditCard, 0, 0));

        var result = await Handler.HandleAsync(default);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
        Assert.Empty(_invoices.Reads);
    }

    [Fact]
    public async Task Rn5_the_nearest_due_date_comes_first_then_the_name()
    {
        Card(Me, "Inter", closingDay: 10, dueDay: 20);   // aberta, vence 20/12
        Card(Me, "Nubank", closingDay: 27, dueDay: 7);   // aberta, vence 7/1
        Card(Me, "Caixa", closingDay: 27, dueDay: 7);    // aberta, vence 7/1

        var names = (await Handler.HandleAsync(default)).Value.Select(v => v.AccountName);

        Assert.Equal(["Inter", "Caixa", "Nubank"], names);
    }

    [Fact]
    public async Task Ca_seg_someone_elses_card_is_never_read()
    {
        Card(OtherUser, "Dele", closingDay: 27, dueDay: 7);

        var result = await Handler.HandleAsync(default);

        Assert.Empty(result.Value);
        Assert.Empty(_invoices.Reads);
        Assert.Equal([Me], _accounts.UserIds.Distinct());
    }

    [Fact]
    public async Task A_database_failure_is_returned_as_is()
    {
        Card(Me, "Nubank", closingDay: 27, dueDay: 7);
        _invoices.Failure = new AppError("db_down", ErrorKind.Unavailable, "Fora do ar.");

        var result = await Handler.HandleAsync(default);

        Assert.Equal("db_down", result.Error!.Code);
    }

    private static DateOnly Day(string isoDate) => DateOnly.ParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private AccountSummary Card(Guid owner, string name, int closingDay, int dueDay) => _accounts.Add(owner,
        new AccountSummary(Guid.NewGuid(), name, AccountType.CreditCard, 0, 0, null, closingDay, dueDay, 0, null));

    /// <summary>
    /// Os totais de cada período, por cartão e início do período; o que não foi definido vale zero.
    /// Guarda quem pediu (<see cref="UserIds"/>, uma entrada por chamada) e os períodos pedidos.
    /// </summary>
    private sealed class FakePeriodStore : IInvoiceStore
    {
        private readonly Dictionary<(Guid, DateOnly), InvoicePeriodTotals> _totals = [];

        public List<(Guid, DateOnly, DateOnly)> Reads { get; } = [];

        public List<Guid> UserIds { get; } = [];

        public AppError? Failure { get; set; }

        public void Set(Guid cardId, DateOnly periodStart, long totalCents, long paymentsCents) =>
            _totals[(cardId, periodStart)] = new InvoicePeriodTotals(cardId, periodStart, totalCents, paymentsCents);

        public Task<Result<IReadOnlyList<InvoicePeriodTotals>>> GetTotalsAsync(
            Guid userId, IReadOnlyList<InvoicePeriodKey> periods, CancellationToken cancellationToken)
        {
            UserIds.Add(userId);
            Reads.AddRange(periods.Select(p => (p.CardId, p.PeriodStart, p.ClosingDate)));
            if (Failure is not null) return Task.FromResult(Result.Failure<IReadOnlyList<InvoicePeriodTotals>>(Failure));

            IReadOnlyList<InvoicePeriodTotals> sums = [.. periods.Select(p =>
                _totals.GetValueOrDefault((p.CardId, p.PeriodStart)) ?? new InvoicePeriodTotals(p.CardId, p.PeriodStart, 0, 0))];
            return Task.FromResult(Result.Success(sums));
        }

        /// <summary>O bloco não lê as linhas da fatura: só as somas.</summary>
        public Task<Result<InvoicePeriod>> GetPeriodAsync(
            Guid userId, Guid cardId, DateOnly periodStart, DateOnly closingDate, DateOnly nextClosingDate,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException("O bloco do Início usa GetTotalsAsync.");

        public Task<Result<long>> GetPreviousDebtAsync(
            Guid userId, Guid cardId, DateOnly periodStart, DateOnly closingDate, CancellationToken cancellationToken) =>
            throw new NotSupportedException("O bloco do Início usa GetTotalsAsync.");

        public Task<Result<InvoiceLines>> GetLinesAsync(
            Guid userId, Guid cardId, DateOnly periodStart, DateOnly closingDate, DateOnly nextClosingDate,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException("O bloco do Início usa GetTotalsAsync.");
    }
}
