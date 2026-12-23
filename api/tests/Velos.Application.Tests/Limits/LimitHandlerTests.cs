using Velos.Application.Abstractions;
using Velos.Application.Categories;
using Velos.Application.Common;
using Velos.Application.Limits;
using Velos.Application.Simulation;
using Velos.Application.Tests.Categories;
using Velos.Domain.Categories;

namespace Velos.Application.Tests.Limits;

/// <summary>Spec 029: ler os limites do mês (RN2 a RN5) e gravar, mudar e tirar (RN1).</summary>
public class LimitHandlerTests
{
    private static readonly Guid Me = FakeUserContext.DefaultUserId;

    /// <summary>10/12/2026 em São Paulo.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 15, 0, 0, TimeSpan.Zero);

    private readonly FakeLimitStore _limits = new();
    private readonly FakeAverages _averages = new();
    private readonly FakeCategoryStore _categories = new();

    private GetMonthLimitsHandler Reader(DateTimeOffset? now = null) =>
        new(new FakeUserContext(), _limits, _averages, new FixedTimeProvider(now ?? Now));

    private SetCategoryLimitHandler Setter() =>
        new(new CategoryLimitInputValidator(), new FakeUserContext(), _categories, _limits);

    private RemoveCategoryLimitHandler Remover() => new(new FakeUserContext(), _limits);

    [Fact]
    public async Task Ca1_ca2_each_category_says_what_is_left_or_exceeded()
    {
        _limits.Rows = [Row("Mercado", 50_000, 32_000), Row("Lazer", 50_000, 50_000), Row("Uber", 50_000, 50_001), Row("Saúde", null, 9_900)];

        var month = (await Reader().HandleAsync(default)).Value!;

        Assert.Equal("2026-12", month.Month);
        Assert.Equal(
            [
                new LimitProgress(50_000, 18_000, 0, LimitStatus.Within),
                new LimitProgress(50_000, 0, 0, LimitStatus.Near),
                new LimitProgress(50_000, 0, 1, LimitStatus.Over),
                null,
            ],
            month.Items.Select(item => item.Limit));
        Assert.Equal(9_900, month.Items[3].SpentCents);
    }

    /// <summary>CA5: o mês é o de São Paulo, e a janela da sugestão são os 3 meses completos antes dele.</summary>
    [Fact]
    public async Task Ca5_the_month_turns_in_sao_paulo_not_in_utc()
    {
        // 01/01/2027 às 02:00 UTC ainda é 31/12/2026 às 23:00 em São Paulo.
        var month = (await Reader(new DateTimeOffset(2027, 1, 1, 2, 0, 0, TimeSpan.Zero)).HandleAsync(default)).Value!;

        Assert.Equal("2026-12", month.Month);
        Assert.Equal(["list:2026-12-01"], _limits.Calls);
        Assert.Equal(["2026-09-01..2026-12-01"], _averages.Calls);
    }

    [Fact]
    public async Task Ca4_the_suggestion_is_the_average_and_absent_without_history()
    {
        var market = Row("Mercado", null, 0);
        _limits.Rows = [market, Row("Lazer", null, 0)];
        _averages.Rows =
        [
            new CategoryAverage(market.CategoryId, "Mercado", "#E8833A", "tag", 3, 48_000),
            new CategoryAverage(null, null, null, null, 3, 7_000),   // "Sem categoria" não tem limite
        ];

        var items = (await Reader().HandleAsync(default)).Value!.Items;

        Assert.Equal([48_000L, null], items.Select(item => item.SuggestionCents));
    }

    [Fact]
    public async Task A_database_failure_is_passed_on()
    {
        _limits.Failure = CommonErrors.DatabaseUnavailable;
        Assert.Equal(CommonErrors.DatabaseUnavailable, (await Reader().HandleAsync(default)).Error);
        Assert.Equal(CommonErrors.DatabaseUnavailable, (await Remover().HandleAsync(Guid.NewGuid(), default)).Error);

        _limits.Failure = null;
        _averages.Failure = CommonErrors.DatabaseUnavailable;
        Assert.Equal(CommonErrors.DatabaseUnavailable, (await Reader().HandleAsync(default)).Error);
    }

    [Fact]
    public async Task A_valid_limit_is_saved_for_the_owner()
    {
        var market = Category(CategoryType.Expense);

        Assert.True((await Setter().HandleAsync(market, 50_000, default)).IsSuccess);
        Assert.Equal([$"set:{Me}:{market}:50000"], _limits.Calls);
    }

    [Theory]
    [InlineData(0, "Informe um valor maior que zero")]
    [InlineData(-1, "Informe um valor maior que zero")]
    [InlineData(100_000_000_000, "O valor máximo é R$ 999.999.999,99")]
    public async Task Ca8_zero_negative_and_above_the_ceiling_are_refused(long cents, string message)
    {
        var result = await Setter().HandleAsync(Category(CategoryType.Expense), cents, default);

        AssertLimitError(result, message);
        Assert.Empty(_limits.Calls);
    }

    [Fact]
    public async Task Ca8_an_income_category_cannot_have_a_limit()
    {
        var result = await Setter().HandleAsync(Category(CategoryType.Income), 50_000, default);

        AssertLimitError(result, "Só categorias de despesa podem ter limite");
        Assert.Empty(_limits.Calls);
    }

    /// <summary>CA-seg: a categoria de outra pessoa responde como inexistente.</summary>
    [Fact]
    public async Task Another_persons_category_is_not_found()
    {
        var hers = Category(CategoryType.Expense, owner: Guid.NewGuid());

        Assert.Equal(CategoryErrors.NotFound, (await Setter().HandleAsync(hers, 50_000, default)).Error);
        Assert.Empty(_limits.Calls);

        _limits.Exists = false;
        Assert.Equal(CategoryErrors.NotFound, (await Remover().HandleAsync(hers, default)).Error);
    }

    /// <summary>Excluída noutra aba entre a leitura e a gravação.</summary>
    [Fact]
    public async Task A_category_deleted_meanwhile_is_not_found()
    {
        _limits.Exists = false;
        Assert.Equal(CategoryErrors.NotFound, (await Setter().HandleAsync(Category(CategoryType.Expense), 50_000, default)).Error);
    }

    [Fact]
    public async Task Removing_writes_no_limit()
    {
        var market = Guid.NewGuid();

        Assert.True((await Remover().HandleAsync(market, default)).IsSuccess);
        Assert.Equal([$"set:{Me}:{market}:"], _limits.Calls);
    }

    private static void AssertLimitError(Result<Unit> result, string message)
    {
        Assert.Equal(ErrorKind.Validation, result.Error!.Kind);
        var fields = Assert.IsType<Dictionary<string, string[]>>(result.Error.Details!["errors"]);
        Assert.Equal([message], Assert.Contains("limitCents", (IReadOnlyDictionary<string, string[]>)fields));
    }

    private Guid Category(CategoryType type, Guid? owner = null) =>
        _categories.Add(owner ?? Me, new CategorySummary(Guid.NewGuid(), "Mercado", type, "#E8833A", "tag")).Id;

    private static CategoryLimitRow Row(string name, long? limit, long spent) =>
        new(Guid.NewGuid(), name, "#E8833A", "tag", limit, spent);

    private sealed class FakeLimitStore : ICategoryLimitStore
    {
        public IReadOnlyList<CategoryLimitRow> Rows { get; set; } = [];

        public AppError? Failure { get; set; }

        public bool Exists { get; set; } = true;

        public List<string> Calls { get; } = [];

        public Task<Result<IReadOnlyList<CategoryLimitRow>>> ListAsync(Guid userId, DateOnly monthStart, CancellationToken cancellationToken)
        {
            Calls.Add($"list:{monthStart:yyyy-MM-dd}");
            return Task.FromResult(Failure is null ? Result.Success(Rows) : Result.Failure<IReadOnlyList<CategoryLimitRow>>(Failure));
        }

        public Task<Result<bool>> SetAsync(Guid userId, Guid categoryId, long? limitCents, CancellationToken cancellationToken)
        {
            Calls.Add($"set:{userId}:{categoryId}:{limitCents}");
            return Task.FromResult(Failure is null ? Result.Success(Exists) : Result.Failure<bool>(Failure));
        }
    }

    private sealed class FakeAverages : ISimulationStore
    {
        public IReadOnlyList<CategoryAverage> Rows { get; set; } = [];

        public AppError? Failure { get; set; }

        public List<string> Calls { get; } = [];

        public Task<Result<IReadOnlyList<CategoryAverage>>> GetAveragesAsync(
            Guid userId, DateOnly windowStart, DateOnly windowEnd, CancellationToken cancellationToken)
        {
            Calls.Add($"{windowStart:yyyy-MM-dd}..{windowEnd:yyyy-MM-dd}");
            return Task.FromResult(Failure is null ? Result.Success(Rows) : Result.Failure<IReadOnlyList<CategoryAverage>>(Failure));
        }
    }
}
