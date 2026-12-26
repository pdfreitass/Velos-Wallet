using Microsoft.EntityFrameworkCore;
using Npgsql;
using Velos.Application.Common;
using Velos.Application.FixedItems;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// RN7: cada gravação prende a linha da conta fixa antes de olhar o mês. Dois toques, ou dois aparelhos, esperam
/// um pelo outro, e o segundo já vê o que o primeiro fez.
/// </summary>
internal sealed partial class FixedItemStore
{
    public Task<Result<FixedMonthChange>> SettleAsync(
        Guid userId, Guid itemId, DateOnly month, long amountCents, DateOnly paidOn, CancellationToken cancellationToken) =>
        ChangeMonthAsync("marcar conta fixa", userId, itemId, month, async (db, state, ct) =>
        {
            if (state.IsSettled)
            {
                return state.PaidCents == amountCents && state.PaidOn == paidOn ? FixedMonthChange.Done : FixedMonthChange.AlreadySettled;
            }

            if (!state.IsDue) return FixedMonthChange.NotDue;

            var transactionId = Guid.NewGuid();
            await db.Database.ExecuteSqlAsync($"""
                insert into public.transactions (id, user_id, account_id, category_id, type, amount_cents, description, date)
                select {transactionId}, i.user_id, i.account_id, i.category_id, i.type, {amountCents}, i.name, {paidOn}
                from public.fixed_items i where i.id = {itemId} and i.user_id = {userId}
                """, ct);
            await InsertMonthAsync(db, userId, itemId, month, transactionId, ct);
            return FixedMonthChange.Done;
        }, cancellationToken);

    public Task<Result<FixedMonthChange>> LinkAsync(
        Guid userId, Guid itemId, DateOnly month, Guid transactionId, CancellationToken cancellationToken) =>
        ChangeMonthAsync("ligar lançamento à conta fixa", userId, itemId, month, async (db, state, ct) =>
        {
            if (state.IsSettled)
            {
                return state.TransactionId == transactionId ? FixedMonthChange.Done : FixedMonthChange.AlreadySettled;
            }

            if (!state.IsDue) return FixedMonthChange.NotDue;

            // O mesmo filtro do ListUnlinkedAsync. O "for share" espera quem estiver mudando o tipo do lançamento e
            // confere de novo; ToListAsync porque o EF não pode embrulhar um SQL que prende linhas. Ligado ao mesmo tempo a outra conta fixa: o unique barra (abaixo).
            var available = await db.Database.SqlQuery<int>($"""
                select 1 as "Value" from public.transactions t
                where t.id = {transactionId} and t.user_id = {userId} and t.installment_group_id is null
                  and t.type = (select i.type from public.fixed_items i where i.id = {itemId} and i.user_id = {userId})
                  and not exists (
                    select 1 from public.fixed_item_months m where m.transaction_id = t.id and m.user_id = {userId})
                for share of t
                """).ToListAsync(ct);
            if (available.Count == 0) return FixedMonthChange.TransactionUnavailable;

            await InsertMonthAsync(db, userId, itemId, month, transactionId, ct);
            return FixedMonthChange.Done;
        }, cancellationToken);

    public Task<Result<FixedMonthChange>> SkipAsync(Guid userId, Guid itemId, DateOnly month, CancellationToken cancellationToken) =>
        ChangeMonthAsync("pular conta fixa", userId, itemId, month, async (db, state, ct) =>
        {
            if (state.IsSettled) return state.TransactionId is null ? FixedMonthChange.Done : FixedMonthChange.AlreadySettled;
            if (!state.IsDue) return FixedMonthChange.NotDue;

            await InsertMonthAsync(db, userId, itemId, month, null, ct);
            return FixedMonthChange.Done;
        }, cancellationToken);

    public Task<Result<FixedMonthChange>> UndoAsync(Guid userId, Guid itemId, DateOnly month, CancellationToken cancellationToken) =>
        ChangeMonthAsync("desfazer conta fixa", userId, itemId, month, async (db, _, ct) =>
        {
            await db.Database.ExecuteSqlAsync($"""
                delete from public.fixed_item_months where item_id = {itemId} and user_id = {userId} and month = {month}
                """, ct);
            return FixedMonthChange.Done;
        }, cancellationToken);

    private async Task<Result<FixedMonthChange>> ChangeMonthAsync(
        string operation, Guid userId, Guid itemId, DateOnly month,
        Func<VelosDbContext, MonthState, CancellationToken, Task<FixedMonthChange>> change, CancellationToken cancellationToken) =>
        await StoreGuard.RunAsync(
            logger, operation,
            () => session.AsUserAsync(async (db, ct) =>
            {
                // Uma instrução só para prender: a leitura do mês vem depois, e já vê o que quem esperámos gravou.
                var locked = await db.Database.SqlQuery<bool>($"""
                    select paused_at is null and starts_on <= {month} as "Value"
                    from public.fixed_items where id = {itemId} and user_id = {userId} for update
                    """).ToListAsync(ct);
                if (locked.Count == 0) return FixedMonthChange.NotFound;

                var record = await db.Database.SqlQuery<RecordRow>($"""
                    select m.transaction_id as "TransactionId", t.amount_cents as "PaidCents", t.date as "PaidOn"
                    from public.fixed_item_months m
                    left join public.transactions t on t.id = m.transaction_id and t.user_id = {userId}
                    where m.item_id = {itemId} and m.user_id = {userId} and m.month = {month}
                    """).SingleOrDefaultAsync(ct);
                var state = new MonthState(locked[0], record is not null, record?.TransactionId, record?.PaidCents, record?.PaidOn);
                return await change(db, state, ct);
            }, cancellationToken),
            exception => exception.SqlState == PostgresErrorCodes.UniqueViolation ? FixedItemErrors.TransactionUnavailable : null);

    private static Task<int> InsertMonthAsync(
        VelosDbContext db, Guid userId, Guid itemId, DateOnly month, Guid? transactionId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"""
            insert into public.fixed_item_months (item_id, user_id, month, transaction_id)
            values ({itemId}, {userId}, {month}, {transactionId})
            """, ct);

    /// <param name="IsDue">Não está pausada e já começou neste mês.</param>
    private sealed record MonthState(bool IsDue, bool IsSettled, Guid? TransactionId, long? PaidCents, DateOnly? PaidOn);

    private sealed class RecordRow
    {
        public Guid? TransactionId { get; set; }

        public long? PaidCents { get; set; }

        public DateOnly? PaidOn { get; set; }
    }
}
