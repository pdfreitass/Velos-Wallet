using Microsoft.EntityFrameworkCore;
using Velos.Application.Cards;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// As linhas de uma fatura (spec 016, RN10; spec 025, RN1), lidas dentro de uma sessão do usuário que o
/// <see cref="InvoiceStore"/> abre. Toda query filtra <c>user_id = {userId}</c> além da RLS, inclusive
/// nos joins.
/// </summary>
internal static class InvoiceLinesQuery
{
    /// <summary>Teto defensivo das compras e estornos, como a lista do mês.</summary>
    public const int MaxItems = 2000;

    /// <summary>
    /// Teto próprio dos pagamentos: eles vêm depois das compras na data e, num teto comum, as escondiam
    /// (revisão security da spec 025).
    /// </summary>
    public const int MaxPayments = 500;

    /// <summary>
    /// Compras e estornos do cartão no período e, à parte, os pagamentos desta fatura (spec 025, RN1): as
    /// transferências PARA o cartão depois do fechamento, até o fechamento seguinte. Cada grupo com o seu
    /// teto (os dois param cedo pelo índice <c>(user_id, date desc)</c>); os joins uma vez só.
    /// </summary>
    public static async Task<InvoiceLines> ReadAsync(
        VelosDbContext db, Guid userId, Guid cardId, Window window, CancellationToken ct)
    {
        var rows = await db.Database.SqlQuery<TransactionListRow>($"""
            with picked as (
                (select t.id from public.transactions t
                 where t.user_id = {userId} and t.account_id = {cardId} and t.type in ('expense', 'income')
                   and t.date >= {window.PeriodStart} and t.date <= {window.ClosingDate}
                 order by t.date desc, t.created_at desc
                 limit {MaxItems})
                union all
                (select t.id from public.transactions t
                 where t.user_id = {userId} and t.type = 'transfer' and t.transfer_account_id = {cardId}
                   and t.date >= {window.PaymentsStart} and t.date <= {window.NextClosingDate}
                 order by t.date desc, t.created_at desc
                 limit {MaxPayments})
            )
            select t.id as "Id", t.type::text as "Type", t.amount_cents as "AmountCents", t.date as "Date",
                   t.description as "Description",
                   a.id as "AccountId", a.name as "AccountName",
                   ta.id as "TransferAccountId", ta.name as "TransferAccountName",
                   c.id as "CategoryId", c.name as "CategoryName", c.color as "CategoryColor", c.icon as "CategoryIcon",
                   t.installment_number::int as "InstallmentNumber", t.installment_count::int as "InstallmentCount"
            from picked p
            join public.transactions t on t.id = p.id and t.user_id = {userId}
            join public.accounts a on a.id = t.account_id and a.user_id = {userId}
            left join public.accounts ta on ta.id = t.transfer_account_id and ta.user_id = {userId}
            left join public.categories c on c.id = t.category_id and c.user_id = {userId}
            order by t.date desc, t.created_at desc
            """).ToListAsync(ct);

        var items = rows.Select(row => row.ToItem()).ToList();
        return new InvoiceLines(
            items.Where(item => item.Type != TransactionType.Transfer).ToList(),
            items.Where(item => item.Type == TransactionType.Transfer).ToList());
    }

    /// <summary>O período da fatura e a janela dos pagamentos dela (spec 025, RN1).</summary>
    public sealed record Window(DateOnly PeriodStart, DateOnly ClosingDate, DateOnly PaymentsStart, DateOnly NextClosingDate)
    {
        public static Window Of(DateOnly periodStart, DateOnly closingDate, DateOnly nextClosingDate)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(periodStart, closingDate);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(nextClosingDate, closingDate);
            return new Window(periodStart, closingDate, closingDate.AddDays(1), nextClosingDate);
        }
    }
}
