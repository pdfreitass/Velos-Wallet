using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.FixedItems;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// Contas fixas (spec 030) pela sessão do usuário (RLS), com o filtro <c>user_id</c> além dela. Tudo o que mexe
/// num mês está em FixedItemStore.Months.cs.
/// </summary>
internal sealed partial class FixedItemStore(UserDbSession session, ILogger<FixedItemStore> logger) : IFixedItemStore
{
    /// <summary>Teto defensivo do que se compara com as contas fixas (uns três meses de lançamentos).</summary>
    private const int MaxUnlinked = 2000;

    public Task<Result<FixedItemsOfMonth>> GetMonthAsync(Guid userId, DateOnly month, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "contas fixas do mês", () =>
            session.AsUserAsync(async (db, ct) =>
            {
                var previous = month.AddMonths(-1);
                var rows = await db.Database.SqlQuery<ItemRow>($"""
                    select i.id as "Id", i.type::text as "Type", i.name as "Name", i.amount_cents as "AmountCents",
                           i.due_day::int as "DueDay", i.starts_on as "StartsOn", i.paused_at is not null as "IsPaused",
                           a.name as "AccountName", c.name as "CategoryName", c.color as "CategoryColor", c.icon as "CategoryIcon",
                           m.item_id is not null as "IsSettled", p.item_id is not null as "PreviousIsSettled",
                           t.id as "TransactionId", t.amount_cents as "PaidCents", t.date as "PaidOn"
                    from public.fixed_items i
                    join public.accounts a on a.id = i.account_id and a.user_id = {userId}
                    left join public.categories c on c.id = i.category_id and c.user_id = {userId}
                    left join public.fixed_item_months m on m.item_id = i.id and m.month = {month} and m.user_id = {userId}
                    left join public.fixed_item_months p on p.item_id = i.id and p.month = {previous} and p.user_id = {userId}
                    left join public.transactions t on t.id = m.transaction_id and t.user_id = {userId}
                    where i.user_id = {userId}
                    order by i.due_day, i.created_at
                    """).ToListAsync(ct);

                // RN8: a mesma regra de "vale neste mês" do GetFixedMonthHandler; a soma é do banco (ADR 0006).
                var totals = await db.Database.SqlQuery<TotalsRow>($"""
                    select coalesce(sum(i.amount_cents) filter (where i.type = 'expense'), 0)::bigint as "ToPayCents",
                           coalesce(sum(i.amount_cents) filter (where i.type = 'income'), 0)::bigint as "ToReceiveCents"
                    from public.fixed_items i
                    where i.user_id = {userId} and i.paused_at is null and i.starts_on <= {month}
                      and not exists (
                        select 1 from public.fixed_item_months m
                        where m.item_id = i.id and m.month = {month} and m.user_id = {userId})
                    """).SingleAsync(ct);

                return new FixedItemsOfMonth(rows.Select(row => row.ToModel()).ToList(), totals.ToPayCents, totals.ToReceiveCents);
            }, cancellationToken));

    public Task<Result<IReadOnlyList<UnlinkedTransaction>>> ListUnlinkedAsync(
        Guid userId, DateOnly from, DateOnly until, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync<IReadOnlyList<UnlinkedTransaction>>(logger, "lançamentos sem conta fixa", async () =>
        {
            var rows = await session.AsUserAsync(
                (db, ct) => db.Database.SqlQuery<UnlinkedRow>($"""
                    select t.id as "Id", t.type::text as "Type", t.amount_cents as "AmountCents", t.date as "Date",
                           t.description as "Description", a.name as "AccountName", c.name as "CategoryName"
                    from public.transactions t
                    join public.accounts a on a.id = t.account_id and a.user_id = {userId}
                    left join public.categories c on c.id = t.category_id and c.user_id = {userId}
                    where t.user_id = {userId} and t.date between {from} and {until}
                      and t.type <> 'transfer' and t.installment_group_id is null
                      and not exists (
                        select 1 from public.fixed_item_months m where m.transaction_id = t.id and m.user_id = {userId})
                    order by t.date desc, t.created_at desc
                    limit {MaxUnlinked}
                    """).ToListAsync(ct),
                cancellationToken);
            return rows
                .Select(r => new UnlinkedTransaction(
                    r.Id, PgEnums.ToTransactionType(r.Type), r.AmountCents, r.Date, r.Description, r.AccountName, r.CategoryName))
                .ToList();
        });

    public Task<Result<FixedItemDetail?>> GetAsync(Guid userId, Guid itemId, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "abrir conta fixa", async () =>
        {
            var row = await session.AsUserAsync(
                (db, ct) => db.Database.SqlQuery<DetailRow>($"""
                    select id as "Id", type::text as "Type", name as "Name", amount_cents as "AmountCents", due_day::int as "DueDay",
                           account_id as "AccountId", category_id as "CategoryId", starts_on as "StartsOn",
                           paused_at is not null as "IsPaused"
                    from public.fixed_items where id = {itemId} and user_id = {userId}
                    """).SingleOrDefaultAsync(ct),
                cancellationToken);
            return row is null
                ? null
                : new FixedItemDetail(
                    row.Id, PgEnums.ToTransactionType(row.Type), row.Name, row.AmountCents, row.DueDay, row.AccountId, row.CategoryId,
                    row.StartsOn, row.IsPaused);
        });

    public Task<Result<Guid>> CreateAsync(
        Guid userId, TransactionType type, FixedItemData data, DateOnly startsOn, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "criar conta fixa", async () =>
        {
            var id = Guid.NewGuid();
            var dbType = PgEnums.ToDb(type);
            await session.AsUserAsync(
                (db, ct) => db.Database.ExecuteSqlAsync($"""
                    insert into public.fixed_items (id, user_id, type, name, amount_cents, due_day, account_id, category_id, starts_on)
                    values ({id}, {userId}, {dbType}::public.transaction_type, {data.Name}, {data.AmountCents}, {data.DueDay},
                            {data.AccountId}, {data.CategoryId}, {startsOn})
                    """, ct),
                cancellationToken);
            return id;
        });

    public Task<Result<bool>> UpdateAsync(Guid userId, Guid itemId, FixedItemData data, CancellationToken cancellationToken) =>
        ChangeItemAsync("editar conta fixa", $"""
            update public.fixed_items
            set name = {data.Name}, amount_cents = {data.AmountCents}, due_day = {data.DueDay},
                account_id = {data.AccountId}, category_id = {data.CategoryId}
            where id = {itemId} and user_id = {userId}
            """, cancellationToken);

    public Task<Result<bool>> PauseAsync(Guid userId, Guid itemId, CancellationToken cancellationToken) =>
        ChangeItemAsync("pausar conta fixa", $"""
            update public.fixed_items set paused_at = coalesce(paused_at, now())
            where id = {itemId} and user_id = {userId}
            """, cancellationToken);

    // Sem pausa, starts_on fica: um segundo toque não pode adiar a conta fixa.
    public Task<Result<bool>> ResumeAsync(Guid userId, Guid itemId, DateOnly startsOn, CancellationToken cancellationToken) =>
        ChangeItemAsync("retomar conta fixa", $"""
            update public.fixed_items
            set starts_on = case when paused_at is null then starts_on else greatest(starts_on, {startsOn}) end, paused_at = null
            where id = {itemId} and user_id = {userId}
            """, cancellationToken);

    public Task<Result<bool>> DeleteAsync(Guid userId, Guid itemId, CancellationToken cancellationToken) =>
        ChangeItemAsync(
            "excluir conta fixa", $"delete from public.fixed_items where id = {itemId} and user_id = {userId}", cancellationToken);

    /// <summary>O <see cref="FormattableString"/> vai parametrizado para o banco (ExecuteSqlAsync).</summary>
    private Task<Result<bool>> ChangeItemAsync(string operation, FormattableString sql, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, operation, async () =>
            await session.AsUserAsync((db, ct) => db.Database.ExecuteSqlAsync(sql, ct), cancellationToken) == 1);
}
