using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Statements;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.Persistence;

/// <summary>Spec 015. Tudo como o usuário da request (RLS) e filtrado pelo <c>userId</c> por cima.</summary>
internal sealed class StatementImportStore(UserDbSession session, ILogger<StatementImportStore> logger) : IStatementImportStore
{
    /// <summary>Descrições lembradas para a sugestão de categoria (RN6): as mais recentes primeiro.</summary>
    private const int MaxHints = 2000;

    public Task<Result<ImportReferences>> GetReferencesAsync(
        Guid userId, Guid accountId, IReadOnlyCollection<Guid> categoryIds, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "conferir conta e categorias da importação", () =>
            session.AsUserAsync(async (db, ct) =>
            {
                var accountFound = await db.Database.SqlQuery<int>($"""
                    select 1 as "Value" from public.accounts where id = {accountId} and user_id = {userId}
                    """).AnyAsync(ct);

                var ids = categoryIds.ToArray();
                var categories = ids.Length == 0
                    ? []
                    : await db.Database.SqlQuery<CategoryRow>($"""
                        select id as "Id", type::text as "Type" from public.categories
                        where user_id = {userId} and id = any({ids})
                        """).ToListAsync(ct);

                return new ImportReferences(
                    accountFound, categories.ToDictionary(c => c.Id, c => PgEnums.ToCategoryType(c.Type)));
            }, cancellationToken));

    public Task<Result<IReadOnlySet<string>>> FindImportedAsync(
        Guid userId, Guid accountId, IReadOnlyCollection<string> importIds, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync<IReadOnlySet<string>>(logger, "procurar movimentos já importados", async () =>
        {
            var ids = importIds.ToArray();
            var found = await session.AsUserAsync(
                (db, ct) => db.Database.SqlQuery<string>($"""
                    select import_id as "Value" from public.transactions
                    where user_id = {userId} and account_id = {accountId} and import_id = any({ids})
                    """).ToListAsync(ct),
                cancellationToken);
            return found.ToHashSet(StringComparer.Ordinal);
        });

    public Task<Result<IReadOnlyList<ExistingMovement>>> FindExistingAsync(
        Guid userId, Guid accountId, DateOnly firstDate, DateOnly lastDate, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync<IReadOnlyList<ExistingMovement>>(logger, "procurar transações parecidas", async () =>
        {
            var rows = await session.AsUserAsync(
                (db, ct) => db.Database.SqlQuery<MovementRow>($"""
                    select date as "Date", amount_cents as "AmountCents", type::text as "Type"
                    from public.transactions
                    where user_id = {userId} and account_id = {accountId} and type <> 'transfer'
                      and date between {firstDate} and {lastDate}
                    """).ToListAsync(ct),
                cancellationToken);
            return rows.Select(r => new ExistingMovement(r.Date, r.AmountCents, PgEnums.ToTransactionType(r.Type))).ToList();
        });

    public Task<Result<CategoryHints>> GetCategoryHintsAsync(Guid userId, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "sugerir categorias da importação", () =>
            session.AsUserAsync(async (db, ct) =>
            {
                // Mesma normalização do CategoryHints.Normalize: minúsculas e espaços repetidos viram um.
                var byDescription = await db.Database.SqlQuery<HintRow>($"""
                    select type::text as "Type", description as "Description", category_id as "CategoryId"
                    from (
                      select distinct on (type, regexp_replace(lower(btrim(description)), '\s+', ' ', 'g'))
                             type, regexp_replace(lower(btrim(description)), '\s+', ' ', 'g') as description,
                             category_id, date, created_at
                      from public.transactions
                      where user_id = {userId} and type <> 'transfer'
                        and category_id is not null and description is not null and btrim(description) <> ''
                      order by type, regexp_replace(lower(btrim(description)), '\s+', ' ', 'g'), date desc, created_at desc
                    ) latest
                    order by date desc, created_at desc
                    limit {MaxHints}
                    """).ToListAsync(ct);

                var lastByType = await db.Database.SqlQuery<HintRow>($"""
                    select distinct on (type) type::text as "Type", null::text as "Description", category_id as "CategoryId"
                    from public.transactions
                    where user_id = {userId} and type <> 'transfer' and category_id is not null
                    order by type, date desc, created_at desc
                    """).ToListAsync(ct);

                // TryAdd: se o SQL e o C# normalizarem um caractere raro de jeito diferente, duas linhas
                // podem dar a mesma chave; fica a primeira (a mais recente), sem derrubar a tela.
                var hints = new Dictionary<(TransactionType, string), Guid>();
                foreach (var h in byDescription)
                {
                    hints.TryAdd((PgEnums.ToTransactionType(h.Type), CategoryHints.Normalize(h.Description)), h.CategoryId);
                }

                return new CategoryHints(hints, lastByType.ToDictionary(h => PgEnums.ToTransactionType(h.Type), h => h.CategoryId));
            }, cancellationToken));

    public Task<Result<int>> ImportAsync(
        Guid userId, Guid accountId, IReadOnlyList<ImportRow> rows, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "importar extrato", () =>
        {
            // Um insert só, com unnest: 500 linhas não viram 500 idas ao banco. A transação do
            // AsUserAsync garante o tudo-ou-nada (RN7); o índice único, o "nunca duas vezes" (RN4).
            var ids = rows.Select(_ => Guid.NewGuid()).ToArray();
            var types = rows.Select(r => PgEnums.ToDb(r.Type)).ToArray();
            var amounts = rows.Select(r => r.AmountCents).ToArray();
            var dates = rows.Select(r => r.Date).ToArray();
            var descriptions = rows.Select(r => r.Description).ToArray();
            var categories = rows.Select(r => r.CategoryId).ToArray();
            var importIds = rows.Select(r => r.ImportId).ToArray();

            return session.AsUserAsync(
                (db, ct) => db.Database.ExecuteSqlAsync($"""
                    insert into public.transactions
                      (id, user_id, account_id, category_id, type, amount_cents, description, date, import_id)
                    select r.id, {userId}, {accountId}, r.category_id, r.type::public.transaction_type,
                           r.amount_cents, r.description, r.date, r.import_id
                    from unnest({ids}::uuid[], {types}::text[], {amounts}::bigint[], {dates}::date[],
                                {descriptions}::text[], {categories}::uuid[], {importIds}::text[])
                         as r(id, type, amount_cents, date, description, category_id, import_id)
                    on conflict (account_id, import_id) where import_id is not null do nothing
                    """, ct),
                cancellationToken);
        });

    private sealed record CategoryRow(Guid Id, string Type);

    private sealed record MovementRow(DateOnly Date, long AmountCents, string Type);

    private sealed record HintRow(string Type, string? Description, Guid CategoryId);
}
