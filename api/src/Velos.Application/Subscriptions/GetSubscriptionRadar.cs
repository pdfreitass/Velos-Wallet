using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Domain.Subscriptions;
using Velos.Domain.Transactions;

namespace Velos.Application.Subscriptions;

/// <summary>
/// A tela "Assinaturas" (spec 027). Os últimos 6 meses até hoje em São Paulo (RN1); o banco acha, soma e
/// limita (RN2, RN3, RN7); aqui só entra a próxima cobrança e se ela já passou (RN4).
/// </summary>
public sealed class GetSubscriptionRadarHandler(IUserContext user, ISubscriptionRadarStore radar, TimeProvider time)
{
    public async Task<Result<SubscriptionRadarView>> HandleAsync(CancellationToken cancellationToken)
    {
        var today = TransactionRules.Today(time);
        var window = new RecurringWindow(
            RecurringExpenseRules.WindowStart(today), RecurringExpenseRules.ActiveSince(today), today);

        var found = await radar.FindRecurringAsync(user.UserId, window, RecurringExpenseRules.MaxItems, cancellationToken);
        if (!found.IsSuccess) return Result.Failure<SubscriptionRadarView>(found.Error!);

        var items = found.Value.Items.Select(item =>
        {
            var next = RecurringExpenseRules.NextCharge(item.LastDate);
            return new SubscriptionItemView(
                item.Description, item.CategoryName, item.AccountName, item.AmountCents, item.YearlyCents,
                item.LastDate, next, IsLate: next < today, item.Months);
        }).ToList();

        return Result.Success(new SubscriptionRadarView(
            items, found.Value.TotalCount, found.Value.MonthlyTotalCents, found.Value.YearlyTotalCents,
            RecurringExpenseRules.WindowMonths, window.From, window.Until));
    }
}
