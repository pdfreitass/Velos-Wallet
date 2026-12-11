-- Bloqueio de login fora do alcance de quem tem a chave publicável (spec 021, achado VW-03).
--
-- Problema: a 0008 deu EXECUTE de reserve_login_attempt a anon e authenticated, porque a API
-- chamava a função como anon antes do login. Só que anon é o papel de QUALQUER pessoa com a chave
-- publicável (pública por definição): pelo Data API, qualquer um podia chamar a função com o email
-- de outra pessoa e bloquear o login dela por 10 minutos, de novo e de novo.
--
-- Agora:
--  1. Papel velos_lockout (nologin, noinherit), no mesmo desenho do velos_jobs (0017): a API o
--     assume dentro da transação e ele só pode executar esta função. Nenhuma tabela.
--  2. anon e authenticated perdem o EXECUTE. Pela chave publicável, a função deixa de existir.
--  3. Email com mais de 320 caracteres é recusado (o limite da API é 254): ninguém enche a
--     tabela com hashes de textos enormes.
--
-- A limpeza preguiçosa da 0008 continua: cada chamada apaga as linhas com mais de 1 dia sem
-- bloqueio ativo. Com a função só pela API (30 tentativas/min por IP), a tabela não cresce sem
-- limite, e um job separado de limpeza seria código a mais sem ganho.

create role velos_lockout with nologin noinherit nobypassrls;

comment on role velos_lockout is
  'Bloqueio de login (spec 021): a API assume este papel só para reserve_login_attempt. Nenhuma tabela.';

-- Só pode ASSUMIR o papel (set true), nunca herdá-lo (inherit false). Mesmo padrão da 0007 e da 0017.
grant velos_lockout to velos_api with inherit false, set true;
grant usage on schema public to velos_lockout;

create or replace function public.reserve_login_attempt(p_email text)
returns table (failed_count integer, locked_until timestamptz, allowed boolean)
language plpgsql
security definer
set search_path = ''
as $$
#variable_conflict use_column
declare
  v_hash text;
  v_row  public.login_attempts;
begin
  -- RFC 5321: 254 no caminho, 320 no máximo teórico. Acima disso não é email.
  if p_email is null or length(p_email) > 320 then
    raise exception 'email inválido para o bloqueio de login'
      using errcode = '22023'; -- invalid_parameter_value
  end if;

  v_hash := public.login_email_hash(p_email);

  -- Limpeza preguiçosa (mesma regra da 0005 e da 0008).
  delete from public.login_attempts
  where updated_at < now() - interval '1 day'
    and (locked_until is null or locked_until <= now());

  insert into public.login_attempts (email_hash, failed_count)
  values (v_hash, 0)
  on conflict (email_hash) do nothing;

  -- Trava a linha até o fim da transação: as tentativas paralelas do mesmo email esperam aqui.
  select * into v_row from public.login_attempts la where la.email_hash = v_hash for update;

  if v_row.locked_until > now() then
    return query select v_row.failed_count, v_row.locked_until, false;
    return;
  end if;

  update public.login_attempts la set
    failed_count = case when la.locked_until is not null then 1   -- bloqueio expirou: recomeça
                        else la.failed_count + 1 end,
    locked_until = null
  where la.email_hash = v_hash
  returning * into v_row;

  -- A 5ª tentativa ainda vai ao Supabase; se a senha estiver certa, o login zera o bloqueio.
  if v_row.failed_count >= 5 then
    update public.login_attempts la
    set locked_until = now() + interval '10 minutes'
    where la.email_hash = v_hash
    returning * into v_row;
  end if;

  return query select v_row.failed_count, v_row.locked_until, true;
end;
$$;

revoke all on function public.reserve_login_attempt(text) from public, anon, authenticated;
grant execute on function public.reserve_login_attempt(text) to velos_lockout;

-- Devolve a tentativa quando o Supabase recusa o CAPTCHA (revisão de segurança da spec 021).
-- O GoTrue confere o CAPTCHA ANTES da senha: um captcha_failed não testou senha nenhuma. Sem a
-- devolução, cinco pedidos com token falso bloqueariam o email de qualquer pessoa sem custo. Só o
-- velos_lockout executa, e a API só chama depois de o GoTrue responder captcha_failed.
create or replace function public.release_login_attempt(p_email text)
returns void
language plpgsql
security definer
set search_path = ''
as $$
begin
  if p_email is null or length(p_email) > 320 then
    raise exception 'email inválido para o bloqueio de login'
      using errcode = '22023';
  end if;

  update public.login_attempts la set
    failed_count = greatest(la.failed_count - 1, 0),
    locked_until = case when la.failed_count - 1 < 5 then null else la.locked_until end
  where la.email_hash = public.login_email_hash(p_email);
end;
$$;

revoke all on function public.release_login_attempt(text) from public, anon, authenticated;
grant execute on function public.release_login_attempt(text) to velos_lockout;
