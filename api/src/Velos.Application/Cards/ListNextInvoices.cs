using System.Globalization;
using Velos.Application.Abstractions;
using Velos.Application.Accounts;
using Velos.Application.Common;
using Velos.Domain.Accounts;
using Velos.Domain.Cards;
using Velos.Domain.Transactions;

namespace Velos.Application.Cards;

/// <summary>
/// Uma linha do bloco "Faturas" do Início (spec 023). <see cref="Month"/> em <c>yyyy-MM</c>, o mês do
/// vencimento (spec 016, RN4), para abrir a tela daquela fatura (RN6).
/// </summary>
public sealed record NextInvoiceView(
    Guid AccountId,
    string AccountName,
    string Month,
    NextInvoiceStatus Status,
    DateOnly ClosingDate,
    DateOnly DueDate,
    long AmountCents,
    long TotalCents,
    long PaidCents);

/// <summary>
/// Spec 023: para cada cartão com fechamento e vencimento (RN1), a fatura fechada ainda a pagar ou a
/// aberta (RN2). As somas de todos os períodos vêm do banco numa consulta só, a mesma conta da tela
/// da fatura (RN7): duas linhas por cartão, nunca as transações.
/// </summary>
public sealed class ListNextInvoicesHandler(IUserContext user, IAccountStore accounts, IInvoiceStore invoices, TimeProvider time)
{
    private static readonly StringComparer ByName =
        StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), CompareOptions.IgnoreCase);

    public async Task<Result<IReadOnlyList<NextInvoiceView>>> HandleAsync(CancellationToken cancellationToken)
    {
        var userId = user.UserId;
        var listed = await accounts.ListAsync(userId, cancellationToken);
        if (!listed.IsSuccess) return Result.Failure<IReadOnlyList<NextInvoiceView>>(listed.Error!);

        var today = TransactionRules.Today(time);
        var cards = listed.Value
            .Where(a => a.Type == AccountType.CreditCard)
            .Select(a => CardInvoices.For(a, today))
            .OfType<CardInvoices>()
            .ToList();

        // Para cada cartão: a fechada (o total) e a aberta (o total e os pagamentos depois do
        // fechamento da fechada, RN3; a transferência não aceita data futura).
        var keys = cards.SelectMany(c => new[] { c.Key(c.Closed), c.Key(c.Open) }).ToList();
        var totals = new List<InvoicePeriodTotals>(keys.Count);
        foreach (var chunk in keys.Chunk(IInvoiceStore.MaxTotalsPeriods))
        {
            var summed = await invoices.GetTotalsAsync(userId, chunk, cancellationToken);
            if (!summed.IsSuccess) return Result.Failure<IReadOnlyList<NextInvoiceView>>(summed.Error!);
            totals.AddRange(summed.Value);
        }

        var byPeriod = totals.ToDictionary(t => (t.CardId, t.PeriodStart));
        InvoicePeriodTotals Sum(CardInvoices card, Invoice invoice) =>
            byPeriod.GetValueOrDefault((card.Account.Id, invoice.PeriodStart))
            ?? new InvoicePeriodTotals(card.Account.Id, invoice.PeriodStart, 0, 0);

        IReadOnlyList<NextInvoiceView> ordered =
        [
            .. cards
                .Select(card =>
                {
                    var closed = Sum(card, card.Closed);
                    var open = Sum(card, card.Open);
                    return ToView(card.Account, NextInvoiceRules.Pick(
                        today, card.Closed, closed.TotalCents, open.PaymentsCents, card.Open, open.TotalCents));
                })
                .OrderBy(v => v.DueDate)
                .ThenBy(v => v.AccountName, ByName),
        ];
        return Result.Success(ordered);
    }

    private static NextInvoiceView ToView(AccountSummary card, NextInvoice next) => new(
        card.Id,
        card.Name,
        next.Invoice.Month.ToString(),
        next.Status,
        next.Invoice.ClosingDate,
        next.Invoice.DueDate,
        next.AmountCents,
        next.TotalCents,
        next.PaidCents);

    /// <summary>A fatura aberta (a de hoje) e a que fechou antes dela; nulo no cartão sem os dias.</summary>
    private sealed record CardInvoices(AccountSummary Account, Invoice Closed, Invoice Open)
    {
        public static CardInvoices? For(AccountSummary card, DateOnly today)
        {
            if (CardCalendar.Of(card.ClosingDay, card.ClosingDaysBeforeDue, card.DueDay) is not { } calendar) return null;
            var open = calendar.InvoiceFor(today);
            return new CardInvoices(card, calendar.ForMonth(open.Month.AddMonths(-1)), open);
        }

        public InvoicePeriodKey Key(Invoice invoice) => new(Account.Id, invoice.PeriodStart, invoice.ClosingDate);
    }
}
