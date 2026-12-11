using System.Text;
using System.Text.Json;
using Velos.Application.Abstractions;
using Velos.Application.Auth;
using Velos.Application.Auth.SignIn;
using Velos.Application.Common;
using Velos.Application.Profiles;

namespace Velos.Application.Tests.Profiles;

/// <summary>Spec 014 (LGPD, achado VW-40): corrigir o nome, levar os dados e encerrar a conta.</summary>
public class MyAccountTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid SessionUser = Sessions.Valid.User.Id;

    private readonly FakeMyAccountStore _store = new();
    private readonly FakeIdentityProvider _identity = new();
    private readonly FakeLoginLockout _lockout = new();

    private DeleteMyAccountHandler DeleteHandler(Guid userId) => new(
        new SignInHandler(new SignInValidator(), _lockout, _identity, new FixedTimeProvider(Now)),
        new FakeUserContext { UserId = userId },
        _store,
        _identity);

    [Fact]
    public async Task The_new_name_is_saved_without_the_surrounding_spaces()
    {
        var result = await new UpdateProfileHandler(new UpdateProfileValidator(), _store)
            .HandleAsync(new UpdateProfileCommand("  Pedro Freitas  "), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(["rename:Pedro Freitas"], _store.Calls);
    }

    [Theory]
    [InlineData(null, "Informe seu nome")]
    [InlineData("   ", "Informe seu nome")]
    [InlineData(" P ", "O nome precisa ter pelo menos 2 letras")]
    public async Task An_invalid_name_never_reaches_the_database(string? name, string message)
    {
        var result = await new UpdateProfileHandler(new UpdateProfileValidator(), _store)
            .HandleAsync(new UpdateProfileCommand(name), default);

        Assert.Equal("validation_failed", result.Error!.Code);
        var errors = Assert.IsType<Dictionary<string, string[]>>(result.Error.Details!["errors"]);
        Assert.Equal([message], errors["name"]);
        Assert.Empty(_store.Calls);
    }

    [Fact]
    public async Task A_name_over_80_characters_is_refused()
    {
        var result = await new UpdateProfileHandler(new UpdateProfileValidator(), _store)
            .HandleAsync(new UpdateProfileCommand(new string('a', 81)), default);

        Assert.Equal("validation_failed", result.Error!.Code);
        Assert.Empty(_store.Calls);
    }

    [Fact]
    public async Task The_json_export_wraps_the_database_data_with_a_read_me_and_the_email()
    {
        _store.Json = """{"perfil":{"name":"Pedro"},"contas":[]}""";

        var file = await new ExportMyDataHandler(_store, new FakeUserContext(), new FixedTimeProvider(Now))
            .HandleAsync(ExportFormat.Json, default);

        Assert.Equal("velos-dados-2026-12-11.json", file.Value.FileName);
        using var document = JsonDocument.Parse(file.Value.Content);
        Assert.Contains("centavos", document.RootElement.GetProperty("_leia_me").GetString(), StringComparison.Ordinal);
        Assert.Equal("pedro@example.com", document.RootElement.GetProperty("email").GetString());
        Assert.Equal("Pedro", document.RootElement.GetProperty("dados").GetProperty("perfil").GetProperty("name").GetString());
    }

    [Fact]
    public void The_csv_opens_in_brazilian_excel_and_escapes_free_text()
    {
        var csv = TransactionsCsv.Build(
        [
            new(new DateOnly(2026, 12, 1), "expense", 123456, "Nubank", null, "Mercado", "pão; \"leite\"\ne ovos", 2, 10),
            new(new DateOnly(2026, 12, 2), "transfer", 5, "Nubank", "Poupança", null, "=HYPERLINK(\"x\")", null, null),
        ]);

        Assert.Equal(Encoding.UTF8.GetPreamble(), csv[..3]);
        var text = Encoding.UTF8.GetString(csv[3..]);
        var lines = text.Split("\r\n");
        Assert.Equal("Data;Tipo;Valor (R$);Conta;Conta de destino;Categoria;Descrição;Parcela", lines[0]);
        // Valor em reais com vírgula; todo texto entre aspas, com as aspas dobradas.
        Assert.StartsWith("01/12/2026;\"Despesa\";1.234,56;\"Nubank\";;\"Mercado\";\"pão; \"\"leite\"\"\ne ovos\";2/10", text.Split("\r\n", 2)[1], StringComparison.Ordinal);
        // Uma descrição que começa com "=" não vira fórmula no Excel.
        Assert.Contains("02/12/2026;\"Transferência\";0,05;\"Nubank\";\"Poupança\";;\"'=HYPERLINK(\"\"x\"\")\";", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Mercado,=1+1", "\"Mercado,'=1+1\"")]
    [InlineData("PIX;  @SUM(A1)", "\"PIX;  '@SUM(A1)\"")]
    [InlineData("linha 1\n-2", "\"linha 1\n'-2\"")]
    [InlineData("sem fórmula 1+1", "\"sem fórmula 1+1\"")]
    public void A_formula_is_neutralized_at_any_cell_start_even_after_a_comma(string description, string expected)
    {
        // A descrição pode vir de um extrato (MEMO do OFX), isto é, de terceiros; o Excel em inglês e o
        // LibreOffice separam .csv por vírgula.
        var csv = TransactionsCsv.Build([new(new DateOnly(2026, 12, 1), "expense", 100, "Conta", null, null, description, null, null)]);

        Assert.Contains(";" + expected + ";", Encoding.UTF8.GetString(csv[3..]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Above_the_ceiling_nothing_is_built_and_the_holder_channel_is_offered()
    {
        _store.Json = null;
        _store.TransactionCount = ExportMyDataHandler.MaxTransactions + 1;
        var handler = new ExportMyDataHandler(_store, new FakeUserContext(), new FixedTimeProvider(Now));

        var json = await handler.HandleAsync(ExportFormat.Json, default);
        var csv = await handler.HandleAsync(ExportFormat.Csv, default);

        Assert.Equal("export_too_large", json.Error!.Code);
        Assert.Equal("export_too_large", csv.Error!.Code);
        Assert.Contains("email de privacidade", json.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_csv_export_names_the_file_by_the_day()
    {
        var file = await new ExportMyDataHandler(_store, new FakeUserContext(), new FixedTimeProvider(Now))
            .HandleAsync(ExportFormat.Csv, default);

        Assert.Equal("velos-movimentacoes-2026-12-11.csv", file.Value.FileName);
        Assert.Equal("text/csv; charset=utf-8", file.Value.ContentType);
    }

    [Fact]
    public async Task The_file_carries_the_day_in_sao_paulo_not_in_utc()
    {
        // 01:30 UTC do dia 12 ainda é 22:30 do dia 11 em São Paulo.
        var lateNight = new FixedTimeProvider(new DateTimeOffset(2026, 12, 12, 1, 30, 0, TimeSpan.Zero));

        var file = await new ExportMyDataHandler(_store, new FakeUserContext(), lateNight).HandleAsync("csv", default);

        Assert.Equal("velos-movimentacoes-2026-12-11.csv", file.Value.FileName);
    }

    [Theory]
    [InlineData(null, "velos-dados-2026-12-11.json")]
    [InlineData("JSON", "velos-dados-2026-12-11.json")]
    [InlineData("Csv", "velos-movimentacoes-2026-12-11.csv")]
    public async Task The_format_from_the_url_is_case_insensitive_and_defaults_to_json(string? format, string expected)
    {
        _store.Json = "{}";

        var file = await new ExportMyDataHandler(_store, new FakeUserContext(), new FixedTimeProvider(Now)).HandleAsync(format, default);

        Assert.Equal(expected, file.Value.FileName);
    }

    [Fact]
    public async Task An_unknown_format_is_refused_with_a_validation_error()
    {
        var result = await new ExportMyDataHandler(_store, new FakeUserContext(), new FixedTimeProvider(Now)).HandleAsync("xml", default);

        Assert.Equal("invalid_format", result.Error!.Code);
    }

    [Fact]
    public async Task The_right_password_closes_the_account_of_the_session_user()
    {
        var result = await DeleteHandler(SessionUser).HandleAsync(new DeleteMyAccountCommand("Pedro10@", "token"), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(["sign-in:pedro@example.com|captcha:token"], _identity.Calls);
        Assert.Equal(["delete"], _store.Calls);
    }

    [Fact]
    public async Task When_the_delete_fails_the_session_opened_to_check_the_password_is_revoked()
    {
        _store.DeleteResult = Result.Failure<Unit>(new AppError("db_unavailable", ErrorKind.Unavailable, "fora"));

        var result = await DeleteHandler(SessionUser).HandleAsync(new DeleteMyAccountCommand("Pedro10@"), default);

        Assert.Equal("db_unavailable", result.Error!.Code);
        Assert.Equal($"sign-out:{Sessions.Valid.AccessToken}", _identity.Calls[^1]);
    }

    [Fact]
    public async Task A_wrong_password_deletes_nothing_and_counts_as_a_failed_attempt()
    {
        _identity.NextResult = Result.Failure<AuthSession>(AuthErrors.InvalidCredentials(null));

        var result = await DeleteHandler(SessionUser).HandleAsync(new DeleteMyAccountCommand("errada"), default);

        Assert.Equal("wrong_password", result.Error!.Code);
        Assert.Contains("Google", result.Error.Message, StringComparison.Ordinal);
        Assert.Equal(["reserve:pedro@example.com"], _lockout.Calls);
        Assert.Empty(_store.Calls);
    }

    [Fact]
    public async Task An_empty_password_never_reaches_the_identity_provider()
    {
        var result = await DeleteHandler(SessionUser).HandleAsync(new DeleteMyAccountCommand(null), default);

        Assert.Equal("wrong_password", result.Error!.Code);
        Assert.Empty(_identity.Calls);
        Assert.Empty(_store.Calls);
    }

    [Fact]
    public async Task A_locked_email_stays_locked_and_deletes_nothing()
    {
        _lockout.Reservation = Result.Success(new LockoutReservation(false, new LockoutState(5, Now.AddMinutes(10))));

        var result = await DeleteHandler(SessionUser).HandleAsync(new DeleteMyAccountCommand("Pedro10@"), default);

        Assert.Equal("locked", result.Error!.Code);
        Assert.Empty(_store.Calls);
    }

    [Fact]
    public async Task A_password_of_another_user_deletes_nothing()
    {
        // O email vem do JWT, então isto não acontece; mas a conferência é barata e fecha a porta.
        var result = await DeleteHandler(FakeUserContext.DefaultUserId).HandleAsync(new DeleteMyAccountCommand("Pedro10@"), default);

        Assert.Equal("wrong_password", result.Error!.Code);
        Assert.Empty(_store.Calls);
        Assert.Equal($"sign-out:{Sessions.Valid.AccessToken}", _identity.Calls[^1]);
    }
}

internal sealed class FakeMyAccountStore : IMyAccountStore
{
    public List<string> Calls { get; } = [];

    /// <summary>O documento montado pelo "banco"; <c>null</c> = acima do teto.</summary>
    public string? Json { get; set; } = "{}";

    public int TransactionCount { get; set; }

    public Result<Unit> DeleteResult { get; set; } = Result.Success(Unit.Value);

    public Task<Result<Unit>> RenameAsync(string name, CancellationToken cancellationToken)
    {
        Calls.Add($"rename:{name}");
        return Task.FromResult(Result.Success(Unit.Value));
    }

    public Task<Result<string?>> ExportJsonAsync(int maxTransactions, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success(TransactionCount > maxTransactions ? null : Json));

    public Task<Result<IReadOnlyList<ExportedTransaction>>> ExportTransactionsAsync(int maxTransactions, CancellationToken cancellationToken)
    {
        // Como o banco: no máximo o teto + 1 linhas.
        var count = Math.Min(TransactionCount, maxTransactions + 1);
        var rows = Enumerable.Range(0, count)
            .Select(_ => new ExportedTransaction(new DateOnly(2026, 12, 1), "expense", 1, "Conta", null, null, null, null, null))
            .ToList();
        return Task.FromResult(Result.Success<IReadOnlyList<ExportedTransaction>>(rows));
    }

    public Task<Result<Unit>> DeleteAsync(CancellationToken cancellationToken)
    {
        Calls.Add("delete");
        return Task.FromResult(DeleteResult);
    }
}
