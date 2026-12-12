using Velos.Domain.Accounts;

namespace Velos.Domain.Cards;

/// <summary>
/// Como um cartão fecha as faturas: num dia fixo do mês (<see cref="InvoiceCalendar"/>, spec 016) ou
/// N dias antes do vencimento (<see cref="DaysBeforeDueCalendar"/>, spec 026).
/// </summary>
public interface IInvoiceCalendar
{
    /// <summary>A fatura em que cai uma compra feita em <paramref name="purchaseDate"/>.</summary>
    Invoice InvoiceFor(DateOnly purchaseDate);

    /// <summary>A fatura que vence em <paramref name="month"/> ("fatura de janeiro").</summary>
    Invoice ForMonth(InvoiceMonth month);
}

/// <summary>Spec 026, RN1: o calendário que os dias do cartão descrevem.</summary>
public static class CardCalendar
{
    /// <summary>
    /// Com o vencimento e exatamente um dos dois modos, dentro das faixas (1 a 31; 1 a 25), o calendário;
    /// senão, nulo (cartão sem fatura). O banco já garante isso (checks da 0015 e da 0029); aqui a fábrica
    /// falha fechada mesmo assim, para um dado fora da faixa nunca virar exceção nem laço longo
    /// (revisão <c>security</c> da spec 026).
    /// </summary>
    public static IInvoiceCalendar? Of(int? closingDay, int? closingDaysBeforeDue, int? dueDay)
    {
        if (!AccountRules.IsValidCardDays(closingDay, dueDay, closingDaysBeforeDue)) return null;
        return (closingDay, closingDaysBeforeDue, dueDay) switch
        {
            ({ } closing, null, { } due) => new InvoiceCalendar(closing, due),
            (null, { } daysBefore, { } due) => new DaysBeforeDueCalendar(daysBefore, due),
            _ => null,
        };
    }
}
