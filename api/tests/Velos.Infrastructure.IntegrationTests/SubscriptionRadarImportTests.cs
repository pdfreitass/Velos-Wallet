using System.Globalization;
using System.Text;
using Velos.Application.Accounts;
using Velos.Application.Categories;
using Velos.Application.Statements;
using Velos.Application.Subscriptions;
using Velos.Application.Transactions;
using Velos.Domain.Accounts;
using Velos.Domain.Categories;
using Velos.Domain.Subscriptions;
using Velos.Domain.Transactions;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>
/// Spec 027, RN8: o extrato importado, em que o banco muda a descrição a cada mês. Passa pela importação de
/// verdade (revisar e confirmar). Descrições inventadas; dados de 2006, que nenhum outro teste usa.
/// </summary>
public class SubscriptionRadarImportTests
{
    private static readonly DateOnly Today = new(2006, 12, 15);

    [DatabaseFact(RequiresTestUser = true)]
    public Task Ca6_date_and_time_in_the_description_do_not_separate() => ExpectAsync(
        ["COMPRA CARTAO 03/12 18:41 ACADEMIA X"],
        ("2006-10-03", "COMPRA CARTAO 03/10 14:22 ACADEMIA X"),
        ("2006-11-03", "COMPRA CARTAO 03/11 09:10 ACADEMIA X"),
        ("2006-12-03", "COMPRA CARTAO 03/12 18:41 ACADEMIA X"));

    [DatabaseFact(RequiresTestUser = true)]
    public Task Rn8_late_posting_glued_date_year_and_codes_do_not_separate() => ExpectAsync(
        ["E1234567820061203AB12 NUVEM Z", "PIX TRANSF MARIA03/12", "STREAMING Y 03/12/2006 AUT 777123"],
        ("2006-10-05", "STREAMING Y 03/10/2006 AUT 482913"), ("2006-11-06", "STREAMING Y 03/11/2006 AUT 991204"), ("2006-12-03", "STREAMING Y 03/12/2006 AUT 777123"),
        ("2006-10-03", "PIX TRANSF MARIA03/10"), ("2006-11-03", "PIX TRANSF MARIA03/11"), ("2006-12-04", "PIX TRANSF MARIA03/12"),
        ("2006-10-03", "E1234567820061003AB99 NUVEM Z"), ("2006-11-03", "E1234567820061103CD11 NUVEM Z"), ("2006-12-03", "E1234567820061203AB12 NUVEM Z"));

    [DatabaseFact(RequiresTestUser = true)]
    public Task Ca7_an_installment_never_counts_even_when_it_matches_the_date() => ExpectAsync(
        [],
        ("2006-10-20", "LOJA X PARC 03/10"), ("2006-11-20", "LOJA X PARC 04/10"), ("2006-12-01", "LOJA X PARC 05/10"),
        // Coincide com a data em outubro: 03/10 no dia 3/10.
        ("2006-10-03", "LOJA W PARC 03/10"), ("2006-11-03", "LOJA W PARC 04/10"), ("2006-12-03", "LOJA W PARC 05/10"),
        // A compra também traz a data de cada mês.
        ("2006-10-03", "03/10 LOJA V PARC 10/12"), ("2006-11-03", "03/11 LOJA V PARC 11/12"), ("2006-12-12", "12/12 LOJA V PARC 12/12"),
        // Outras escritas.
        ("2006-10-03", "LOJA U 3 DE 10"), ("2006-11-03", "LOJA U 4 DE 10"), ("2006-12-03", "LOJA U 5 DE 10"),
        ("2006-10-03", "LOJA T - Parcela 3/10"), ("2006-11-03", "LOJA T - Parcela 4/10"), ("2006-12-03", "LOJA T - Parcela 5/10"));

    [DatabaseFact(RequiresTestUser = true)]
    public Task Ca8_different_names_stay_apart_and_no_name_is_not_grouped() => ExpectAsync(
        [],
        ("2006-10-03", "PIX ENVIADO 03/10 JOAO SILVA"), ("2006-11-03", "PIX ENVIADO 03/11 JOAO SOUZA"), ("2006-12-03", "PIX ENVIADO 03/12 MARIA SILVA"),
        ("2006-10-04", "COMPRA 04/10 LOJA BELA"), ("2006-11-04", "COMPRA 04/11 LOJA BELO"), ("2006-12-04", "COMPRA 04/12 LOJA BETA"),
        ("2006-10-05", "PIX ENVIADO 00999990001"), ("2006-11-05", "PIX ENVIADO 00999990002"), ("2006-12-05", "PIX ENVIADO 00999990003"),
        ("2006-10-06", "COMPRA CARTAO 06/10 14:22"), ("2006-11-06", "COMPRA CARTAO 06/11 14:22"), ("2006-12-06", "COMPRA CARTAO 06/12 14:22"));

    /// <summary>Frases do banco sem o nome de ninguém: juntá-las misturaria pessoas e lojas diferentes.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public Task Ca8_bank_phrases_are_not_a_name() => ExpectAsync(
        ["COMPRA 08/12 C&A"],
        ("2006-10-03", "BOLETO BANCARIO 8400123"), ("2006-11-03", "BOLETO BANCARIO 8400999"), ("2006-12-03", "BOLETO BANCARIO 8401555"),
        ("2006-10-04", "PIX QRS ESTATICO 1234567"), ("2006-11-04", "PIX QRS ESTATICO 7654321"), ("2006-12-04", "PIX QRS ESTATICO 1111111"),
        ("2006-10-05", "TRANSFERENCIA ENVIADA PELO PIX 05/10"), ("2006-11-05", "TRANSFERENCIA ENVIADA PELO PIX 05/11"), ("2006-12-05", "TRANSFERENCIA ENVIADA PELO PIX 05/12"),
        ("2006-10-06", "Débito automático às 06/10 14:22"), ("2006-11-06", "Débito automático às 06/11 14:22"), ("2006-12-06", "Débito automático às 06/12 14:22"),
        // Um nome de duas letras ainda é um nome.
        ("2006-10-08", "COMPRA 08/10 C&A"), ("2006-11-08", "COMPRA 08/11 C&A"), ("2006-12-08", "COMPRA 08/12 C&A"));

    /// <summary>A RN2 vale para o nome limpo: duas compras por mês não são uma assinatura.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public Task Rn8_more_than_once_a_month_is_not_a_subscription() => ExpectAsync(
        ["UMA A MAIS 12/12"],
        ("2006-10-03", "LANCHE 03/10"), ("2006-10-10", "LANCHE 10/10"), ("2006-11-03", "LANCHE 03/11"), ("2006-11-10", "LANCHE 10/11"), ("2006-12-03", "LANCHE 03/12"),
        ("2006-10-05", "UMA A MAIS 05/10"), ("2006-11-05", "UMA A MAIS 05/11"), ("2006-12-05", "UMA A MAIS 05/12"), ("2006-12-12", "UMA A MAIS 12/12"));

    [DatabaseFact(RequiresTestUser = true)]
    public Task Rn8_short_year_and_h_hour_do_not_separate() => ExpectAsync(
        ["CURSO 03/12/06", "TREINO 18h41"],
        ("2006-10-03", "CURSO 03/10/06"), ("2006-11-03", "CURSO 03/11/06"), ("2006-12-03", "CURSO 03/12/06"),
        ("2006-10-04", "TREINO 14h22"), ("2006-11-04", "TREINO 09h10"), ("2006-12-04", "TREINO 18h41"));

    [DatabaseFact(RequiresTestUser = true)]
    public Task Rn8_the_same_text_still_wins_over_the_cleaned_name() => ExpectAsync(
        ["ESCOLA MAT 2006001", "ESCOLA MAT 2006002"],
        ("2006-10-03", "ESCOLA MAT 2006001"), ("2006-11-03", "ESCOLA MAT 2006001"), ("2006-12-03", "ESCOLA MAT 2006001"),
        ("2006-10-03", "ESCOLA MAT 2006002"), ("2006-11-03", "ESCOLA MAT 2006002"), ("2006-12-03", "ESCOLA MAT 2006002"));

    /// <summary>CA9: 3 meses de extrato em cada formato, quatro assinaturas e um mercado que muda de valor.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Ca9_three_months_of_ofx_or_csv_show_only_the_four_subscriptions()
    {
        foreach (var ofx in new[] { true, false })
        {
            var lines = new List<(string, long, string)>();
            foreach (var (month, market) in new[] { (10, 41_230L), (11, 58_790L), (12, 33_115L) })
            {
                var mm = month.ToString("00", CultureInfo.InvariantCulture);
                lines.Add(($"2006-{mm}-03", 9_990, $"COMPRA CARTAO 03/{mm} 1{month % 10}:22 ACADEMIA CORPO"));
                lines.Add(($"2006-{mm}-06", 4_490, $"COMPRA CARTAO 05/{mm} 09:1{month % 10} STREAMING FILMES"));
                lines.Add(($"2006-{mm}-08", 2_190, $"DEB AUT 08/{mm} MUSICA TOCA"));
                lines.Add(($"2006-{mm}-10", 990, $"NUVEM FOTOS 8{mm}4417"));
                lines.Add(($"2006-{mm}-11", market, $"COMPRA CARTAO 11/{mm} 19:05 MERCADO BAIRRO"));
            }

            await WithImportAsync(ofx ? Ofx(lines) : Csv(lines), lines.Count, radar =>
            {
                Assert.Equal([9_990L, 4_490, 2_190, 990], radar.Items.Select(i => i.AmountCents));
                Assert.Equal((17_660L, 211_920L), (radar.MonthlyTotalCents, radar.YearlyTotalCents));
            });
        }
    }

    /// <summary>As bordas: lançada 7 dias depois ou na véspera conta; 8 dias ou 2 antes, não. Código tem 6 dígitos.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public Task Rn8_the_limits_are_exact() => ExpectAsync(
        ["CODIGO SEIS 300006", "SETE DEPOIS 01/12", "VESPERA 05/12"],
        ("2006-10-08", "SETE DEPOIS 01/10"), ("2006-11-08", "SETE DEPOIS 01/11"), ("2006-12-08", "SETE DEPOIS 01/12"),
        ("2006-10-09", "OITO DEPOIS 01/10"), ("2006-11-09", "OITO DEPOIS 01/11"), ("2006-12-09", "OITO DEPOIS 01/12"),
        ("2006-10-04", "VESPERA 05/10"), ("2006-11-04", "VESPERA 05/11"), ("2006-12-04", "VESPERA 05/12"),
        ("2006-10-04", "DOIS ANTES 06/10"), ("2006-11-04", "DOIS ANTES 06/11"), ("2006-12-04", "DOIS ANTES 06/12"),
        ("2006-10-04", "CODIGO SEIS 100006"), ("2006-11-04", "CODIGO SEIS 200006"), ("2006-12-04", "CODIGO SEIS 300006"),
        ("2006-10-04", "CODIGO CINCO 10005"), ("2006-11-04", "CODIGO CINCO 20005"), ("2006-12-04", "CODIGO CINCO 30005"));

    /// <summary>A virada do ano: compra de 30/12 lançada em 02/01. E a RN2 vale igual para o nome limpo.</summary>
    [DatabaseFact(RequiresTestUser = true)]
    public async Task Rn8_the_year_turns_and_the_other_rules_still_apply()
    {
        (string Date, long Cents, string Description)[] lines =
        [
            ("2006-11-02", 5_000, "REVISTA 30/10"), ("2006-12-02", 5_000, "REVISTA 30/11"), ("2007-01-02", 5_000, "REVISTA 30/12"),
            ("2006-11-03", 3_000, "FARMACIA 03/11"), ("2006-12-03", 9_000, "FARMACIA 03/12"), ("2007-01-03", 4_000, "FARMACIA 03/01"),
            ("2006-12-04", 2_000, "DUAS VEZES 04/12"), ("2007-01-04", 2_000, "DUAS VEZES 04/01"),
            ("2006-08-05", 1_000, "PAROU 05/08"), ("2006-09-05", 1_000, "PAROU 05/09"), ("2006-10-05", 1_000, "PAROU 05/10"),
        ];

        await WithImportAsync(Csv(lines), lines.Length, radar => Assert.Equal("REVISTA 30/12", Assert.Single(radar.Items).Description), new(2007, 1, 15));
    }

    private static Task ExpectAsync(string[] expected, params (string Date, string Description)[] charges) =>
        WithImportAsync(Csv(charges.Select(c => (c.Date, 5_000L, c.Description))), charges.Length,
            radar => Assert.Equal(expected, radar.Items.Select(i => i.Description).Order(StringComparer.Ordinal)));

    private static async Task WithImportAsync(string file, int count, Action<RecurringExpenses> assert, DateOnly? today = null)
    {
        await using var me = StoreTestContext.Me();
        var user = new FakeUserContext(me.UserId);
        var account = (await me.Accounts.CreateAsync(me.UserId, new NewAccount(StoreTestContext.UniqueName("Radar"), AccountType.Checking, 0), default)).Value;
        var category = (await me.Categories.CreateAsync(
            me.UserId, new NewCategory(StoreTestContext.UniqueName("Radar"), CategoryType.Expense, "#8A6A4F", "film"), default)).Value;
        try
        {
            var preview = (await new PreviewImportHandler(user, me.Imports, TimeProvider.System).HandleAsync(
                new(account, Convert.ToBase64String(Encoding.UTF8.GetBytes(file)), false), default)).Value;
            var outcome = (await new ConfirmImportHandler(new TransactionInputValidator(TimeProvider.System), user, me.Imports).HandleAsync(
                new(account, [.. preview.Lines.Select(l => new ImportLineInput(l.ImportId, l.Date, l.AmountCents, l.Type, l.Description, category))]), default)).Value;
            Assert.Equal((count, 0), (outcome.Imported, outcome.Skipped));

            var day = today ?? Today;
            var window = new RecurringWindow(RecurringExpenseRules.WindowStart(day), RecurringExpenseRules.ActiveSince(day), day);
            assert((await me.Subscriptions.FindRecurringAsync(me.UserId, window, RecurringExpenseRules.MaxItems, default)).Value);

            // CA-seg, cruzado: só o filtro segura a minha sessão com outro id; só a RLS segura a dela com o meu.
            await using var stranger = StoreTestContext.Stranger();
            foreach (var (session, userId) in new[] { (me, stranger.UserId), (stranger, me.UserId) })
            {
                Assert.Empty((await session.Subscriptions.FindRecurringAsync(userId, window, RecurringExpenseRules.MaxItems, default)).Value.Items);
            }
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, account, default);
            await me.Categories.DeleteAsync(me.UserId, category, default);
        }
    }

    private static string Csv(IEnumerable<(string Date, long Cents, string Description)> lines) =>
        "Data;Valor;Descrição\n" + string.Join('\n', lines.Select(l => $"{l.Date};-{Money(l.Cents)};{l.Description}"));

    private static string Ofx(IEnumerable<(string Date, long Cents, string Description)> lines) =>
        "OFXHEADER:100\n<OFX><BANKTRANLIST>\n" + string.Concat(lines.Select((l, i) =>
            $"<STMTTRN>\n<TRNTYPE>DEBIT\n<DTPOSTED>{l.Date.Replace("-", "", StringComparison.Ordinal)}120000\n<TRNAMT>-{Money(l.Cents)}\n<FITID>radar-{i}\n<MEMO>{l.Description}\n</STMTTRN>\n")) + "</BANKTRANLIST></OFX>";

    private static string Money(long cents) => (cents / 100m).ToString("0.00", CultureInfo.InvariantCulture);
}
