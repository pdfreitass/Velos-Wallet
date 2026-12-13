using Velos.Application.Abstractions;
using Velos.Application.Accounts;
using Velos.Application.Common;
using Velos.Domain.Accounts;
using Velos.Domain.Cards;
using Velos.Domain.Transactions;

namespace Velos.Application.Cards;

public static class InvoiceErrors
{
    /// <summary>RN13 / CA11: o cartão existe, mas sem fechamento e vencimento não há fatura a calcular.</summary>
    public static readonly AppError CardDaysMissing = new(
        "card_days_missing", ErrorKind.Conflict, "Informe o dia de fechamento e o de vencimento do cartão.");
}

/// <summary>
/// A fatura de um cartão (spec 016, RN3, RN4 e RN10; spec 025). Sem <c>month</c>, a mesma fatura que o
/// Início mostra (spec 025, RN8): a fechada enquanto falta pagar e não venceu; depois, a aberta.
/// Conta que não é cartão responde como inexistente.
/// </summary>
public sealed class GetInvoiceHandler(IUserContext user, IAccountStore accounts, IInvoiceStore invoices, TimeProvider time)
{
    public async Task<Result<InvoiceView>> HandleAsync(Guid accountId, string? month, CancellationToken cancellationToken)
    {
        var requested = default(InvoiceMonth?);
        if (!string.IsNullOrEmpty(month))
        {
            if (!InvoiceMonth.TryParse(month, out var parsed) || parsed.Year is < 2000 or > 2100)
            {
                return Result.Failure<InvoiceView>(ValidationErrors.Field("month", MonthKey.InvalidMessage));
            }

            requested = parsed;
        }

        var userId = user.UserId;
        var found = await accounts.GetAsync(userId, accountId, cancellationToken);
        if (!found.IsSuccess) return Result.Failure<InvoiceView>(found.Error!);
        if (found.Value is not { Type: AccountType.CreditCard } card) return Result.Failure<InvoiceView>(AccountErrors.NotFound);
        if (CardCalendar.Of(card.ClosingDay, card.ClosingDaysBeforeDue, card.DueDay) is not { } calendar)
            return Result.Failure<InvoiceView>(InvoiceErrors.CardDaysMissing);

        var open = calendar.InvoiceFor(TransactionRules.Today(time));
        var loaded = requested is { } wanted
            ? await LoadMonthAsync(userId, accountId, calendar, calendar.ForMonth(wanted), cancellationToken)
            : await LoadChosenAsync(userId, accountId, calendar, open, cancellationToken);
        if (!loaded.IsSuccess) return Result.Failure<InvoiceView>(loaded.Error!);
        var (invoice, period) = loaded.Value;

        // RN2 e RN3: só a fatura fechada tem situação de pagamento.
        var payment = default(InvoicePayment);
        if (invoice.ClosingDate < open.PeriodStart)
        {
            var status = await PaymentAsync(userId, accountId, invoice, period, cancellationToken);
            if (!status.IsSuccess) return Result.Failure<InvoiceView>(status.Error!);
            payment = status.Value;
        }

        return Result.Success(new InvoiceView(
            card.Id,
            card.Name,
            invoice.Month.ToString(),
            open.Month.ToString(),
            invoice.PeriodStart,
            invoice.ClosingDate,
            invoice.DueDate,
            period.TotalCents,
            period.PaymentsCents,
            payment?.Status,
            payment?.RemainingCents,
            payment?.OverpaidCents,
            payment?.PreviousDebtPaidCents,
            card.CreditLimitCents,
            card.AvailableCents,
            period.Items,
            period.Payments));
    }

    /// <summary>
    /// A situação da fatura fechada. A dívida anterior (RN9) soma o histórico do cartão, por isso só é lida
    /// quando os pagamentos passam do total.
    /// </summary>
    private async Task<Result<InvoicePayment>> PaymentAsync(
        Guid userId, Guid cardId, Invoice invoice, InvoicePeriod period, CancellationToken cancellationToken)
    {
        var previousDebt = 0L;
        if (InvoicePaymentRules.Exceeds(period.TotalCents, period.PaymentsCents))
        {
            var debt = await invoices.GetPreviousDebtAsync(
                userId, cardId, invoice.PeriodStart, invoice.ClosingDate, cancellationToken);
            if (!debt.IsSuccess) return Result.Failure<InvoicePayment>(debt.Error!);
            previousDebt = debt.Value;
        }

        return Result.Success(InvoicePaymentRules.Status(period.TotalCents, period.PaymentsCents, previousDebt));
    }

    /// <summary>
    /// Um mês escolhido: as linhas e as somas numa sessão. Os pagamentos vão até o fechamento da fatura
    /// seguinte (RN1).
    /// </summary>
    private async Task<Result<(Invoice, InvoicePeriod)>> LoadMonthAsync(
        Guid userId, Guid cardId, IInvoiceCalendar calendar, Invoice invoice, CancellationToken cancellationToken)
    {
        var nextClosing = calendar.ForMonth(invoice.Month.AddMonths(1)).ClosingDate;
        var period = await invoices.GetPeriodAsync(
            userId, cardId, invoice.PeriodStart, invoice.ClosingDate, nextClosing, cancellationToken);
        return period.IsSuccess
            ? Result.Success((invoice, period.Value))
            : Result.Failure<(Invoice, InvoicePeriod)>(period.Error!);
    }

    /// <summary>
    /// RN8: a escolha do Início (spec 023, RN2). Pede de uma vez as três somas que a resposta pode usar (a
    /// fechada, a aberta e a seguinte, cujo período traz os pagamentos da aberta) e depois só as linhas: a
    /// escolha não soma duas vezes (revisão security).
    /// </summary>
    private async Task<Result<(Invoice, InvoicePeriod)>> LoadChosenAsync(
        Guid userId, Guid cardId, IInvoiceCalendar calendar, Invoice open, CancellationToken cancellationToken)
    {
        var closed = calendar.ForMonth(open.Month.AddMonths(-1));
        var afterOpen = calendar.ForMonth(open.Month.AddMonths(1));
        var summed = await invoices.GetTotalsAsync(
            userId, [Key(cardId, closed), Key(cardId, open), Key(cardId, afterOpen)], cancellationToken);
        if (!summed.IsSuccess) return Result.Failure<(Invoice, InvoicePeriod)>(summed.Error!);

        var (closedSums, openSums, afterSums) = (summed.Value[0], summed.Value[1], summed.Value[2]);
        var next = NextInvoiceRules.Pick(
            TransactionRules.Today(time), closed, closedSums.TotalCents, openSums.PaymentsCents, open, openSums.TotalCents);
        var (invoice, nextClosing, total, paid) = next.Status == NextInvoiceStatus.Closed
            ? (closed, open.ClosingDate, closedSums.TotalCents, openSums.PaymentsCents)
            : (open, afterOpen.ClosingDate, openSums.TotalCents, afterSums.PaymentsCents);

        var lines = await invoices.GetLinesAsync(
            userId, cardId, invoice.PeriodStart, invoice.ClosingDate, nextClosing, cancellationToken);
        return lines.IsSuccess
            ? Result.Success((invoice, new InvoicePeriod(total, paid, lines.Value.Items, lines.Value.Payments)))
            : Result.Failure<(Invoice, InvoicePeriod)>(lines.Error!);
    }

    private static InvoicePeriodKey Key(Guid cardId, Invoice invoice) => new(cardId, invoice.PeriodStart, invoice.ClosingDate);
}
