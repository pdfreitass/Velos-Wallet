using System.Text;
using Velos.Application.Statements;
using Velos.Application.Transactions;
using Velos.Domain.Categories;
using Velos.Domain.Transactions;

namespace Velos.Application.Tests.Statements;

/// <summary>Spec 015: RN2 a RN7 e CA-seg nos dois passos (pré-visualizar e importar).</summary>
public class ImportHandlerTests
{
    private static readonly Guid Me = FakeUserContext.DefaultUserId;
    private static readonly Guid Other = Guid.Parse("99999999-9999-9999-9999-999999999999");

    // 17/11/2026 ao meio-dia em São Paulo.
    private static readonly DateTimeOffset Now = new(2026, 11, 17, 15, 0, 0, TimeSpan.Zero);

    private readonly FakeStatementImportStore _store = new();
    private readonly Guid _account;
    private readonly Guid _food;
    private readonly Guid _salary;

    public ImportHandlerTests()
    {
        _account = _store.AddAccount(Me);
        _food = _store.AddCategory(Me, CategoryType.Expense);
        _salary = _store.AddCategory(Me, CategoryType.Income);
    }

    private PreviewImportHandler Preview => new(new FakeUserContext(), _store, new FixedTimeProvider(Now));

    private ConfirmImportHandler Confirm =>
        new(new TransactionInputValidator(new FixedTimeProvider(Now)), new FakeUserContext(), _store);

    private static string Csv(params string[] rows) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes("Data;Valor;Descrição\n" + string.Join('\n', rows)));

    private async Task<IReadOnlyList<ImportPreviewLine>> PreviewOk(string base64)
    {
        var result = await Preview.HandleAsync(new PreviewImportCommand(_account, base64, false), default);
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value.Lines;
    }

    [Fact]
    public async Task Negativo_vira_despesa_positivo_vira_receita_com_valor_positivo()
    {
        var lines = await PreviewOk(Csv("03/11/2026;-45,90;Padaria", "05/11/2026;3500,00;Salário"));

        Assert.Equal((TransactionType.Expense, 4590L), (lines[0].Type, lines[0].AmountCents));
        Assert.Equal((TransactionType.Income, 350000L), (lines[1].Type, lines[1].AmountCents));
        Assert.All(lines, line => Assert.Equal(ImportLineStatus.New, line.Status));
    }

    [Fact]
    public async Task Ja_importada_parece_lancada_e_data_futura_sao_marcadas()
    {
        var first = await PreviewOk(Csv("03/11/2026;-10,00;A"));
        _store.Imported.Add((_account, first[0].ImportId));
        _store.Existing.Add(new ExistingMovement(new DateOnly(2026, 11, 4), 2000, TransactionType.Expense));

        var lines = await PreviewOk(Csv("03/11/2026;-10,00;A", "04/11/2026;-20,00;B", "20/11/2026;-5,00;C"));

        Assert.Equal(ImportLineStatus.AlreadyImported, lines[0].Status);
        Assert.Equal(ImportLineStatus.LooksDuplicate, lines[1].Status);
        Assert.Equal(ImportLineStatus.Invalid, lines[2].Status);
        Assert.Equal("Data no futuro", lines[2].Problem);
    }

    private static CategoryHint Hint(string description, Guid category, TransactionType type = TransactionType.Expense) =>
        new(type, description, category);

    [Fact]
    public async Task Categoria_sugerida_pela_mesma_descricao_e_loja_nunca_vista_vem_sem()
    {
        var market = Guid.NewGuid();
        _store.Hints = new CategoryHints([Hint("corrida", _food), Hint("ifood *restaurante", market)]);

        var lines = await PreviewOk(Csv("03/11/2026;-30,00;IFOOD   *Restaurante", "04/11/2026;-8,00;Outra coisa", "05/11/2026;100,00;Corrida"));

        Assert.Equal([market, null, null], lines.Select(l => l.SuggestedCategoryId));
    }

    [Fact]
    public async Task Ca8_o_mesmo_nome_com_outra_data_hora_ou_parcela_lembra_a_categoria()
    {
        var (health, home) = (Guid.NewGuid(), Guid.NewGuid());
        _store.Hints = new CategoryHints(
        [
            Hint("compra cartao 03/10 14:22 academia x", health),
            Hint("compra cartao 04/10 10:00 loja v parc 01/10", home),
            // Mais antiga, outra categoria: vale a mais recente.
            Hint("compra cartao 03/09 08:00 academia x", _food),
        ]);

        var lines = await PreviewOk(Csv(
            "03/11/2026;-99,90;COMPRA CARTAO 03/11 09:10 ACADEMIA X", "04/11/2026;-50,00;COMPRA CARTAO 04/11 10:00 LOJA V PARC 02/10"));

        Assert.Equal([health, home], lines.Select(l => l.SuggestedCategoryId));
        Assert.Equal(["compra cartao academia x", "compra cartao loja v parc"], lines.Select(l => l.NameKey));
    }

    [Fact]
    public async Task A_descricao_identica_vale_antes_do_nome_mais_recente()
    {
        var exact = Guid.NewGuid();
        _store.Hints = new CategoryHints([Hint("escola mat 2026002", _food), Hint("escola mat 2026001", exact)]);

        var lines = await PreviewOk(Csv("03/11/2026;-1,00;ESCOLA MAT 2026001", "03/11/2026;-1,00;ESCOLA MAT 2026003"));

        Assert.Equal([exact, _food], lines.Select(l => l.SuggestedCategoryId));
    }

    [Fact]
    public async Task Ca11_pessoas_diferentes_e_frases_sem_nome_nao_herdam()
    {
        _store.Hints = new CategoryHints(
            [Hint("pix enviado 03/10 joao silva", _food), Hint("pix enviado 05/10", _food), Hint("boleto bancario 8400123", _food)]);

        var lines = await PreviewOk(Csv(
            "03/11/2026;-1,00;PIX ENVIADO 03/11 JOAO SOUZA", "05/11/2026;-1,00;PIX ENVIADO 05/11",
            "06/11/2026;-1,00;BOLETO BANCARIO 8400999", "07/11/2026;-1,00;BOLETO BANCARIO 8400123"));

        // A última é idêntica a uma já categorizada: continua a valer.
        Assert.Equal([null, null, null, _food], lines.Select(l => l.SuggestedCategoryId));
        Assert.Equal(["pix enviado joao souza", null, null, null], lines.Select(l => l.NameKey));
    }

    [Fact]
    public async Task Descricao_longa_e_cortada_em_100()
    {
        var lines = await PreviewOk(Csv("03/11/2026;-1,00;" + new string('x', 150)));

        Assert.Equal(100, lines[0].Description!.Length);
    }

    [Fact]
    public async Task Conta_de_outra_pessoa_e_recusada_na_previsualizacao()
    {
        var foreign = _store.AddAccount(Other);

        var result = await Preview.HandleAsync(new PreviewImportCommand(foreign, Csv("03/11/2026;-1,00;A"), false), default);

        Assert.Equal("validation_failed", result.Error!.Code);
    }

    [Fact]
    public async Task Base64_invalido_ou_grande_demais_e_recusado()
    {
        var invalid = await Preview.HandleAsync(new PreviewImportCommand(_account, "%%%", false), default);
        var huge = await Preview.HandleAsync(
            new PreviewImportCommand(_account, new string('A', 2 * StatementReader.MaxBytes), false), default);

        Assert.Equal("import_unrecognized_format", invalid.Error!.Code);
        Assert.Equal("import_too_large", huge.Error!.Code);
    }

    private static ImportLineInput Line(string id, long cents, TransactionType type, Guid? category, int day = 3) =>
        new(id, new DateOnly(2026, 11, day), cents, type, "Descrição", category);

    [Fact]
    public async Task Importa_tudo_e_ignora_o_que_ja_existia()
    {
        _store.Imported.Add((_account, "csv:ja"));

        var result = await Confirm.HandleAsync(new ConfirmImportCommand(_account,
        [
            Line("csv:1", 4590, TransactionType.Expense, _food),
            Line("csv:2", 350000, TransactionType.Income, _salary),
            Line("csv:ja", 100, TransactionType.Expense, _food),
        ]), default);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(new ImportOutcome(2, 1), result.Value);
        Assert.Equal(["csv:1", "csv:2"], _store.Saved.Select(r => r.ImportId));
    }

    [Fact]
    public async Task Categoria_do_tipo_errado_ou_de_outra_pessoa_recusa_tudo()
    {
        var foreign = _store.AddCategory(Other, CategoryType.Expense);

        var wrongType = await Confirm.HandleAsync(new ConfirmImportCommand(_account,
            [Line("csv:1", 100, TransactionType.Expense, _salary)]), default);
        var notMine = await Confirm.HandleAsync(new ConfirmImportCommand(_account,
            [Line("csv:1", 100, TransactionType.Expense, _food), Line("csv:2", 100, TransactionType.Expense, foreign)]), default);

        Assert.Equal("validation_failed", wrongType.Error!.Code);
        Assert.Equal("validation_failed", notMine.Error!.Code);
        Assert.Empty(_store.Saved);
    }

    [Fact]
    public async Task Linha_invalida_diz_qual_e_nada_e_gravado()
    {
        var result = await Confirm.HandleAsync(new ConfirmImportCommand(_account,
        [
            Line("csv:1", 100, TransactionType.Expense, _food),
            Line("csv:2", 100, TransactionType.Expense, _food, day: 30),
            Line("csv:3", 100, TransactionType.Transfer, null),
        ]), default);

        Assert.Equal("validation_failed", result.Error!.Code);
        var errors = (IDictionary<string, string[]>)result.Error.Details!["errors"]!;
        Assert.Equal("Movimento 2: A data não pode ser no futuro", errors["lines"][0]);
        Assert.Empty(_store.Saved);
    }

    [Fact]
    public async Task Sem_linhas_ou_conta_de_outra_pessoa_e_recusado()
    {
        var empty = await Confirm.HandleAsync(new ConfirmImportCommand(_account, []), default);
        var foreign = await Confirm.HandleAsync(new ConfirmImportCommand(_store.AddAccount(Other),
            [Line("csv:1", 100, TransactionType.Expense, _food)]), default);

        Assert.Equal("import_nothing_selected", empty.Error!.Code);
        Assert.Equal("validation_failed", foreign.Error!.Code);
        Assert.Empty(_store.Saved);
    }
}
