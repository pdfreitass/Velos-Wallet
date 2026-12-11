using System.Globalization;

namespace Velos.Domain.Reminders;

/// <summary>O que a notificação mostra e para onde o toque leva (só caminhos do próprio app).</summary>
public sealed record ReminderMessage(string Title, string Body, string Url);

/// <summary>
/// RN4–RN6 da spec 018. A notificação aparece na tela de bloqueio: **nunca** leva valor em dinheiro,
/// nome de conta ou de categoria. O número de lançamentos do dia é o único número permitido.
/// A frase varia pelo dia do ano (determinística: o mesmo dia dá sempre a mesma frase).
/// </summary>
public static class ReminderMessages
{
    public const string Title = "Velos Wallet";

    public const string NewTransactionUrl = "/transacoes/nova";

    public const string TransactionsUrl = "/transacoes";

    private static readonly string[] NothingYet =
    [
        "Já anotou os gastos de hoje? Leva menos de um minuto.",
        "Teve algum gasto hoje? Toque para lançar.",
        "Fechando o dia: falta anotar alguma coisa?",
    ];

    /// <summary><c>{0}</c> é "1 lançamento" ou "3 lançamentos".</summary>
    private static readonly string[] SomeEntries =
    [
        "Hoje você fez {0}. Faltou algum?",
        "Você já registrou {0} hoje. Ficou algo de fora?",
        "Boa! {0} hoje. Mais algum gasto para anotar?",
    ];

    private const string SundayBody = "Domingo é um bom dia para rever a semana. Toque para ver suas transações.";

    private const string TestBody = "Tudo certo: é assim que o lembrete diário vai aparecer.";

    /// <summary>RN5 e RN6: o texto do dia, conforme os lançamentos criados hoje.</summary>
    public static ReminderMessage Daily(DateOnly day, int entriesToday)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entriesToday);

        if (day.DayOfWeek == DayOfWeek.Sunday)
        {
            return new ReminderMessage(Title, SundayBody, TransactionsUrl);
        }

        if (entriesToday == 0)
        {
            return new ReminderMessage(Title, Pick(NothingYet, day), NewTransactionUrl);
        }

        var body = string.Format(CultureInfo.InvariantCulture, Pick(SomeEntries, day), Entries(entriesToday));
        return new ReminderMessage(Title, body, NewTransactionUrl);
    }

    /// <summary>O "Enviar teste" da página Lembretes.</summary>
    public static ReminderMessage Test() => new(Title, TestBody, NewTransactionUrl);

    /// <summary>Todas as frases fixas, para o teste de privacidade (CA-priv).</summary>
    public static IEnumerable<string> AllTemplates =>
        NothingYet.Concat(SomeEntries).Append(SundayBody).Append(TestBody);

    private static string Entries(int count) =>
        count == 1 ? "1 lançamento" : string.Create(CultureInfo.InvariantCulture, $"{count} lançamentos");

    private static string Pick(string[] options, DateOnly day) => options[day.DayOfYear % options.Length];
}
