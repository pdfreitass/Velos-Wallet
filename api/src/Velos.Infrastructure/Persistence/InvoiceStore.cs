using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Velos.Application.Abstractions;
using Velos.Application.Cards;
using Velos.Application.Common;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// O período de uma fatura (spec 016, RN10) pela sessão do usuário (RLS). Toda query filtra
/// <c>user_id = {userId}</c> além da RLS, inclusive nos joins. Somas no SQL.
/// </summary>
internal sealed class InvoiceStore(UserDbSession session, ILogger<InvoiceStore> logger) : IInvoiceStore
{
    /// <summary>Teto defensivo, como a lista do mês.</summary>
    private const int MaxItems = 2000;

    public Task<Result<InvoicePeriod>> GetPeriodAsync(
        Guid userId, Guid cardId, DateOnly periodStart, DateOnly closingDate, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "abrir fatura", () =>
            session.AsUserAsync(async (db, ct) =>
            {
                // Compras e estornos do cartão no período, mais os pagamentos (transferências PARA ele).
                var rows = await db.Database.SqlQuery<TransactionListRow>($"""
                    select t.id as "Id", t.type::text as "Type", t.amount_cents as "AmountCents", t.date as "Date",
                           t.description as "Description",
                           a.id as "AccountId", a.name as "AccountName",
                           ta.id as "TransferAccountId", ta.name as "TransferAccountName",
                           c.id as "CategoryId", c.name as "CategoryName", c.color as "CategoryColor", c.icon as "CategoryIcon",
                           t.installment_number::int as "InstallmentNumber", t.installment_count::int as "InstallmentCount"
                    from public.transactions t
                    join public.accounts a on a.id = t.account_id and a.user_id = {userId}
                    left join public.accounts ta on ta.id = t.transfer_account_id and ta.user_id = {userId}
                    left join public.categories c on c.id = t.category_id and c.user_id = {userId}
                    where t.user_id = {userId} and t.date >= {periodStart} and t.date <= {closingDate}
                      and ((t.account_id = {cardId} and t.type in ('expense', 'income'))
                           or (t.type = 'transfer' and t.transfer_account_id = {cardId}))
                    order by t.date desc, t.created_at desc
                    limit {MaxItems}
                    """).ToListAsync(ct);

                var totals = await db.Database.SqlQuery<TotalsRow>($"""
                    select coalesce(sum(case t.type when 'expense' then t.amount_cents
                                                    when 'income' then -t.amount_cents end)
                                    filter (where t.account_id = {cardId} and t.type in ('expense', 'income')), 0)::bigint
                             as "TotalCents",
                           coalesce(sum(t.amount_cents)
                                    filter (where t.type = 'transfer' and t.transfer_account_id = {cardId}), 0)::bigint
                             as "PaymentsCents"
                    from public.transactions t
                    where t.user_id = {userId} and t.date >= {periodStart} and t.date <= {closingDate}
                      and (t.account_id = {cardId} or t.transfer_account_id = {cardId})
                    """).SingleAsync(ct);

                var items = rows.Select(row => row.ToItem()).ToList();
                return new InvoicePeriod(
                    totals.TotalCents,
                    totals.PaymentsCents,
                    items.Where(item => item.Type != TransactionType.Transfer).ToList(),
                    items.Where(item => item.Type == TransactionType.Transfer).ToList());
            }, cancellationToken));

    private sealed class TotalsRow
    {
        public long TotalCents { get; set; }

        public long PaymentsCents { get; set; }
    }
}
