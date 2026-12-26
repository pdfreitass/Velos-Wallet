using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Velos.Application.Accounts;
using Velos.Domain.Accounts;
using Velos.Infrastructure.Persistence;

namespace Velos.Infrastructure.IntegrationTests;

/// <summary>Spec 014 (LGPD, VW-40): o que sai na exportação e a correção do nome, no banco de verdade.</summary>
public class MyAccountStoreTests
{
    [DatabaseFact(RequiresTestUser = true, RequiresFreshUser = true)]
    public async Task The_export_carries_my_data_and_nothing_of_anyone_else()
    {
        await using var me = StoreTestContext.Me();
        await using var other = StoreTestContext.Fresh();
        var mine = StoreTestContext.UniqueName("Minha");
        var theirs = StoreTestContext.UniqueName("Alheia");
        var myAccount = (await me.Accounts.CreateAsync(me.UserId, new NewAccount(mine, AccountType.Cash, 0), default)).Value;
        var otherAccount = (await other.Accounts.CreateAsync(other.UserId, new NewAccount(theirs, AccountType.Cash, 0), default)).Value;
        try
        {
            await me.AddTransactionAsync("expense", myAccount, 1234);
            var store = new MyAccountStore(me.Session, NullLogger<MyAccountStore>.Instance);

            var json = await store.ExportJsonAsync(Application.Profiles.ExportMyDataHandler.MaxTransactions, default);
            var csvRows = await store.ExportTransactionsAsync(Application.Profiles.ExportMyDataHandler.MaxTransactions, default);

            Assert.True(json.IsSuccess);
            Assert.NotNull(json.Value);
            Assert.Contains(mine, json.Value, StringComparison.Ordinal);
            Assert.DoesNotContain(theirs, json.Value, StringComparison.Ordinal);
            Assert.DoesNotContain(other.UserId.ToString(), json.Value, StringComparison.Ordinal);
            using var document = JsonDocument.Parse(json.Value);
            foreach (var list in new[] { "contas", "categorias", "movimentacoes", "metas", "aportes", "avisos_de_meta", "avisos_de_limite", "contas_fixas", "meses_das_contas_fixas", "aparelhos_com_notificacao", "chaves_de_acesso" })
            {
                Assert.Equal(JsonValueKind.Array, document.RootElement.GetProperty(list).ValueKind);
            }

            // O user_id não vai (é sempre o de quem pede); nem as chaves de cifra do push.
            Assert.DoesNotContain("\"user_id\"", json.Value, StringComparison.Ordinal);
            Assert.DoesNotContain("p256dh", json.Value, StringComparison.Ordinal);
            // Das chaves de acesso, nem o hash (spec 022, RN13).
            Assert.DoesNotContain("token_hash", json.Value, StringComparison.Ordinal);
            Assert.Contains(csvRows.Value, row => row.Account == mine && row.AmountCents == 1234 && row.Type == "expense");
            Assert.DoesNotContain(csvRows.Value, row => row.Account == theirs);

            // Acima do teto o banco nem monta o JSON, e o CSV para na linha a mais.
            Assert.Null((await store.ExportJsonAsync(0, default)).Value);
            Assert.Single((await store.ExportTransactionsAsync(0, default)).Value);
        }
        finally
        {
            await me.Accounts.DeleteAsync(me.UserId, myAccount, default);
            await other.Accounts.DeleteAsync(other.UserId, otherAccount, default);
        }
    }

    [DatabaseFact(RequiresTestUser = true)]
    public async Task The_name_is_corrected_only_on_my_profile()
    {
        await using var me = StoreTestContext.Me();
        var store = new MyAccountStore(me.Session, NullLogger<MyAccountStore>.Instance);
        var before = await new ProfileReader(me.Session, new FakeUserContext(me.UserId), NullLogger<ProfileReader>.Instance)
            .GetCurrentAsync(default);
        try
        {
            var result = await store.RenameAsync("Nome Corrigido", default);
            var after = await new ProfileReader(me.Session, new FakeUserContext(me.UserId), NullLogger<ProfileReader>.Instance)
                .GetCurrentAsync(default);

            Assert.True(result.IsSuccess);
            Assert.Equal("Nome Corrigido", after.Value.Name);
        }
        finally
        {
            await store.RenameAsync(before.Value.Name, default);
        }
    }

    [DatabaseFact]
    public async Task A_user_without_a_profile_gets_profile_not_found()
    {
        await using var stranger = StoreTestContext.Stranger();
        var store = new MyAccountStore(stranger.Session, NullLogger<MyAccountStore>.Instance);

        var result = await store.RenameAsync("Ninguém", default);

        Assert.Equal("profile_not_found", result.Error!.Code);
    }
}
