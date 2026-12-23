using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Limits;

namespace Velos.Infrastructure.Persistence;

/// <summary>Limites por categoria (spec 029) pela sessão do usuário (RLS), com o filtro <c>user_id</c> além dela.</summary>
internal sealed class CategoryLimitStore(UserDbSession session, ILogger<CategoryLimitStore> logger) : ICategoryLimitStore
{
    public Task<Result<IReadOnlyList<CategoryLimitRow>>> ListAsync(
        Guid userId, DateOnly monthStart, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync<IReadOnlyList<CategoryLimitRow>>(logger, "limites por categoria", async () =>
        {
            // RN2: a mesma soma da category_spending, que o Início mostra (um teste compara os dois, CA3).
            // Direto na tabela para usar o índice (user_id, date): a view agrupa por mês e leria o histórico todo.
            var nextMonth = monthStart.AddMonths(1);
            var rows = await session.AsUserAsync(
                (db, ct) => db.Database.SqlQuery<LimitRow>($"""
                    select c.id as "CategoryId", c.name as "Name", c.color as "Color", c.icon as "Icon",
                           c.monthly_limit_cents as "LimitCents", coalesce(s.spent_cents, 0)::bigint as "SpentCents"
                    from public.categories c
                    left join (
                      select t.category_id, sum(t.amount_cents) as spent_cents
                      from public.transactions t
                      where t.user_id = {userId} and t.type = 'expense'
                        and t.date >= {monthStart} and t.date < {nextMonth}
                      group by t.category_id
                    ) s on s.category_id = c.id
                    where c.user_id = {userId} and c.type = 'expense'
                    """).ToListAsync(ct),
                cancellationToken);

            // RN4. A ordem alfabética pt-BR é a da lista de categorias (PgEnums.PtBr), não a do banco.
            return rows
                .Select(r => new CategoryLimitRow(r.CategoryId, r.Name, r.Color, r.Icon, r.LimitCents, r.SpentCents))
                .OrderBy(row => row.LimitCents is null)
                .ThenByDescending(row => row.LimitCents is { } limit ? (decimal)row.SpentCents / limit : 0)
                .ThenBy(row => row.Name, PgEnums.PtBr)
                .ToList();
        });

    public Task<Result<bool>> SetAsync(Guid userId, Guid categoryId, long? limitCents, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "gravar limite da categoria", async () =>
        {
            var rows = await session.AsUserAsync(
                (db, ct) => db.Database.ExecuteSqlAsync($"""
                    update public.categories set monthly_limit_cents = {limitCents}
                    where id = {categoryId} and user_id = {userId}
                    """, ct),
                cancellationToken);
            return rows == 1;
        });

    private sealed class LimitRow
    {
        public Guid CategoryId { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Color { get; set; } = string.Empty;

        public string Icon { get; set; } = string.Empty;

        public long? LimitCents { get; set; }

        public long SpentCents { get; set; }
    }
}
