using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Transactions;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// Transações pela sessão do usuário (RLS). Toda query filtra <c>user_id = {userId}</c> além da RLS,
/// inclusive nos joins (primeira barreira contra IDOR). Totais lidos da view, soma no SQL (ADR 0006).
/// </summary>
internal sealed class TransactionStore(UserDbSession session, ILogger<TransactionStore> logger) : ITransactionStore
{
    /// <summary>Teto defensivo da lista do mês (sem paginação no MVP; o mês é a página).</summary>
    private const int MaxMonthItems = 2000;

    public Task<Result<IReadOnlyList<TransactionListItem>>> ListMonthAsync(
        Guid userId, DateOnly monthStart, Guid? categoryId, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync<IReadOnlyList<TransactionListItem>>(logger, "listar transações", async () =>
        {
            var monthEnd = monthStart.AddMonths(1);
            // O "::uuid" dá tipo ao parâmetro quando o filtro vem nulo. Os joins também filtram pelo usuário.
            var rows = await session.AsUserAsync(
                (db, ct) => db.Database.SqlQuery<TransactionListRow>($"""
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
                    where t.user_id = {userId} and t.date >= {monthStart} and t.date < {monthEnd}
                      and ({categoryId}::uuid is null or t.category_id = {categoryId}::uuid)
                    order by t.date desc, t.created_at desc
                    limit {MaxMonthItems}
                    """).ToListAsync(ct),
                cancellationToken);
            return rows.Select(row => row.ToItem()).ToList();
        });

    public Task<Result<MonthTotals>> GetMonthTotalsAsync(Guid userId, DateOnly monthStart, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "totais do mês", async () =>
        {
            var row = await session.AsUserAsync(
                (db, ct) => db.Database.SqlQuery<TotalsRow>($"""
                    select income_cents as "IncomeCents", expense_cents as "ExpenseCents"
                    from public.monthly_summary where user_id = {userId} and month = {monthStart}
                    """).SingleOrDefaultAsync(ct),
                cancellationToken);
            return row is null ? new MonthTotals(0, 0) : new MonthTotals(row.IncomeCents, row.ExpenseCents);
        });

    public Task<Result<TransactionDetail?>> GetAsync(Guid userId, Guid transactionId, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "abrir transação", async () =>
        {
            var row = await session.AsUserAsync(
                (db, ct) => db.Database.SqlQuery<DetailRow>($"""
                    select t.id as "Id", t.type::text as "Type",
                           coalesce(g.total_cents, t.amount_cents) as "AmountCents", coalesce(g.purchase_date, t.date) as "Date",
                           t.description as "Description", t.account_id as "AccountId",
                           t.transfer_account_id as "TransferAccountId", t.category_id as "CategoryId",
                           t.installment_count::int as "InstallmentCount"
                    from public.transactions t
                    -- Spec 016, RN8: numa parcela, o formulário abre a compra inteira (total e data da 1ª).
                    left join lateral (
                      select sum(p.amount_cents)::bigint as total_cents, min(p.date) as purchase_date
                      from public.transactions p
                      where p.user_id = {userId} and p.installment_group_id = t.installment_group_id
                    ) g on t.installment_group_id is not null
                    where t.id = {transactionId} and t.user_id = {userId}
                    """).SingleOrDefaultAsync(ct),
                cancellationToken);
            return row?.ToDetail();
        });

    public Task<Result<TransactionReferences>> GetReferencesAsync(
        Guid userId, Guid accountId, Guid? transferAccountId, Guid? categoryId, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "conferir referências da transação", () =>
            session.AsUserAsync(async (db, ct) =>
            {
                var accountType = await db.Database.SqlQuery<string>($"""
                    select type::text as "Value" from public.accounts where id = {accountId} and user_id = {userId}
                    """).SingleOrDefaultAsync(ct);
                var accountFound = accountType is not null;
                var transferFound = transferAccountId is { } target && await AccountExistsAsync(db, userId, target, ct);

                string? categoryType = null;
                if (categoryId is { } category)
                {
                    categoryType = await db.Database.SqlQuery<string>($"""
                        select type::text as "Value" from public.categories where id = {category} and user_id = {userId}
                        """).SingleOrDefaultAsync(ct);
                }

                return new TransactionReferences(
                    accountFound,
                    transferFound,
                    categoryType is null ? null : PgEnums.ToCategoryType(categoryType),
                    accountType is null ? null : PgEnums.ToAccountType(accountType));
            }, cancellationToken));

    public Task<Result<Guid>> CreateAsync(Guid userId, TransactionData data, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "criar transação", async () =>
        {
            // Id gerado aqui: "insert ... returning" não pode ser composto pelo SqlQuery do EF.
            var id = Guid.NewGuid();
            await session.AsUserAsync(
                async (db, ct) =>
                {
                    await InsertAsync(db, userId, id, data, ct);
                    return 0;
                },
                cancellationToken);
            return id;
        });

    public async Task<Result<Guid>> CreateOnceAsync(
        Guid userId, Guid requestId, TransactionData data, CancellationToken cancellationToken)
    {
        var created = await StoreGuard.RunAsync(logger, "criar transação", () =>
            session.AsUserAsync<bool>(
                async (db, ct) =>
                {
                    // Duas requests com o mesmo id ao mesmo tempo esperam uma pela outra; a segunda
                    // já enxerga a linha da primeira e não grava de novo. O lock vale até o fim da
                    // transação do AsUserAsync.
                    var lockKey = "tx:" + requestId.ToString("D");
                    await db.Database.ExecuteSqlAsync(
                        $"select pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", ct);

                    var stored = await db.Database.SqlQuery<StoredHead>($"""
                        select account_id as "AccountId", type::text as "Type", amount_cents as "AmountCents", date as "Date"
                        from public.transactions where id = {requestId} and user_id = {userId}
                        """).SingleOrDefaultAsync(ct);
                    if (stored is null)
                    {
                        // Id de outra pessoa (só por acaso: é um UUID aleatório) cai na chave primária
                        // e vira 409, sem revelar nada além disso.
                        await InsertAsync(db, userId, requestId, data, ct);
                        return true;
                    }

                    // Repetição de verdade só se é o mesmo lançamento (spec 021): a 1ª linha do plano.
                    var plan = InstallmentPlan.For(data);
                    return stored.AccountId == data.AccountId
                        && stored.Type == PgEnums.ToDb(data.Type)
                        && stored.AmountCents == plan.Amounts[0]
                        && stored.Date == plan.Dates[0];
                },
                cancellationToken));

        if (!created.IsSuccess)
        {
            return Result.Failure<Guid>(created.Error!);
        }

        return created.Value ? Result.Success(requestId) : Result.Failure<Guid>(TransactionErrors.IdempotencyMismatch);
    }

    /// <summary>O que identifica a 1ª linha de um lançamento já gravado, para conferir a repetição.</summary>
    private sealed class StoredHead
    {
        public Guid AccountId { get; set; }

        public string Type { get; set; } = "";

        public long AmountCents { get; set; }

        public DateOnly Date { get; set; }
    }

    public Task<Result<bool>> UpdateAsync(Guid userId, Guid transactionId, TransactionData data, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "editar transação", () =>
            session.AsUserAsync(async (db, ct) =>
            {
                // Spec 016, RN8: as outras parcelas da compra saem; esta linha vira a parcela 1 (ou a
                // compra à vista) e as seguintes entram de novo. Tudo na transação do AsUserAsync.
                await db.Database.ExecuteSqlAsync($"""
                    delete from public.transactions
                    where user_id = {userId} and id <> {transactionId}
                      and installment_group_id = (
                        select installment_group_id from public.transactions where id = {transactionId} and user_id = {userId})
                    """, ct);

                var plan = InstallmentPlan.For(data);
                var type = PgEnums.ToDb(data.Type);
                var rows = await db.Database.ExecuteSqlAsync($"""
                    update public.transactions
                    set type = {type}::public.transaction_type, amount_cents = {plan.Amounts[0]},
                        date = {plan.Dates[0]}, description = {data.Description}, account_id = {data.AccountId},
                        transfer_account_id = {data.TransferAccountId}, category_id = {data.CategoryId},
                        installment_group_id = {plan.GroupId}, installment_number = {plan.Numbers[0]},
                        installment_count = {plan.Count}
                    where id = {transactionId} and user_id = {userId}
                    """, ct);
                if (rows != 1) return false;

                await InsertParcelsAsync(db, userId, data, plan, from: 1, ct);
                return true;
            }, cancellationToken));

    public Task<Result<bool>> DeleteAsync(Guid userId, Guid transactionId, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "excluir transação", async () =>
        {
            // Spec 016, RN8: numa parcela, a compra inteira. Sem grupo, a subquery dá null e só a linha sai.
            var rows = await session.AsUserAsync(
                (db, ct) => db.Database.ExecuteSqlAsync($"""
                    delete from public.transactions
                    where user_id = {userId}
                      and (id = {transactionId}
                           or installment_group_id = (
                             select installment_group_id from public.transactions where id = {transactionId} and user_id = {userId}))
                    """, ct),
                cancellationToken);
            return rows >= 1;
        });

    /// <summary>A linha <paramref name="id"/> e, numa compra parcelada, as parcelas seguintes.</summary>
    private static async Task InsertAsync(VelosDbContext db, Guid userId, Guid id, TransactionData data, CancellationToken ct)
    {
        var plan = InstallmentPlan.For(data);
        var type = PgEnums.ToDb(data.Type);
        await db.Database.ExecuteSqlAsync($"""
            insert into public.transactions
              (id, user_id, account_id, category_id, type, amount_cents, description, date, transfer_account_id,
               installment_group_id, installment_number, installment_count)
            values ({id}, {userId}, {data.AccountId}, {data.CategoryId}, {type}::public.transaction_type,
                    {plan.Amounts[0]}, {data.Description}, {plan.Dates[0]}, {data.TransferAccountId},
                    {plan.GroupId}, {plan.Numbers[0]}, {plan.Count})
            """, ct);
        await InsertParcelsAsync(db, userId, data, plan, from: 1, ct);
    }

    /// <summary>As parcelas de índice <paramref name="from"/> em diante, num insert só (unnest).</summary>
    private static Task InsertParcelsAsync(
        VelosDbContext db, Guid userId, TransactionData data, InstallmentPlan plan, int from, CancellationToken ct)
    {
        if (plan.Amounts.Count <= from) return Task.CompletedTask;

        var ids = plan.Amounts.Skip(from).Select(_ => Guid.NewGuid()).ToArray();
        var amounts = plan.Amounts.Skip(from).ToArray();
        var dates = plan.Dates.Skip(from).ToArray();
        var numbers = plan.Numbers.Skip(from).Select(n => n!.Value).ToArray();
        return db.Database.ExecuteSqlAsync($"""
            insert into public.transactions
              (id, user_id, account_id, category_id, type, amount_cents, description, date,
               installment_group_id, installment_number, installment_count)
            select p.id, {userId}, {data.AccountId}, {data.CategoryId}, 'expense'::public.transaction_type,
                   p.amount_cents, {data.Description}, p.date, {plan.GroupId}, p.number, {plan.Count}
            from unnest({ids}::uuid[], {amounts}::bigint[], {dates}::date[], {numbers}::smallint[])
                 as p(id, amount_cents, date, number)
            """, ct);
    }

    /// <summary>
    /// Os valores, datas e números de cada linha (spec 016, RN5 e RN6). À vista: uma linha só, sem grupo.
    /// </summary>
    private sealed record InstallmentPlan(
        Guid? GroupId, int? Count, IReadOnlyList<long> Amounts, IReadOnlyList<DateOnly> Dates, IReadOnlyList<int?> Numbers)
    {
        public static InstallmentPlan For(TransactionData data)
        {
            if (data.InstallmentCount is not { } count) return new(null, null, [data.AmountCents], [data.Date], [null]);

            return new(
                Guid.NewGuid(),
                count,
                Installments.Split(data.AmountCents, count),
                Installments.Dates(data.Date, count),
                Enumerable.Range(1, count).Select(n => (int?)n).ToList());
        }
    }

    private static Task<bool> AccountExistsAsync(VelosDbContext db, Guid userId, Guid accountId, CancellationToken ct) =>
        db.Database.SqlQuery<int>($"""
            select 1 as "Value" from public.accounts where id = {accountId} and user_id = {userId}
            """).AnyAsync(ct);

    private sealed class TotalsRow
    {
        public long IncomeCents { get; set; }

        public long ExpenseCents { get; set; }
    }

    private sealed class DetailRow
    {
        public Guid Id { get; set; }

        public string Type { get; set; } = string.Empty;

        public long AmountCents { get; set; }

        public DateOnly Date { get; set; }

        public string? Description { get; set; }

        public Guid AccountId { get; set; }

        public Guid? TransferAccountId { get; set; }

        public Guid? CategoryId { get; set; }

        public int? InstallmentCount { get; set; }

        public TransactionDetail ToDetail() => new(
            Id, PgEnums.ToTransactionType(Type), AmountCents, Date, Description, AccountId, TransferAccountId, CategoryId,
            InstallmentCount);
    }
}
