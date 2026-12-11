using Velos.Application.AccessKeys;
using Velos.Application.Auth;
using Velos.Application.Auth.SignIn;
using Velos.Application.Common;
using Velos.Domain.AccessKeys;

namespace Velos.Application.Tests.AccessKeys;

/// <summary>Spec 022: gerar (com a senha, RN8), listar e revogar chaves de acesso pessoais.</summary>
public class AccessKeyHandlersTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid SessionUser = Sessions.Valid.User.Id;
    private const string ProofSignOut = "sign-out:access-token-secreto";

    private readonly FakeAccessKeyStore _store = new();
    private readonly FakeIdentityProvider _identity = new();
    private readonly FakeLoginLockout _lockout = new();

    private CreateAccessKeyHandler CreateHandler(Guid userId)
    {
        var user = new FakeUserContext { UserId = userId };
        var time = new FixedTimeProvider(Now);
        var signIn = new SignInHandler(new SignInValidator(), _lockout, _identity, time);
        return new CreateAccessKeyHandler(
            new CreateAccessKeyValidator(), new PasswordProof(signIn, user, _identity), _store, _identity, time);
    }

    [Fact]
    public async Task The_key_is_returned_once_and_the_database_only_gets_its_hash()
    {
        var result = await CreateHandler(SessionUser).HandleAsync(
            new CreateAccessKeyCommand("  Hermes no Telegram ", null, "senha-certa"), default);

        Assert.True(result.IsSuccess);
        var created = result.Value;
        Assert.True(AccessKeyFormat.IsWellFormed(created.Token));
        var saved = Assert.Single(_store.Created);
        Assert.Equal("Hermes no Telegram", saved.Name);
        Assert.Equal(AccessKeyFormat.Hash(created.Token), saved.TokenHash);
        Assert.Equal(created.Token[^4..], saved.LastFour);
        Assert.Equal(Now.AddDays(AccessKeyRules.DefaultValidityDays), saved.ExpiresAt);
        Assert.Equal(created.ExpiresAt, saved.ExpiresAt);
        Assert.DoesNotContain(created.Token, saved.Name, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_password_goes_through_the_login_path_and_the_proof_session_is_closed()
    {
        await CreateHandler(SessionUser).HandleAsync(new CreateAccessKeyCommand("Chave", 365, "senha-certa"), default);

        Assert.Equal(["reserve:pedro@example.com"], _lockout.Calls.Take(1));
        Assert.Contains(ProofSignOut, _identity.Calls);
        Assert.Equal(Now.AddDays(365), Assert.Single(_store.Created).ExpiresAt);
    }

    [Theory]
    [InlineData(null, 90, "senha", "name", "Dê um nome à chave")]
    [InlineData("   ", 90, "senha", "name", "Dê um nome à chave")]
    [InlineData("12345678901234567890123456789012345678901", 90, "senha", "name", "Use no máximo 40 caracteres")]
    [InlineData("Chave", 7, "senha", "expiresInDays", "Escolha 30, 90 ou 365 dias")]
    [InlineData("Chave", 0, "senha", "expiresInDays", "Escolha 30, 90 ou 365 dias")]
    [InlineData("Chave", 90, "", "password", "Informe sua senha")]
    public async Task An_invalid_request_never_checks_the_password_nor_reaches_the_database(
        string? name, int days, string password, string field, string message)
    {
        var result = await CreateHandler(SessionUser).HandleAsync(new CreateAccessKeyCommand(name, days, password), default);

        Assert.Equal("validation_failed", result.Error!.Code);
        var errors = Assert.IsType<Dictionary<string, string[]>>(result.Error.Details!["errors"]);
        Assert.Equal([message], errors[field]);
        Assert.Empty(_identity.Calls);
        Assert.Empty(_store.Created);
    }

    [Fact]
    public async Task A_wrong_password_creates_nothing_and_counts_as_a_failed_attempt()
    {
        _identity.NextResult = Result.Failure<AuthSession>(AuthErrors.InvalidCredentials(null));

        var result = await CreateHandler(SessionUser).HandleAsync(new CreateAccessKeyCommand("Chave", 90, "errada"), default);

        Assert.Equal("wrong_password", result.Error!.Code);
        Assert.Contains("Google", result.Error.Message, StringComparison.Ordinal);
        Assert.Equal(["reserve:pedro@example.com"], _lockout.Calls);
        Assert.Empty(_store.Created);
    }

    [Fact]
    public async Task The_password_of_another_account_creates_nothing_and_its_session_is_closed()
    {
        var result = await CreateHandler(Guid.NewGuid()).HandleAsync(new CreateAccessKeyCommand("Chave", 90, "senha"), default);

        Assert.Equal("wrong_password", result.Error!.Code);
        Assert.Contains(ProofSignOut, _identity.Calls);
        Assert.Empty(_store.Created);
    }

    [Fact]
    public async Task A_refusal_from_the_database_still_closes_the_proof_session()
    {
        var limit = new AppError("limit_reached", ErrorKind.Conflict, "Você já tem 5 chaves ativas.");
        _store.CreateResult = Result.Failure<Guid>(limit);

        var result = await CreateHandler(SessionUser).HandleAsync(new CreateAccessKeyCommand("Sexta", 90, "senha"), default);

        Assert.Same(limit, result.Error);
        Assert.Contains(ProofSignOut, _identity.Calls);
    }

    [Fact]
    public async Task The_list_says_which_keys_are_active_expired_or_revoked()
    {
        _store.Keys =
        [
            new(Guid.NewGuid(), "Ativa", "abcd", Now.AddDays(-1), null, Now.AddDays(10), null),
            new(Guid.NewGuid(), "Vencida", "efgh", Now.AddDays(-40), Now.AddDays(-35), Now.AddDays(-10), null),
            new(Guid.NewGuid(), "Revogada", "ijkl", Now.AddDays(-5), null, Now.AddDays(25), Now.AddDays(-1)),
        ];

        var result = await new ListAccessKeysHandler(_store, new FixedTimeProvider(Now)).HandleAsync(default);

        Assert.Equal(
            [AccessKeyStatus.Active, AccessKeyStatus.Expired, AccessKeyStatus.Revoked],
            result.Value.Select(key => key.Status));
    }

    [Fact]
    public async Task Revoking_a_key_that_is_not_mine_is_not_found()
    {
        _store.RevokeResult = Result.Success(false);

        var result = await new RevokeAccessKeyHandler(_store).HandleAsync(Guid.NewGuid(), default);

        Assert.Equal("not_found", result.Error!.Code);
    }

    [Fact]
    public async Task Revoking_my_key_succeeds()
    {
        var id = Guid.NewGuid();

        var result = await new RevokeAccessKeyHandler(_store).HandleAsync(id, default);

        Assert.True(result.IsSuccess);
        Assert.Equal([id], _store.Revoked);
    }

    private sealed class FakeAccessKeyStore : IAccessKeyStore
    {
        public List<NewAccessKey> Created { get; } = [];

        public List<Guid> Revoked { get; } = [];

        public IReadOnlyList<AccessKeySummary> Keys { get; set; } = [];

        public Result<Guid>? CreateResult { get; set; }

        public Result<bool> RevokeResult { get; set; } = Result.Success(true);

        public Task<Result<IReadOnlyList<AccessKeySummary>>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(Keys));

        public Task<Result<Guid>> CreateAsync(NewAccessKey key, CancellationToken cancellationToken)
        {
            if (CreateResult is { } refused)
            {
                return Task.FromResult(refused);
            }

            Created.Add(key);
            return Task.FromResult(Result.Success(Guid.NewGuid()));
        }

        public Task<Result<bool>> RevokeAsync(Guid id, CancellationToken cancellationToken)
        {
            Revoked.Add(id);
            return Task.FromResult(RevokeResult);
        }
    }
}
