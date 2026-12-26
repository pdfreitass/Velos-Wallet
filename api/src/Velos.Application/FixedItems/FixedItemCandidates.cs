using Velos.Domain.FixedItems;

namespace Velos.Application.FixedItems;

/// <summary>
/// RN6: que lançamentos podem ser o de uma conta fixa. As linhas vêm do banco já sem as ligadas e sem parcelas;
/// comparar nomes é texto, e fica aqui.
/// </summary>
internal static class FixedItemCandidates
{
    /// <summary>Um lançamento e a descrição dele, preparada só se for preciso e uma vez só por pedido.</summary>
    internal sealed class Unlinked(UnlinkedTransaction transaction)
    {
        private FixedItemMatch.ComparableText? _text;

        public UnlinkedTransaction Transaction => transaction;

        public FixedItemMatch.ComparableText Text => _text ??= new(transaction.Description);
    }

    /// <summary>Nome igual e valor próximo primeiro; depois nome igual, valor igual, valor mais perto e data mais perto.</summary>
    public static IEnumerable<FixedItemCandidate> Rank(
        string name, long amountCents, DateOnly dueDate, IEnumerable<UnlinkedTransaction> transactions)
    {
        var wanted = new FixedItemMatch.ComparableText(name);
        return transactions
            .Select(transaction => (
                Transaction: transaction,
                SameName: FixedItemMatch.SameName(wanted, new(transaction.Description)),
                Close: FixedItemMatch.CloseAmount(amountCents, transaction.AmountCents)))
            .OrderByDescending(c => c.SameName && c.Close)
            .ThenByDescending(c => c.SameName)
            .ThenBy(c => Math.Abs(c.Transaction.AmountCents - amountCents))
            .ThenBy(c => Math.Abs(c.Transaction.Date.DayNumber - dueDate.DayNumber))
            .Select(c => Candidate(c.Transaction, c.SameName && c.Close));
    }

    /// <summary>
    /// O que a lista oferece com "É este?": só o bem parecido e perto do vencimento. Tira o escolhido de
    /// <paramref name="available"/>, para não o oferecer a duas contas fixas.
    /// </summary>
    public static FixedItemCandidate? TakeSuggestion(FixedItemRow row, DateOnly dueDate, List<Unlinked> available)
    {
        var wanted = new FixedItemMatch.ComparableText(row.Name);
        // O nome por último: é a comparação cara, e as outras já tiram quase todos.
        var best = available
            .Where(t => t.Transaction.Type == row.Type
                && FixedItemMatch.NearDueDate(dueDate, t.Transaction.Date)
                && FixedItemMatch.CloseAmount(row.AmountCents, t.Transaction.AmountCents)
                && FixedItemMatch.SameName(wanted, t.Text))
            .OrderBy(t => Math.Abs(t.Transaction.AmountCents - row.AmountCents))
            .ThenBy(t => Math.Abs(t.Transaction.Date.DayNumber - dueDate.DayNumber))
            .FirstOrDefault();
        if (best is null) return null;

        available.Remove(best);
        return Candidate(best.Transaction, isLikely: true);
    }

    private static FixedItemCandidate Candidate(UnlinkedTransaction transaction, bool isLikely) => new(
        transaction.Id, transaction.AmountCents, transaction.Date, transaction.Description,
        transaction.AccountName, transaction.CategoryName, isLikely);
}
