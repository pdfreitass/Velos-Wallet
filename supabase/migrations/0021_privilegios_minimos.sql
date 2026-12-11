-- Privilégios mínimos no schema public (spec 021, achado VW-14; previne a classe do VW-03).
--
-- O Supabase dá, por padrão, TODOS os privilégios de toda tabela nova a anon e authenticated, e
-- EXECUTE de toda função nova a todo mundo. Foi assim que reserve_login_attempt ficou exposta
-- (VW-03). A partir daqui vale o contrário: nada é concedido sem uma linha "grant" explícita na
-- migration que cria o objeto.
--
-- Quem usa o quê (conferido no código da API):
--  * anon: NADA. A API não roda mais como anon (o bloqueio de login usa velos_lockout, 0020).
--  * authenticated: select/insert/update/delete nas tabelas (a RLS decide as linhas), select nas
--    views, e EXECUTE só em save_push_subscription e clear_my_login_failures.
--  * velos_jobs (0017, 0019) e velos_lockout (0020): só as funções que já receberam por grant.
--
-- TRUNCATE ignora a RLS: com ele, um authenticated apagaria a tabela inteira, de todos os
-- usuários. TRIGGER e REFERENCES também não têm uso. Os três saem.

-- 1. Objetos futuros ---------------------------------------------------------------------------

alter default privileges for role postgres in schema public
  revoke all on tables from anon, authenticated;
alter default privileges for role postgres in schema public
  revoke all on sequences from anon, authenticated;
alter default privileges for role postgres in schema public
  revoke execute on functions from public, anon, authenticated;

-- O EXECUTE de PUBLIC em toda função nova é um padrão GLOBAL do Postgres: a forma "in schema"
-- acima não o desfaz (documentação do ALTER DEFAULT PRIVILEGES). Sem esta linha, a próxima
-- função security definer que esquecesse o revoke repetiria o VW-03 (revisão de segurança).
alter default privileges for role postgres revoke execute on functions from public;

-- 2. Tabelas e views atuais --------------------------------------------------------------------

revoke all on all tables in schema public from anon;
revoke all on all sequences in schema public from anon;

revoke truncate, references, trigger on all tables in schema public from authenticated;

-- Views de leitura: as quatro são agregadas (não atualizáveis), mas o grant de escrita não tem
-- motivo para existir.
revoke insert, update, delete on public.account_balances, public.monthly_summary,
  public.goal_progress, public.category_spending from authenticated;

-- push_subscriptions só se grava por save_push_subscription (security definer). A RLS já recusava
-- (não há policy de insert/update); agora o privilégio também não existe.
revoke insert, update on public.push_subscriptions from authenticated;

-- login_attempts já não tinha nada desde a 0005; repetir não custa e documenta.
revoke all on public.login_attempts from anon, authenticated;

-- 3. Funções atuais ----------------------------------------------------------------------------

-- Tira de todo mundo; depois devolve só o que a API usa como authenticated. Os grants a
-- velos_jobs e velos_lockout são explícitos e não são afetados por "from public".
-- handle_new_user e set_updated_at são funções de trigger: o trigger dispara sem checar EXECUTE.
revoke execute on all functions in schema public from public, anon, authenticated;

grant execute on function public.save_push_subscription(text, text, text) to authenticated;
grant execute on function public.clear_my_login_failures() to authenticated;

-- 4. O velos_api deixa de poder virar anon ---------------------------------------------------------

-- A API não assume mais o anon (0020: o bloqueio usa velos_lockout). Manter a porta só aumentaria o
-- que um bug na API alcançaria, porque o anon tem grants do Supabase em outros schemas (storage,
-- graphql). Voltar a API antiga exige desfazer esta linha e a 0020 (plan.md da spec 021).
revoke anon from velos_api;
