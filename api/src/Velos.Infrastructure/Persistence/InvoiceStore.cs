using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Velos.Application.Abstractions;
using Velos.Application.Cards;
using Velos.Application.Common;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// O período de uma fatura (spec 016, RN10) pela sessão do usuário (RLS). Toda query filtra
/// <c>user_id = {userId}</c> além da RLS, inclusive nos joins. Somas no SQL.
/// </summary>
internal sealed class InvoiceStore(UserDbSession session, ILogger<InvoiceStore> logger) : IInvoiceStore
{
    public Task<Result<InvoicePeriod>> GetPeriodAsync(
        Guid userId, Guid cardId, DateOnly periodStart, DateOnly closingDate, DateOnly nextClosingDate,
        CancellationToken cancellationToken)
    {
        var window = InvoiceLinesQuery.Window.Of(periodStart, closingDate, nextClosingDate);
        return StoreGuard.RunAsync(logger, "abrir fatura", () =>
            session.AsUserAsync(async (db, ct) =>
            {
                var lines = await InvoiceLinesQuery.ReadAsync(db, userId, cardId, window, ct);

                // A mesma soma do bloco "Faturas" do Início (spec 023, RN7; spec 025, CA5): o total deste
                // período e os pagamentos do seguinte, numa consulta. Tela e bloco nunca divergem.
                var totals = await SumAsync(
                    db,
                    userId,
                    [new InvoicePeriodKey(cardId, periodStart, closingDate), new InvoicePeriodKey(cardId, window.PaymentsStart, nextClosingDate)],
                    ct);

                return new InvoicePeriod(totals[0].TotalCents, totals[1].PaymentsCents, lines.Items, lines.Payments);
            }, cancellationToken));
    }

    public Task<Result<InvoiceLines>> GetLinesAsync(
        Guid userId, Guid cardId, DateOnly periodStart, DateOnly closingDate, DateOnly nextClosingDate,
        CancellationToken cancellationToken)
    {
        var window = InvoiceLinesQuery.Window.Of(periodStart, closingDate, nextClosingDate);
        return StoreGuard.RunAsync(logger, "abrir fatura", () =>
            session.AsUserAsync((db, ct) => InvoiceLinesQuery.ReadAsync(db, userId, cardId, window, ct), cancellationToken));
    }

    public Task<Result<IReadOnlyList<InvoicePeriodTotals>>> GetTotalsAsync(
        Guid userId, IReadOnlyList<InvoicePeriodKey> periods, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(periods);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(periods.Count, IInvoiceStore.MaxTotalsPeriods);
        if (periods.Count == 0) return Task.FromResult(Result.Success<IReadOnlyList<InvoicePeriodTotals>>([]));

        return StoreGuard.RunAsync(logger, "somar faturas", () =>
            session.AsUserAsync((db, ct) => SumAsync(db, userId, periods, ct), cancellationToken));
    }

    /// <summary>
    /// Spec 025, RN9. A mesma conta do saldo (<c>account_balances</c>) até o fechamento, sem as compras e
    /// os estornos desta fatura. Cartão que não é da pessoa: nenhuma linha, zero.
    /// </summary>
    public Task<Result<long>> GetPreviousDebtAsync(
        Guid userId, Guid cardId, DateOnly periodStart, DateOnly closingDate, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "somar a dívida anterior do cartão", () =>
            session.AsUserAsync((db, ct) => db.Database.SqlQuery<long>($"""
                select greatest(
                         -a.initial_balance_cents
                         + coalesce((select sum(case t.type when 'income' then -t.amount_cents else t.amount_cents end)
                                     from public.transactions t
                                     where t.user_id = {userId} and t.account_id = a.id and t.date <= {closingDate}
                                       and (t.type = 'transfer' or t.date < {periodStart})), 0)
                         - coalesce((select sum(t.amount_cents)
                                     from public.transactions t
                                     where t.user_id = {userId} and t.transfer_account_id = a.id
                                       and t.type = 'transfer' and t.date <= {closingDate}), 0),
                         0)::bigint as "Value"
                from public.accounts a
                where a.id = {cardId} and a.user_id = {userId}
                """).SingleOrDefaultAsync(ct), cancellationToken));

    /// <summary>
    /// Spec 016, RN10: compras − estornos do cartão no período, e à parte as transferências PARA ele.
    /// Uma linha por período pedido, na ordem pedida (<c>with ordinality</c>); sem lançamentos, zero.
    /// </summary>
    private static async Task<IReadOnlyList<InvoicePeriodTotals>> SumAsync(
        VelosDbContext db, Guid userId, IReadOnlyList<InvoicePeriodKey> periods, CancellationToken ct)
    {
        var cardIds = periods.Select(p => p.CardId).ToArray();
        var starts = periods.Select(p => p.PeriodStart).ToArray();
        var ends = periods.Select(p => p.ClosingDate).ToArray();

        var rows = await db.Database.SqlQuery<TotalsRow>($"""
            select p.card_id as "CardId", p.period_start as "PeriodStart",
                   coalesce(sum(case t.type when 'expense' then t.amount_cents
                                            when 'income' then -t.amount_cents end)
                            filter (where t.account_id = p.card_id and t.type in ('expense', 'income')), 0)::bigint
                     as "TotalCents",
                   coalesce(sum(t.amount_cents)
                            filter (where t.type = 'transfer' and t.transfer_account_id = p.card_id), 0)::bigint
                     as "PaymentsCents"
            from unnest({cardIds}::uuid[], {starts}::date[], {ends}::date[])
                 with ordinality as p(card_id, period_start, closing_date, n)
            left join public.transactions t
              on t.user_id = {userId}
             and t.date >= p.period_start and t.date <= p.closing_date
             and (t.account_id = p.card_id or t.transfer_account_id = p.card_id)
            group by p.n, p.card_id, p.period_start
            order by p.n
            """).ToListAsync(ct);

        return [.. rows.Select(r => new InvoicePeriodTotals(r.CardId, r.PeriodStart, r.TotalCents, r.PaymentsCents))];
    }

    private sealed class TotalsRow
    {
        public Guid CardId { get; set; }

        public DateOnly PeriodStart { get; set; }

        public long TotalCents { get; set; }

        public long PaymentsCents { get; set; }
    }
}
