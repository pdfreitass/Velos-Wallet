using System.Globalization;
using Velos.Domain.Indicators;

namespace Velos.Domain.Reminders;

/// <summary>O que a notificação mostra e para onde o toque leva (só caminhos do próprio app).</summary>
public sealed record ReminderMessage(string Title, string Body, string Url);

/// <summary>
/// RN4–RN6 da spec 018 e RN3–RN4 da spec 020. A notificação aparece na tela de bloqueio: **nunca** leva
/// valor em dinheiro da pessoa, nome de conta ou de categoria. O número de lançamentos do dia é o único
/// número da pessoa permitido; o aviso do mercado mostra números públicos (dólar, Selic, IPCA).
/// A frase varia pelo dia do ano (determinística: o mesmo dia dá sempre a mesma frase). Os números são
/// formatados à mão, com vírgula: o contentor da API corre sem as culturas do ICU.
/// </summary>
public static class ReminderMessages
{
    // Um título por aviso: no iPhone o sistema já põe "from Velos" embaixo, e "Velos Wallet" ali repetia o nome.
    public const string DailyTitle = "Lembrete do dia";
    public const string MonthTitle = "Gastos do mês";
    public const string SpendingTitle = "Alerta de gastos";
    public const string MarketTitle = "Mercado";
    public const string GoalTitle = "Metas";
    public const string WeekSummaryTitle = "Resumo da semana";
    public const string MonthSummaryTitle = "Resumo do mês";
    public const string LimitTitle = "Limites de gasto";
    public const string TestTitle = "Teste de notificação";

    public const string NewTransactionUrl = "/transacoes/nova";

    public const string TransactionsUrl = "/transacoes";

    public const string HomeUrl = "/painel";

    public const string GoalsUrl = "/metas";

    public const string WeekSummaryUrl = "/resumo/semana";

    public const string LimitsUrl = "/limites";

    private static readonly string[] MonthNames =
    [
        "janeiro", "fevereiro", "março", "abril", "maio", "junho",
        "julho", "agosto", "setembro", "outubro", "novembro", "dezembro",
    ];

    /// <summary><c>{0}</c> é o nome do mês.</summary>
    private static readonly string[] MonthBodies =
    [
        "Já viu como estão seus gastos de {0}? Toque para ver o resumo.",
        "Como está {0} até agora? Dê uma olhada no seu painel.",
        "Que tal conferir os gastos de {0}? Leva um minuto.",
    ];

    /// <summary>Spec 024, RN2: o alerta de gasto. <c>{0}</c> é o nome do mês; nunca o valor (RN1).</summary>
    private static readonly string[] SpendingBodies =
    [
        "Seus gastos de {0} já passaram da sua média mensal. Toque para ver onde.",
        "Atenção: {0} já está acima da sua média mensal de gastos. Quer ver para onde foi?",
        "Os gastos de {0} já estão acima da sua média mensal. Que tal conferir as categorias?",
    ];

    /// <summary>Spec 024, RN3: os avisos de meta. Nunca o valor nem o nome da meta (RN1).</summary>
    private static readonly string[] NearlyThereBodies =
    [
        "Uma das suas metas está quase lá. Que tal dar o último passo?",
        "Falta pouco para cumprir uma das suas metas. Toque para ver quanto.",
        "Você está pertinho de cumprir uma das suas metas. Que tal um último aporte?",
    ];

    private static readonly string[] DeadlineSoonBodies =
    [
        "O prazo de uma das suas metas está chegando. Veja quanto falta.",
        "Uma das suas metas vence em breve. Toque para ver como está.",
        "O prazo de uma meta está perto. Ainda dá tempo de um aporte.",
    ];

    private static readonly string[] StalledBodies =
    [
        "Faz um mês sem aporte nas metas. Um aporte pequeno já ajuda a retomar.",
        "Meta parada não anda. Que tal um aporte hoje, mesmo pequeno?",
        "Faz um mês que nenhuma meta recebe aporte. Que tal retomar hoje?",
    ];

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

    private static readonly string[] WeekSummaryBodies =
    [
        "Seu resumo da semana passada está pronto.",
        "Como foi a sua semana? O resumo já está pronto.",
        "A semana fechou. Toque para ver entradas, saídas e categorias.",
    ];

    /// <summary><c>{0}</c> é o mês que fechou; no começo da frase vem com maiúscula.</summary>
    private static readonly string[] MonthSummaryBodies =
    [
        "{0} fechou. Veja como foi o seu mês.",
        "O resumo de {0} está pronto. Toque para ver como foi.",
        "Como foi {0}? Entradas, saídas e o resultado já estão no seu painel.",
    ];

    /// <summary>
    /// Spec 029, RN7: os avisos de limite. Nunca o valor nem a categoria. Pode ser mais de uma no mesmo dia, e
    /// a frase continua certa.
    /// </summary>
    private static readonly string[] NearLimitBodies =
    [
        "Uma categoria está perto do limite deste mês. Toque para ver quanto resta.",
        "Você está perto de um limite de gasto deste mês. Ainda dá tempo de frear.",
        "Tem categoria perto do limite do mês. Que tal conferir antes da próxima compra?",
    ];

    private static readonly string[] OverLimitBodies =
    [
        "Uma categoria passou do limite deste mês. Toque para ver qual.",
        "Você passou de um limite de gasto deste mês. Toque para ver quanto a mais.",
        "Tem categoria que já passou do limite do mês. Que tal conferir os gastos?",
    ];

    private const string SundayBody = "Domingo é um bom dia para rever a semana. Toque para ver suas transações.";

    private const string TestBody = "Tudo certo: é assim que o lembrete diário vai aparecer.";

    /// <summary>RN5 e RN6: o texto do dia, conforme os lançamentos criados hoje.</summary>
    public static ReminderMessage Daily(DateOnly day, int entriesToday)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entriesToday);

        if (day.DayOfWeek == DayOfWeek.Sunday)
        {
            return new ReminderMessage(DailyTitle, SundayBody, TransactionsUrl);
        }

        if (entriesToday == 0)
        {
            return new ReminderMessage(DailyTitle, Pick(NothingYet, day), NewTransactionUrl);
        }

        var body = string.Format(CultureInfo.InvariantCulture, Pick(SomeEntries, day), Entries(entriesToday));
        return new ReminderMessage(DailyTitle, body, NewTransactionUrl);
    }

    /// <summary>Spec 020: o aviso das 15h, sem valores (RN4).</summary>
    public static ReminderMessage Month(DateOnly day)
    {
        var body = string.Format(CultureInfo.InvariantCulture, Pick(MonthBodies, day), MonthNames[day.Month - 1]);
        return new ReminderMessage(MonthTitle, body, HomeUrl);
    }

    /// <summary>
    /// Spec 024, RN2: o mês passou da média dos 3 meses anteriores (quem decide é o banco, na 0026).
    /// Sem valores (RN1); o toque abre o Início, onde estão os gastos por categoria.
    /// </summary>
    public static ReminderMessage Spending(DateOnly day)
    {
        var body = string.Format(CultureInfo.InvariantCulture, Pick(SpendingBodies, day), MonthNames[day.Month - 1]);
        return new ReminderMessage(SpendingTitle, body, HomeUrl);
    }

    /// <summary>Spec 024, RN3: o aviso de meta que o banco escolheu (0027). O toque abre Metas.</summary>
    public static ReminderMessage Goal(GoalNotice notice, DateOnly day)
    {
        var bodies = notice switch
        {
            GoalNotice.NearlyThere => NearlyThereBodies,
            GoalNotice.DeadlineSoon => DeadlineSoonBodies,
            GoalNotice.Stalled => StalledBodies,
            _ => throw new ArgumentOutOfRangeException(nameof(notice), notice, null),
        };
        return new ReminderMessage(GoalTitle, Pick(bodies, day), GoalsUrl);
    }

    /// <summary>
    /// Spec 029, RN7: perto do limite ou passou, como o banco escolheu (0030). Não diz a categoria nem o
    /// valor; o toque abre Limites, onde a pessoa vê qual é.
    /// </summary>
    public static ReminderMessage Limit(LimitNotice notice, DateOnly day)
    {
        var bodies = notice switch
        {
            LimitNotice.Near => NearLimitBodies,
            LimitNotice.Over => OverLimitBodies,
            _ => throw new ArgumentOutOfRangeException(nameof(notice), notice, null),
        };
        return new ReminderMessage(LimitTitle, Pick(bodies, day), LimitsUrl);
    }

    /// <summary>
    /// Spec 024, RN4: na segunda (<paramref name="day"/>), o resumo da semana de segunda a domingo
    /// anterior. Sem valores (RN1); o toque abre a tela dessa semana.
    /// </summary>
    public static ReminderMessage WeekSummary(DateOnly day)
    {
        if (day.DayOfWeek != DayOfWeek.Monday)
        {
            throw new ArgumentOutOfRangeException(nameof(day), day, "O resumo da semana só sai na segunda.");
        }

        var start = day.AddDays(-7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return new ReminderMessage(WeekSummaryTitle, Pick(WeekSummaryBodies, day), $"{WeekSummaryUrl}?inicio={start}");
    }

    /// <summary>
    /// Spec 024, RN5: no dia 1 (<paramref name="day"/>), o resumo do mês que fechou, pelo nome. Sem
    /// valores (RN1); o toque abre o Início desse mês.
    /// </summary>
    public static ReminderMessage MonthSummary(DateOnly day)
    {
        if (day.Day != 1)
        {
            throw new ArgumentOutOfRangeException(nameof(day), day, "O resumo do mês só sai no dia 1.");
        }

        var closed = day.AddMonths(-1);
        var template = Pick(MonthSummaryBodies, day);
        var name = MonthNames[closed.Month - 1];
        if (template.StartsWith("{0}", StringComparison.Ordinal))
        {
            name = string.Concat(name[..1].ToUpperInvariant(), name.AsSpan(1));
        }

        var body = string.Format(CultureInfo.InvariantCulture, template, name);
        var month = closed.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        return new ReminderMessage(MonthSummaryTitle, body, $"{HomeUrl}?mes={month}");
    }

    /// <summary>
    /// Spec 020: o aviso das 10h. Um indicador que falte só some da frase; sem dólar, Selic e IPCA,
    /// devolve <c>null</c> e o aviso não sai (RN3). O dólar leva a data: às 10h a PTAX do dia ainda
    /// não saiu, e na segunda é a de sexta.
    /// </summary>
    public static ReminderMessage? Market(IReadOnlyCollection<Indicator> indicators)
    {
        ArgumentNullException.ThrowIfNull(indicators);

        var parts = new List<string>(3);
        if (Find(indicators, IndicatorKind.Dollar) is { } dollar)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture,
                $"Dólar R$ {Decimal2(dollar.Value)} ({dollar.ReferenceDate:dd'/'MM})"));
        }

        if (Find(indicators, IndicatorKind.Selic) is { } selic) parts.Add($"Selic {Decimal2(selic.Value)}%");
        if (Find(indicators, IndicatorKind.Ipca12Months) is { } ipca) parts.Add($"IPCA {Decimal2(ipca.Value)}% em 12 meses");

        return parts.Count == 0
            ? null
            : new ReminderMessage(MarketTitle, $"Bom dia! {string.Join(" · ", parts)}.", HomeUrl);
    }

    /// <summary>O "Enviar teste" da página Lembretes.</summary>
    public static ReminderMessage Test() => new(TestTitle, TestBody, NewTransactionUrl);

    /// <summary>Todas as frases fixas, para o teste de privacidade (CA-priv).</summary>
    public static IEnumerable<string> AllTemplates =>
        NothingYet.Concat(SomeEntries).Concat(MonthBodies).Concat(SpendingBodies)
            .Concat(NearlyThereBodies).Concat(DeadlineSoonBodies).Concat(StalledBodies)
            .Concat(WeekSummaryBodies).Concat(MonthSummaryBodies)
            .Concat(NearLimitBodies).Concat(OverLimitBodies)
            .Append(SundayBody).Append(TestBody);

    private static string Entries(int count) =>
        count == 1 ? "1 lançamento" : string.Create(CultureInfo.InvariantCulture, $"{count} lançamentos");

    private static string Pick(string[] options, DateOnly day) => options[day.DayOfYear % options.Length];

    private static Indicator? Find(IReadOnlyCollection<Indicator> indicators, IndicatorKind kind) =>
        indicators.FirstOrDefault(indicator => indicator.Kind == kind);

    /// <summary>Duas casas com vírgula (pt-BR), sem depender das culturas do sistema.</summary>
    private static string Decimal2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');
}
