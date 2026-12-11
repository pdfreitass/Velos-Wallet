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
/// A fatura de um cartão (spec 016, RN3, RN4 e RN10). Sem <c>month</c>, a fatura aberta: a que recebe
/// as compras de hoje (São Paulo). Conta que não é cartão responde como inexistente.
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
        if (card is not { ClosingDay: { } closingDay, DueDay: { } dueDay }) return Result.Failure<InvoiceView>(InvoiceErrors.CardDaysMissing);

        var calendar = new InvoiceCalendar(closingDay, dueDay);
        var open = calendar.InvoiceFor(TransactionRules.Today(time));
        var invoice = requested is { } wanted ? calendar.ForMonth(wanted) : open;

        var period = await invoices.GetPeriodAsync(userId, accountId, invoice.PeriodStart, invoice.ClosingDate, cancellationToken);
        if (!period.IsSuccess) return Result.Failure<InvoiceView>(period.Error!);

        return Result.Success(new InvoiceView(
            card.Id,
            card.Name,
            invoice.Month.ToString(),
            open.Month.ToString(),
            invoice.PeriodStart,
            invoice.ClosingDate,
            invoice.DueDate,
            period.Value.TotalCents,
            period.Value.PaymentsCents,
            card.CreditLimitCents,
            card.AvailableCents,
            period.Value.Items,
            period.Value.Payments));
    }
}
