-- Encerrar a própria conta (spec 014, RN3 e RN4; ADR 0030; achado VW-40 da auditoria de 2026-12-11).
--
-- A API não tem service_role (regra do projeto): quem apaga do auth.users é esta função, que roda
-- como o dono (postgres) e só alcança QUEM CHAMA. Ela não recebe parâmetro: não existe "apagar o
-- usuário X", só "apagar a mim". O id vem de auth.uid(), isto é, do JWT que a API já validou e pôs
-- em request.jwt.claims dentro da transação (UserDbSession.AsAccountCloserAsync).
--
-- Duas barreiras a mais (revisão de segurança da spec 014):
--  1. Papel próprio, velos_account_closer (nologin, noinherit), no desenho do velos_lockout (0020).
--     authenticated NÃO executa: é o papel do Data API (PostgREST) e de todo store da API. Assim,
--     nem um access token pelo /rest/v1/rpc, nem uma injeção SQL num store, chegam aqui sem a API
--     ter reconferido a senha.
--  2. A sessão do JWT (claim session_id) tem de existir em auth.sessions e ser do mesmo usuário.
--     Forjar só o "sub" nos claims não basta: é preciso o id de uma sessão viva da vítima.
--
-- O que cai junto, pelas FKs on delete cascade (conferido em produção em 2026-12-11): profiles,
-- accounts, categories, transactions, goals, goal_contributions, push_subscriptions,
-- reminder_settings e, no auth, identities, sessions, one_time_tokens, mfa_*, oauth_* e webauthn_*.
-- Sem FK, apagados à mão (conferido no catálogo de produção em 2026-12-11):
--  - auth.refresh_tokens.user_id (varchar; só o session_id tem FK);
--  - auth.flow_state.user_id (o PKCE do login com Google; pode guardar tokens do provedor);
--  - public.login_attempts (só o hash do email), pelo mesmo login_email_hash do bloqueio.
-- O que NÃO sai no ato, e a política de privacidade diz: auth.audit_log_entries (registro técnico
-- do Supabase, vazio em produção em 2026-12-11) e os backups cifrados.

create role velos_account_closer with nologin noinherit nobypassrls;

comment on role velos_account_closer is
  'Encerrar a conta (spec 014): a API assume este papel só para delete_my_account, depois de reconferir a senha. Nenhuma tabela.';

-- Só pode ASSUMIR o papel (set true), nunca herdá-lo (inherit false). Mesmo padrão da 0017 e da 0020.
grant velos_account_closer to velos_api with inherit false, set true;
grant usage on schema public to velos_account_closer;

create function public.delete_my_account()
returns void
language plpgsql
security definer
set search_path = ''
as $$
declare
  v_user    uuid := auth.uid();
  v_session text := auth.jwt() ->> 'session_id';
begin
  if v_user is null or v_session is null or not exists (
    select 1 from auth.sessions s where s.id::text = v_session and s.user_id = v_user
  ) then
    raise exception 'sem sessão válida' using errcode = '42501';
  end if;

  delete from public.login_attempts la
  where la.email_hash = public.login_email_hash((select u.email from auth.users u where u.id = v_user));
  delete from auth.flow_state where user_id = v_user;
  delete from auth.refresh_tokens where user_id = v_user::text;
  delete from auth.users where id = v_user;
end;
$$;

-- Grant explícito (ADR 0028): só o papel do encerramento. Nem authenticated, nem anon, nem os
-- outros velos_*, nem o service_role (que o padrão do Supabase daria por schema).
revoke all on function public.delete_my_account() from public, anon, authenticated, service_role;
grant execute on function public.delete_my_account() to velos_account_closer;
