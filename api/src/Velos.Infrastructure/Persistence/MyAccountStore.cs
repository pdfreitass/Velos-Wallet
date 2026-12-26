using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Velos.Application.Abstractions;
using Velos.Application.Common;
using Velos.Application.Profiles;

namespace Velos.Infrastructure.Persistence;

/// <summary>
/// Os direitos do titular (spec 014). Tudo na sessão do usuário da request: a RLS e o filtro por
/// <c>auth.uid()</c> são as barreiras; nenhum método recebe id de fora.
/// </summary>
internal sealed class MyAccountStore(UserDbSession session, ILogger<MyAccountStore> logger) : IMyAccountStore
{
    public async Task<Result<Unit>> RenameAsync(string name, CancellationToken cancellationToken)
    {
        var rows = await StoreGuard.RunAsync(logger, "editar o nome do perfil", () =>
            session.AsUserAsync(
                (db, ct) => db.Database.ExecuteSqlAsync(
                    $"update public.profiles set name = {name} where id = (select auth.uid())", ct),
                cancellationToken));
        if (!rows.IsSuccess)
        {
            return Result.Failure<Unit>(rows.Error!);
        }

        return rows.Value == 1 ? Result.Success(Unit.Value) : Result.Failure<Unit>(CommonErrors.ProfileNotFound);
    }

    public Task<Result<string?>> ExportJsonAsync(int maxTransactions, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "exportar os dados", () =>
            session.AsUserAsync(
                // O banco monta e indenta o JSON uma vez só: cada tabela inteira, sem o user_id (é sempre
                // o mesmo, o de quem pede). push_subscriptions sai sem as chaves de cifra (p256dh, auth):
                // são do navegador. Acima do teto, nem monta (revisão de segurança: memória da API).
                (db, ct) => db.Database.SqlQuery<string?>($"""
                    select case when (select count(*) from public.transactions t where t.user_id = (select auth.uid())) > {maxTransactions}
                    then null else jsonb_pretty(jsonb_build_object(
                      'perfil', (select to_jsonb(p) - 'id' from public.profiles p where p.id = (select auth.uid())),
                      'contas', (select coalesce(jsonb_agg(to_jsonb(a) - 'user_id' order by a.created_at), '[]')
                                 from public.accounts a where a.user_id = (select auth.uid())),
                      'categorias', (select coalesce(jsonb_agg(to_jsonb(c) - 'user_id' order by c.created_at), '[]')
                                     from public.categories c where c.user_id = (select auth.uid())),
                      'movimentacoes', (select coalesce(jsonb_agg(to_jsonb(t) - 'user_id' order by t.date, t.created_at), '[]')
                                        from public.transactions t where t.user_id = (select auth.uid())),
                      'metas', (select coalesce(jsonb_agg(to_jsonb(g) - 'user_id' order by g.created_at), '[]')
                                from public.goals g where g.user_id = (select auth.uid())),
                      'aportes', (select coalesce(jsonb_agg(to_jsonb(gc) - 'user_id' order by gc.date, gc.created_at), '[]')
                                  from public.goal_contributions gc where gc.user_id = (select auth.uid())),
                      -- Spec 024 (b): qual aviso saiu de cada meta, e quando (L68).
                      'avisos_de_meta', (select coalesce(jsonb_agg(to_jsonb(n) - 'user_id' order by n.sent_on, n.kind), '[]')
                                         from public.goal_notices n where n.user_id = (select auth.uid())),
                      -- Spec 029: qual aviso de limite saiu de cada categoria, e quando (L68).
                      'avisos_de_limite', (select coalesce(jsonb_agg(to_jsonb(l) - 'user_id' order by l.sent_on, l.kind), '[]')
                                           from public.category_limit_notices l where l.user_id = (select auth.uid())),
                      -- Spec 030: as contas fixas e o que aconteceu em cada mês (sem lançamento = pulada).
                      'contas_fixas', (select coalesce(jsonb_agg(to_jsonb(f) - 'user_id' order by f.created_at), '[]')
                                       from public.fixed_items f where f.user_id = (select auth.uid())),
                      'meses_das_contas_fixas', (select coalesce(jsonb_agg(to_jsonb(m) - 'user_id' order by m.month, m.created_at), '[]')
                                                 from public.fixed_item_months m where m.user_id = (select auth.uid())),
                      'notificacoes', (select to_jsonb(r) - 'user_id' from public.reminder_settings r
                                       where r.user_id = (select auth.uid())),
                      'aparelhos_com_notificacao', (select coalesce(jsonb_agg(
                                                      jsonb_build_object('endereco', s.endpoint, 'criado_em', s.created_at)
                                                      order by s.created_at), '[]')
                                                    from public.push_subscriptions s where s.user_id = (select auth.uid())),
                      -- Spec 022 (RN13): as chaves de acesso, sem o hash (authenticated nem o enxerga).
                      'chaves_de_acesso', (select coalesce(jsonb_agg(jsonb_build_object(
                                             'nome', k.name, 'final', k.last_four, 'criada_em', k.created_at,
                                             'ultimo_uso', k.last_used_at, 'vence_em', k.expires_at,
                                             'revogada_em', k.revoked_at) order by k.created_at), '[]')
                                           from public.personal_access_tokens k where k.user_id = (select auth.uid()))
                    )) end as "Value"
                    """).SingleAsync(ct),
                cancellationToken));

    public Task<Result<IReadOnlyList<ExportedTransaction>>> ExportTransactionsAsync(int maxTransactions, CancellationToken cancellationToken) =>
        StoreGuard.RunAsync<IReadOnlyList<ExportedTransaction>>(logger, "exportar as movimentações", async () =>
            await session.AsUserAsync(
                (db, ct) => db.Database.SqlQuery<ExportedTransaction>($"""
                    select t.date as "Date", t.type::text as "Type", t.amount_cents as "AmountCents",
                           a.name as "Account", ta.name as "TransferAccount", c.name as "Category",
                           t.description as "Description", t.installment_number::int as "InstallmentNumber",
                           t.installment_count::int as "InstallmentCount"
                    from public.transactions t
                    join public.accounts a on a.id = t.account_id
                    left join public.accounts ta on ta.id = t.transfer_account_id
                    left join public.categories c on c.id = t.category_id
                    where t.user_id = (select auth.uid())
                    order by t.date, t.created_at
                    limit {maxTransactions + 1}
                    """).ToListAsync(ct),
                cancellationToken));

    public Task<Result<Unit>> DeleteAsync(CancellationToken cancellationToken) =>
        StoreGuard.RunAsync(logger, "encerrar a conta", async () =>
        {
            // Papel próprio e sessão viva (0024): a função não roda como authenticated.
            await session.AsAccountCloserAsync(
                (db, ct) => db.Database.ExecuteSqlAsync($"select public.delete_my_account()", ct),
                cancellationToken);
            return Unit.Value;
        });
}
