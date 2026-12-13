using System.Globalization;
using Velos.Application.Abstractions;
using Velos.Application.Accounts;
using Velos.Application.Cards;
using Velos.Application.Common;
using Velos.Application.Tests.Accounts;
using Velos.Domain.Accounts;
using Velos.Domain.Cards;

namespace Velos.Application.Tests.Cards;

/// <summary>
/// A fatura do cartão: RN3, RN4, RN10, RN13, CA1, CA11 e CA-seg da spec 016; e a situação de pagamento,
/// a janela dos pagamentos e a fatura que a tela abre (spec 025, RN1 a RN4 e RN8).
/// </summary>
public class GetInvoiceHandlerTests
{
    // 10/12/2026 às 21h em São Paulo.
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid OtherUser = Guid.Parse("99999999-9999-9999-9999-999999999999");

    private readonly FakeUserContext _user = new();
    private readonly FakeAccountStore _accounts = new();
    private readonly FakeInvoiceStore _invoices = new();

    // Cartão que fecha dia 27 e vence dia 7 (ExampleCard). Hoje = 10/12: a aberta é a de janeiro
    // (28/11–27/12) e a última fechada é a de dezembro (28/10–27/11, vence 7/12).
    private static readonly DateOnly DecemberStart = new(2026, 10, 28);
    private static readonly DateOnly JanuaryStart = new(2026, 11, 28);

    private DateTimeOffset _now = Now;

    private GetInvoiceHandler Handler => new(_user, _accounts, _invoices, new FixedTimeProvider(_now));

    [Fact]
    public async Task Without_month_it_is_the_open_invoice_named_after_the_due_month()
    {
        var card = ExampleCard(FakeUserContext.DefaultUserId);

        var result = await Handler.HandleAsync(card.Id, null, default);

        Assert.True(result.IsSuccess);
        Assert.Equal(("2027-01", "2027-01"), (result.Value.Month, result.Value.OpenMonth));
        Assert.Equal((new DateOnly(2026, 11, 28), new DateOnly(2026, 12, 27), new DateOnly(2027, 1, 7)),
            (result.Value.PeriodStart, result.Value.ClosingDate, result.Value.DueDate));
        Assert.Equal((new DateOnly(2026, 11, 28), new DateOnly(2026, 12, 27), new DateOnly(2027, 1, 27)), _invoices.LastLines);
        Assert.Null(_invoices.LastPeriod); // as somas já vieram do GetTotalsAsync: nada é somado de novo
        Assert.Equal((250_000L, 130_000L), (result.Value.CreditLimitCents!.Value, result.Value.AvailableCents!.Value));
    }

    [Fact]
    public async Task A_given_month_is_that_invoice_and_keeps_the_open_month()
    {
        var card = ExampleCard(FakeUserContext.DefaultUserId);

        var result = await Handler.HandleAsync(card.Id, "2027-02", default);

        Assert.Equal(("2027-02", "2027-01"), (result.Value.Month, result.Value.OpenMonth));
        Assert.Equal((new DateOnly(2026, 12, 28), new DateOnly(2027, 1, 27), new DateOnly(2027, 2, 27)), _invoices.LastPeriod);
    }

    /// <summary>RN8: sem mês, a fechada enquanto falta pagar e não venceu (a mesma escolha do Início).</summary>
    [Fact]
    public async Task Rn8_without_month_it_opens_the_closed_invoice_while_it_is_due_and_not_paid()
    {
        _now = new DateTimeOffset(2026, 12, 3, 15, 0, 0, TimeSpan.Zero); // 3/12, antes do vencimento (7/12)
        var card = ExampleCard(FakeUserContext.DefaultUserId);
        _invoices.Totals[DecemberStart] = (120_000, 0);
        _invoices.Totals[JanuaryStart] = (30_000, 50_000); // os pagamentos de dezembro caem aqui (RN1)

        var result = await Handler.HandleAsync(card.Id, null, default);

        Assert.Equal(("2026-12", "2027-01"), (result.Value.Month, result.Value.OpenMonth));
        // Revisão security: as três somas que a resposta pode usar, numa consulta só.
        Assert.Equal(
            [
                new InvoicePeriodKey(card.Id, DecemberStart, new(2026, 11, 27)),
                new InvoicePeriodKey(card.Id, JanuaryStart, new(2026, 12, 27)),
                new InvoicePeriodKey(card.Id, new(2026, 12, 28), new(2027, 1, 27)),
            ],
            _invoices.TotalsAsked);
        Assert.Equal((DecemberStart, new DateOnly(2026, 11, 27), new DateOnly(2026, 12, 27)), _invoices.LastLines);
        Assert.Null(_invoices.LastPeriod);
        Assert.Equal((120_000L, 50_000L), (result.Value.TotalCents, result.Value.PaymentsCents));
        Assert.Equal((InvoicePaymentStatus.Partial, 70_000L), (result.Value.PaymentStatus, result.Value.RemainingCents));
    }

    [Theory]
    [InlineData(3, 120_000)] // paga antes do vencimento
    [InlineData(8, 0)]       // venceu, mesmo sem pagamento lançado
    public async Task Rn8_without_month_it_opens_the_open_invoice_once_paid_or_overdue(int day, long paid)
    {
        _now = new DateTimeOffset(2026, 12, day, 15, 0, 0, TimeSpan.Zero);
        var card = ExampleCard(FakeUserContext.DefaultUserId);
        _invoices.Totals[DecemberStart] = (120_000, 0);
        _invoices.Totals[JanuaryStart] = (30_000, paid);
        _invoices.Totals[new DateOnly(2026, 12, 28)] = (5_000, 1_000); // os pagamentos de janeiro

        var result = await Handler.HandleAsync(card.Id, null, default);

        Assert.Equal(("2027-01", "2027-01"), (result.Value.Month, result.Value.OpenMonth));
        Assert.Equal(JanuaryStart, _invoices.LastLines!.Value.Start);
        Assert.Equal((30_000L, 1_000L), (result.Value.TotalCents, result.Value.PaymentsCents));
        Assert.Null(result.Value.PaymentStatus);
    }

    [Fact]
    public async Task A_given_month_does_not_need_the_totals_to_choose()
    {
        var card = ExampleCard(FakeUserContext.DefaultUserId);

        await Handler.HandleAsync(card.Id, "2026-12", default);

        Assert.Empty(_invoices.TotalsAsked);
    }

    [Fact]
    public async Task Rn8_a_failure_summing_the_totals_is_returned()
    {
        var card = ExampleCard(FakeUserContext.DefaultUserId);
        _invoices.TotalsError = CommonErrors.DatabaseUnavailable;

        var result = await Handler.HandleAsync(card.Id, null, default);

        Assert.Equal(_invoices.TotalsError, result.Error);
        Assert.Null(_invoices.LastLines);
    }

    [Fact]
    public async Task Rn8_a_failure_reading_the_lines_is_returned()
    {
        var card = ExampleCard(FakeUserContext.DefaultUserId);
        _invoices.LinesError = CommonErrors.DatabaseUnavailable;

        Assert.Equal(CommonErrors.DatabaseUnavailable, (await Handler.HandleAsync(card.Id, null, default)).Error);
    }

    /// <summary>
    /// Revisão qa: fechamento no dia 31 vira o último dia dos meses curtos (spec 016, RN2); a janela dos
    /// pagamentos de uma fatura começa no dia seguinte ao fechamento dela e vai até o da seguinte.
    /// </summary>
    [Theory]
    [InlineData("2027-02", "2027-01-01", "2027-01-31", "2027-02-28")]
    [InlineData("2027-03", "2027-02-01", "2027-02-28", "2027-03-31")]
    [InlineData("2027-04", "2027-03-01", "2027-03-31", "2027-04-30")]
    public async Task Short_months_keep_the_windows_back_to_back(string month, string start, string closing, string nextClosing)
    {
        var card = _accounts.Add(FakeUserContext.DefaultUserId, new AccountSummary(
            Guid.NewGuid(), "Cartão", AccountType.CreditCard, 0, 0, 250_000, 31, 10, 0, 250_000));

        await Handler.HandleAsync(card.Id, month, default);

        Assert.Equal((Day(start), Day(closing), Day(nextClosing)), _invoices.LastPeriod);

        static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <summary>Spec 026, CA1: a Cresol vence no dia 7 e fecha 11 dias antes; março fecha em 24/02.</summary>
    [Fact]
    public async Task Spec_026_a_card_that_closes_days_before_the_due_date_uses_its_own_calendar()
    {
        var card = _accounts.Add(FakeUserContext.DefaultUserId, new AccountSummary(
            Guid.NewGuid(), "Cresol", AccountType.CreditCard, 0, 0, 250_000, null, 7, 0, 250_000, ClosingDaysBeforeDue: 11));

        var result = await Handler.HandleAsync(card.Id, "2027-03", default);

        Assert.True(result.IsSuccess);
        Assert.Equal((new DateOnly(2027, 1, 28), new DateOnly(2027, 2, 24), new DateOnly(2027, 3, 27)), _invoices.LastPeriod);
        Assert.Equal(new DateOnly(2027, 3, 7), result.Value.DueDate);
    }

    [Theory]
    [InlineData("2000-01")]
    [InlineData("2100-12")]
    public async Task The_extreme_months_are_read(string month)
    {
        var card = ExampleCard(FakeUserContext.DefaultUserId);

        var result = await Handler.HandleAsync(card.Id, month, default);

        Assert.True(result.IsSuccess);
        Assert.Equal(month, result.Value.Month);
    }

    /// <summary>RN2 a RN4 na fatura fechada; CA1 a CA3 com total de R$ 1.200,00.</summary>
    [Theory]
    [InlineData(120_000, 120_000, InvoicePaymentStatus.Paid, 0, 0)]
    [InlineData(120_000, 150_000, InvoicePaymentStatus.Paid, 0, 30_000)]
    [InlineData(120_000, 50_000, InvoicePaymentStatus.Partial, 70_000, 0)]
    [InlineData(120_000, 0, InvoicePaymentStatus.Unpaid, 120_000, 0)]
    [InlineData(-5_000, 0, InvoicePaymentStatus.NothingDue, 0, 0)]
    public async Task Rn2_a_closed_invoice_has_its_payment_status(
        long total, long paid, InvoicePaymentStatus status, long remaining, long overpaid)
    {
        var card = ExampleCard(FakeUserContext.DefaultUserId);
        _invoices.Period = (total, paid);

        var result = await Handler.HandleAsync(card.Id, "2026-12", default);

        Assert.Equal((total, paid), (result.Value.TotalCents, result.Value.PaymentsCents));
        Assert.Equal((status, remaining, overpaid),
            (result.Value.PaymentStatus!.Value, result.Value.RemainingCents!.Value, result.Value.OverpaidCents!.Value));
    }

    /// <summary>RN9: o cartão que entrou no Velos já devendo não pagou nada "a mais".</summary>
    [Fact]
    public async Task Rn9_a_payment_above_the_total_covers_what_the_card_already_owed()
    {
        var card = ExampleCard(FakeUserContext.DefaultUserId);
        _invoices.Period = (0, 90_000);
        _invoices.PreviousDebt = 90_000;

        var result = await Handler.HandleAsync(card.Id, "2026-12", default);

        Assert.Equal((InvoicePaymentStatus.NothingDue, 0L, 90_000L),
            (result.Value.PaymentStatus, result.Value.OverpaidCents, result.Value.PreviousDebtPaidCents));
        Assert.Equal((DecemberStart, new DateOnly(2026, 11, 27)), _invoices.LastPreviousDebt);
    }

    /// <summary>A dívida anterior soma o histórico do cartão: só é lida quando muda a resposta.</summary>
    [Theory]
    [InlineData("2026-12", 120_000)] // paga, sem passar do total
    [InlineData("2026-12", 50_000)] // em parte
    [InlineData("2027-01", 150_000)] // a aberta não tem situação
    public async Task Rn9_the_older_debt_is_only_read_when_the_payment_passes_the_total(string month, long paid)
    {
        var card = ExampleCard(FakeUserContext.DefaultUserId);
        _invoices.Period = (120_000, paid);

        Assert.True((await Handler.HandleAsync(card.Id, month, default)).IsSuccess);

        Assert.Null(_invoices.LastPreviousDebt);
    }

    [Fact]
    public async Task Rn9_a_failure_reading_the_older_debt_is_returned()
    {
        var card = ExampleCard(FakeUserContext.DefaultUserId);
        _invoices.Period = (0, 10_000);
        _invoices.PreviousDebtError = CommonErrors.DatabaseUnavailable;

        Assert.Equal(CommonErrors.DatabaseUnavailable, (await Handler.HandleAsync(card.Id, "2026-12", default)).Error);
    }

    /// <summary>RN3: a aberta e as futuras não têm situação de pagamento.</summary>
    [Theory]
    [InlineData("2027-01")]
    [InlineData("2027-03")]
    public async Task Rn3_the_open_and_future_invoices_have_no_payment_status(string month)
    {
        var card = ExampleCard(FakeUserContext.DefaultUserId);
        _invoices.Period = (120_000, 0);

        var result = await Handler.HandleAsync(card.Id, month, default);

        Assert.Equal((null, null, null, null),
            (result.Value.PaymentStatus, result.Value.RemainingCents, result.Value.OverpaidCents, result.Value.PreviousDebtPaidCents));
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
        Assert.Empty(_invoices.TotalsAsked);
    }

    [Fact]
    public async Task An_account_that_is_not_a_card_is_not_found()
    {
        var checking = _accounts.Add(FakeUserContext.DefaultUserId,
            new AccountSummary(Guid.NewGuid(), "Corrente", AccountType.Checking, 0, 0));

        Assert.Equal(AccountErrors.NotFound, (await Handler.HandleAsync(checking.Id, null, default)).Error);
        Assert.Empty(_invoices.TotalsAsked);
    }

    [Fact]
    public async Task Someone_elses_card_is_not_found_and_nothing_is_read()
    {
        var theirs = ExampleCard(OtherUser);

        var result = await Handler.HandleAsync(theirs.Id, null, default);

        Assert.Equal(AccountErrors.NotFound, result.Error);
        Assert.Null(_invoices.LastPeriod);
        Assert.Empty(_invoices.TotalsAsked);
        Assert.Null(_invoices.LastLines);
    }

    private AccountSummary ExampleCard(Guid owner) => _accounts.Add(owner, new AccountSummary(
        Guid.NewGuid(), "Cartão", AccountType.CreditCard, -120_000, -120_000, 250_000, 27, 7, 120_000, 130_000));

    private sealed class FakeInvoiceStore : IInvoiceStore
    {
        public (DateOnly Start, DateOnly Closing, DateOnly NextClosing)? LastPeriod { get; private set; }

        /// <summary>O total e os pagamentos que o <see cref="GetPeriodAsync"/> devolve.</summary>
        public (long Total, long Payments) Period { get; set; }

        /// <summary>Total e pagamentos por início de período, para o <see cref="GetTotalsAsync"/>.</summary>
        public Dictionary<DateOnly, (long Total, long Payments)> Totals { get; } = [];

        public List<InvoicePeriodKey> TotalsAsked { get; } = [];

        public AppError? TotalsError { get; set; }

        public (DateOnly Start, DateOnly Closing, DateOnly NextClosing)? LastLines { get; private set; }

        public AppError? LinesError { get; set; }

        public long PreviousDebt { get; set; }

        public AppError? PreviousDebtError { get; set; }

        public (DateOnly Start, DateOnly Closing)? LastPreviousDebt { get; private set; }

        public Task<Result<long>> GetPreviousDebtAsync(
            Guid userId, Guid cardId, DateOnly periodStart, DateOnly closingDate, CancellationToken cancellationToken)
        {
            LastPreviousDebt = (periodStart, closingDate);
            return Task.FromResult(PreviousDebtError is { } error ? Result.Failure<long>(error) : Result.Success(PreviousDebt));
        }

        public Task<Result<InvoiceLines>> GetLinesAsync(
            Guid userId, Guid cardId, DateOnly periodStart, DateOnly closingDate, DateOnly nextClosingDate,
            CancellationToken cancellationToken)
        {
            LastLines = (periodStart, closingDate, nextClosingDate);
            return Task.FromResult(LinesError is { } error
                ? Result.Failure<InvoiceLines>(error)
                : Result.Success(new InvoiceLines([], [])));
        }

        public Task<Result<InvoicePeriod>> GetPeriodAsync(
            Guid userId, Guid cardId, DateOnly periodStart, DateOnly closingDate, DateOnly nextClosingDate,
            CancellationToken cancellationToken)
        {
            LastPeriod = (periodStart, closingDate, nextClosingDate);
            return Task.FromResult(Result.Success(new InvoicePeriod(Period.Total, Period.Payments, [], [])));
        }

        /// <summary>RN8: sem mês, a tela pede as somas para escolher a fatura e não soma de novo.</summary>
        public Task<Result<IReadOnlyList<InvoicePeriodTotals>>> GetTotalsAsync(
            Guid userId, IReadOnlyList<InvoicePeriodKey> periods, CancellationToken cancellationToken)
        {
            TotalsAsked.AddRange(periods);
            if (TotalsError is { } error) return Task.FromResult(Result.Failure<IReadOnlyList<InvoicePeriodTotals>>(error));

            IReadOnlyList<InvoicePeriodTotals> sums =
            [
                .. periods.Select(p => Totals.TryGetValue(p.PeriodStart, out var t)
                    ? new InvoicePeriodTotals(p.CardId, p.PeriodStart, t.Total, t.Payments)
                    : new InvoicePeriodTotals(p.CardId, p.PeriodStart, 0, 0)),
            ];
            return Task.FromResult(Result.Success(sums));
        }
    }
}
