using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Subscriptions;
using Velos.Domain.Subscriptions;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// Spec 027, o radar de assinaturas. Uma consulta: as despesas da janela pelo índice (user_id, date), sem
/// parcelas e com descrição (RN1); os grupos pela descrição normalizada que passam na RN2; a última
/// cobrança de cada um (RN3), que já leva os meses do grupo (um segundo join entre CTEs ficava quadrático
/// com a estatística velha, L76); a contagem e os totais por <c>over ()</c>, antes do <c>limit</c> (RN7).
/// </summary>
internal sealed class SubscriptionRadarStore(UserDbSession session, ILogger<SubscriptionRadarStore> logger)
    : ISubscriptionRadarStore
{
    public Task<Result<RecurringExpenses>> FindRecurringAsync(
        Guid userId, RecurringWindow window, int maxItems, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "procurar assinaturas", async () =>
        {
            const int minMonths = RecurringExpenseRules.MinMonths;
            const int maxVariation = RecurringExpenseRules.MaxVariationPercent;
            var rows = await session.AsUserAsync(
                (db, ct) => db.Database.SqlQuery<RadarRow>($"""
                    with charges as (
                      select t.id, lower(regexp_replace(btrim(t.description), '\s+', ' ', 'g')) as key,
                             btrim(t.description) as description, t.amount_cents, t.date, t.created_at,
                             t.category_id, t.account_id, date_trunc('month', t.date) as month
                      from public.transactions t
                      where t.user_id = {userId} and t.type = 'expense' and t.installment_group_id is null
                        and t.description is not null and btrim(t.description) <> ''
                        and t.date between {window.From} and {window.Until}
                    ),
                    groups as (
                      select key, count(distinct month)::int as months
                      from charges
                      group by key
                      having count(distinct month) >= {minMonths}
                         and count(*) <= count(distinct month) + 1
                         and max(amount_cents) * 100 <= min(amount_cents) * (100 + {maxVariation})
                         and max(date) >= {window.ActiveSince}
                    ),
                    latest as (
                      select distinct on (c.key) g.months, c.description, c.amount_cents, c.date, c.category_id, c.account_id
                      from charges c
                      join groups g on g.key = c.key
                      order by c.key, c.date desc, c.created_at desc, c.id desc
                    )
                    select l.description as "Description", cat.name as "CategoryName", a.name as "AccountName",
                           l.amount_cents as "AmountCents", (l.amount_cents * 12)::bigint as "YearlyCents",
                           l.date as "LastDate", l.months as "Months",
                           (count(*) over ())::int as "TotalCount",
                           (sum(l.amount_cents) over ())::bigint as "MonthlyTotalCents",
                           (sum(l.amount_cents) over () * 12)::bigint as "YearlyTotalCents"
                    from latest l
                    left join public.categories cat on cat.id = l.category_id and cat.user_id = {userId}
                    left join public.accounts a on a.id = l.account_id and a.user_id = {userId}
                    order by l.amount_cents desc, l.description
                    limit {maxItems}
                    """).ToListAsync(ct),
                cancellationToken);

            var items = rows
                .Select(r => new RecurringExpense(r.Description, r.CategoryName, r.AccountName, r.AmountCents, r.YearlyCents, r.LastDate, r.Months))
                .ToList();
            return rows.Count == 0
                ? new RecurringExpenses(items, 0, 0, 0)
                : new RecurringExpenses(items, rows[0].TotalCount, rows[0].MonthlyTotalCents, rows[0].YearlyTotalCents);
        });

    private sealed class RadarRow
    {
        public string Description { get; set; } = "";

        public string? CategoryName { get; set; }

        public string? AccountName { get; set; }

        public long AmountCents { get; set; }

        public long YearlyCents { get; set; }

        public DateOnly LastDate { get; set; }

        public int Months { get; set; }

        public int TotalCount { get; set; }

        public long MonthlyTotalCents { get; set; }

        public long YearlyTotalCents { get; set; }
    }
}
