using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Domain.FixedItems;
using Velos.Domain.Transactions;

namespace Velos.Application.FixedItems;

/// <summary>A tela Contas fixas e o bloco do Início (spec 030). Sempre o mês corrente em São Paulo.</summary>
public sealed class GetFixedMonthHandler(IUserContext user, IFixedItemStore items, TimeProvider time)
{
    public async Task<Result<FixedMonth>> HandleAsync(CancellationToken cancellationToken)
    {
        var today = TransactionRules.Today(time);
        var month = FixedItemRules.MonthOf(today);
        var previousMonth = month.AddMonths(-1);

        var found = await items.GetMonthAsync(user.UserId, month, cancellationToken);
        if (!found.IsSuccess) return Result.Failure<FixedMonth>(found.Error!);
        var rows = found.Value.Rows;

        var overdue = rows
            .Where(row => !row.IsPaused && !row.PreviousIsSettled && row.StartsOn <= previousMonth)
            .OrderBy(row => row.DueDay).ThenBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var inMonth = rows
            .Where(row => row.Current is not null || IsActive(row, month))
            .OrderBy(GroupOf).ThenBy(row => row.DueDay).ThenBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var available = new List<FixedItemCandidates.Unlinked>();
        if (overdue.Count > 0 || inMonth.Any(row => row.Current is null))
        {
            var from = previousMonth.AddDays(-FixedItemMatch.LeadDays);
            var unlinked = await items.ListUnlinkedAsync(user.UserId, from, today, cancellationToken);
            if (!unlinked.IsSuccess) return Result.Failure<FixedMonth>(unlinked.Error!);
            available.AddRange(unlinked.Value.Select(transaction => new FixedItemCandidates.Unlinked(transaction)));
        }

        // O mês passado escolhe primeiro. ToList: cada linha tira da lista o lançamento que lhe foi sugerido.
        var previous = overdue.Select(row => InMonth(row, null, previousMonth, today, available)).ToList();
        var current = inMonth.Select(row => InMonth(row, row.Current, month, today, available)).ToList();
        var inactive = rows
            .Where(row => row.Current is null && !IsActive(row, month))
            .Select(row => new InactiveFixedItem(
                row.Id, row.Type, row.Name, row.AmountCents, row.DueDay, row.IsPaused, MonthKey.Format(row.StartsOn)))
            .ToList();

        return Result.Success(new FixedMonth(
            MonthKey.Format(month), found.Value.ToPayCents, found.Value.ToReceiveCents, previous, current, inactive));
    }

    private static bool IsActive(FixedItemRow row, DateOnly month) => !row.IsPaused && row.StartsOn <= month;

    /// <summary>As que faltam, depois as feitas e, por fim, as puladas.</summary>
    private static int GroupOf(FixedItemRow row) => row.Current switch
    {
        null => 0,
        { Payment: not null } => 1,
        _ => 2,
    };

    private static FixedItemInMonth InMonth(
        FixedItemRow row, FixedItemRecord? record, DateOnly month, DateOnly today, List<FixedItemCandidates.Unlinked> available)
    {
        var due = FixedItemRules.DueDate(month, row.DueDay);
        var isDone = record?.Payment is not null;
        return new(
            row.Id, row.Type, row.Name, row.AmountCents, row.AccountName, row.Category, MonthKey.Format(month), due,
            FixedItemRules.StatusOf(due, today, isDone, isSkipped: record is not null && !isDone),
            FixedItemRules.SuggestedDate(due, today), record?.Payment,
            record is null ? FixedItemCandidates.TakeSuggestion(row, due, available) : null);
    }
}

/// <summary>"Já lancei" (RN6): os lançamentos do mesmo tipo perto do mês, os mais parecidos primeiro.</summary>
public sealed class ListFixedItemCandidatesHandler(IUserContext user, IFixedItemStore items, TimeProvider time)
{
    public const int MaxCandidates = 30;

    public async Task<Result<IReadOnlyList<FixedItemCandidate>>> HandleAsync(
        Guid itemId, string? month, CancellationToken cancellationToken)
    {
        if (FixedMonthKey.Parse(month, time) is not { } start) return Result.Failure<IReadOnlyList<FixedItemCandidate>>(FixedMonthKey.Invalid);

        var found = await items.GetAsync(user.UserId, itemId, cancellationToken);
        if (!found.IsSuccess) return Result.Failure<IReadOnlyList<FixedItemCandidate>>(found.Error!);
        if (found.Value is not { } item) return Result.Failure<IReadOnlyList<FixedItemCandidate>>(FixedItemErrors.NotFound);

        // Um pouco antes do mês (a do dia 1 paga na véspera) até hoje (a de novembro paga em dezembro).
        var unlinked = await items.ListUnlinkedAsync(
            user.UserId, start.AddDays(-FixedItemMatch.LeadDays), TransactionRules.Today(time), cancellationToken);
        if (!unlinked.IsSuccess) return Result.Failure<IReadOnlyList<FixedItemCandidate>>(unlinked.Error!);

        var due = FixedItemRules.DueDate(start, item.DueDay);
        return Result.Success<IReadOnlyList<FixedItemCandidate>>(
            FixedItemCandidates.Rank(item.Name, item.AmountCents, due, unlinked.Value.Where(t => t.Type == item.Type))
                .Take(MaxCandidates).ToList());
    }
}
