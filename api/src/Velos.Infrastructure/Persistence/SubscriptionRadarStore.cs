using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Subscriptions;
using Velos.Domain.Subscriptions;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// Spec 027, o radar de assinaturas. Uma consulta: as despesas da janela, sem parcelas e com descrição (RN1),
/// com o texto normalizado e o nome limpo (RN8, <see cref="ChargeNameSql"/>); quem já passa na RN2 com o texto
/// idêntico fica assim, e só o resto é agrupado pelo nome limpo. A última cobrança de cada grupo (RN3) volta
/// pela chave primária. <c>groups</c> é <c>materialized</c> para o filtro do nome rodar só nos grupos que
/// passaram: sem isso o Postgres o adianta para todas as linhas (L78). A contagem e os totais por
/// <c>over ()</c>, antes do <c>limit</c> (RN7).
/// </summary>
internal sealed class SubscriptionRadarStore(UserDbSession session, ILogger<SubscriptionRadarStore> logger)
    : ISubscriptionRadarStore
{
    /// <summary>Uma tela não espera mais que isto; o estouro vira o 503 de sempre. Vale só nesta transação.</summary>
    private const string MaxQueryTime = "10s";

    public Task<Result<RecurringExpenses>> FindRecurringAsync(
        Guid userId, RecurringWindow window, int maxItems, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "procurar assinaturas", async () =>
        {
            const int minMonths = RecurringExpenseRules.MinMonths;
            const int maxVariation = RecurringExpenseRules.MaxVariationPercent;
            const int daysBefore = RecurringExpenseRules.PostingDelayDays;
            const int daysAfter = RecurringExpenseRules.PostingAdvanceDays;
            var bankWords = BankDescription.BankWords.ToArray();
            var rows = await session.AsUserAsync(
                async (db, ct) =>
                {
                    await db.Database.ExecuteSqlAsync($"select set_config('statement_timeout', {MaxQueryTime}, true)", ct);
                    return await db.Database.SqlQuery<RadarRow>($"""
                    with days as (
                      select d::date as date, array_agg(to_char(d - k * interval '1 day', 'DD/MM')) as near
                      from generate_series({window.From}::date, {window.Until}::date, interval '1 day') d,
                           generate_series(-{daysAfter}, {daysBefore}) k
                      group by d
                    ),
                    charges as (
                      select t.id, t.amount_cents, t.date, t.created_at, n.text,
                             1 << (extract(month from age(date_trunc('month', t.date), {window.From}::date))::int) as month,
                             btrim(regexp_replace(
                               case when substring(c.text from {ChargeNameSql.DayMonth}) = any(days.near)
                                    then replace(c.text, substring(c.text from {ChargeNameSql.DayMonth}), ' ')
                                    else c.text end, '\s+', ' ', 'g')) as name
                      from public.transactions t
                      join days on days.date = t.date
                      cross join lateral (select lower(regexp_replace(btrim(t.description), '\s+', ' ', 'g')) as text offset 0) n
                      cross join lateral (select regexp_replace(n.text, {ChargeNameSql.Noise}, ' ', 'g') as text offset 0) c
                      where t.user_id = {userId} and t.type = 'expense' and t.installment_group_id is null
                        and t.description is not null and btrim(t.description) <> ''
                        and t.date between {window.From} and {window.Until}
                    ),
                    judged as (
                      select *, bit_count((bit_or(month) over same)::bit(6)) >= {minMonths}
                                and count(*) over same <= bit_count((bit_or(month) over same)::bit(6)) + 1
                                and max(amount_cents) over same * 100 <= min(amount_cents) over same * (100 + {maxVariation})
                                and max(date) over same >= {window.ActiveSince} as same_text
                      from charges
                      window same as (partition by text)
                    ),
                    groups as materialized (
                      select same_text, case when same_text then text else name end as key, bit_count(bit_or(month)::bit(6))::int as months,
                             (array_agg(id order by date desc, created_at desc, id desc))[1] as last_id
                      from judged
                      group by 1, 2
                      having bit_count(bit_or(month)::bit(6)) >= {minMonths}
                         and count(*) <= bit_count(bit_or(month)::bit(6)) + 1
                         and max(amount_cents) * 100 <= min(amount_cents) * (100 + {maxVariation})
                         and max(date) >= {window.ActiveSince}
                    ),
                    latest as (
                      select g.months, btrim(t.description) as description, t.amount_cents, t.date, t.category_id, t.account_id
                      from groups g
                      join public.transactions t on t.id = g.last_id and t.user_id = {userId}
                      where g.same_text
                         or (select sum(length(word)) from regexp_split_to_table(g.key, {ChargeNameSql.NotLetters}) word
                             where word <> all({bankWords})) >= {BankDescription.MinNameLetters}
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
                    """).ToListAsync(ct);
                },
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
