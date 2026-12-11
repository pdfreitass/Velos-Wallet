-- Spec 022 — Chave de acesso pessoal (ADR 0031).
--
-- O assistente manda `Authorization: Bearer vw_pat_…`; a API calcula o SHA-256 e pergunta ao banco
-- de quem é a chave. A chave em claro nunca chega aqui: só o hash e os 4 últimos caracteres.
--
-- Três barreiras, no molde da 0020 e da 0024 (ADR 0028):
--   1. `authenticated` (o papel do Data API e de todo store da API) só LÊ as colunas sem o hash e só
--      REVOGA. Não insere: senão um access token roubado, que vale 1 hora, viraria pelo Data API uma
--      chave de até 1 ano.
--   2. Criar a chave é `create_personal_access_token`, no papel próprio `velos_pat_issuer`, que a
--      API assume só depois de reconferir a senha. Exige a sessão viva do claim `session_id`, como
--      a delete_my_account (0024).
--   3. Resolver a chave é `resolve_personal_access_token`, no papel `velos_pat_resolver`, assumido
--      antes de haver usuário (molde do velos_lockout). Nada é do `anon`.
--
-- Só DÁ privilégios novos: a API em produção continua funcionando antes do deploy (L53).

create role velos_pat_resolver with nologin noinherit nobypassrls;
comment on role velos_pat_resolver is
  'Chave de acesso (spec 022): a API assume este papel só para resolve_personal_access_token, antes de haver usuário. Nenhuma tabela.';
grant velos_pat_resolver to velos_api with inherit false, set true;
grant usage on schema public to velos_pat_resolver;

create role velos_pat_issuer with nologin noinherit nobypassrls;
comment on role velos_pat_issuer is
  'Chave de acesso (spec 022): a API assume este papel só para create_personal_access_token, depois de reconferir a senha. Nenhuma tabela.';
grant velos_pat_issuer to velos_api with inherit false, set true;
grant usage on schema public to velos_pat_issuer;

create table public.personal_access_tokens (
  id            uuid        primary key default gen_random_uuid(),
  user_id       uuid        not null references auth.users (id) on delete cascade,
  -- L55: o trim só no limite de baixo; o de cima mede o texto bruto.
  name          text        not null check (length(trim(name)) > 0 and length(name) <= 40),
  token_hash    bytea       not null unique check (octet_length(token_hash) = 32),  -- SHA-256
  last_four     text        not null check (last_four ~ '^[A-Za-z0-9_-]{4}$'),
  expires_at    timestamptz not null,
  revoked_at    timestamptz,
  last_used_at  timestamptz,
  created_at    timestamptz not null default now(),
  updated_at    timestamptz not null default now(),
  -- RN3: validade obrigatória, de no máximo um ano (366 dias cobre o ano bissexto).
  constraint personal_access_tokens_expiry
    check (expires_at > created_at and expires_at <= created_at + interval '366 days')
);
comment on table public.personal_access_tokens is
  'Chaves de acesso pessoais (spec 022). Criar só por create_personal_access_token; o hash nunca sai para authenticated.';

create index personal_access_tokens_user_id_idx on public.personal_access_tokens (user_id);

create trigger personal_access_tokens_set_updated_at before update on public.personal_access_tokens
  for each row execute function public.set_updated_at();

alter table public.personal_access_tokens enable row level security;

-- Ler as próprias chaves, sem o hash (grant por coluna abaixo).
create policy "personal_access_tokens_select_own" on public.personal_access_tokens
  for select to authenticated using (user_id = (select auth.uid()));

-- Revogar: só a linha ainda ativa vira revogada, com a data de agora ou de antes. "Desrevogar"
-- (voltar a null) ou revogar no futuro (a chave seguiria valendo) não passam no check.
create policy "personal_access_tokens_revoke_own" on public.personal_access_tokens
  for update to authenticated
  using (user_id = (select auth.uid()) and revoked_at is null)
  with check (user_id = (select auth.uid()) and revoked_at is not null and revoked_at <= now());

revoke all on table public.personal_access_tokens from public, anon, authenticated;
grant select (id, user_id, name, last_four, expires_at, revoked_at, last_used_at, created_at, updated_at)
  on public.personal_access_tokens to authenticated;
grant update (revoked_at) on public.personal_access_tokens to authenticated;

-- Resolve a chave ativa (nem revogada, nem vencida) e devolve o dono. Sem linha = chave inválida,
-- qualquer que seja o motivo (RN5). O último uso é gravado no máximo uma vez por minuto (RN11):
-- sem isso, cada leitura do assistente seria também uma escrita.
create function public.resolve_personal_access_token(p_token_hash bytea)
returns table (user_id uuid, email text, token_id uuid)
language plpgsql
security definer
set search_path = ''
as $$
#variable_conflict use_column
declare
  v_row public.personal_access_tokens;
begin
  if p_token_hash is null or octet_length(p_token_hash) <> 32 then
    return;
  end if;

  select t.* into v_row
  from public.personal_access_tokens t
  where t.token_hash = p_token_hash and t.revoked_at is null and t.expires_at > now()
    -- Conta banida no Auth não entra pela chave, como não entra pela senha.
    and not exists (select 1 from auth.users u where u.id = t.user_id and u.banned_until > now());
  if not found then
    return;
  end if;

  if v_row.last_used_at is null or v_row.last_used_at < now() - interval '1 minute' then
    update public.personal_access_tokens t set last_used_at = now() where t.id = v_row.id;
  end if;

  return query
    select v_row.user_id, u.email::text, v_row.id
    from auth.users u
    where u.id = v_row.user_id;
end;
$$;

-- Cria a chave de quem chama. A API só chega aqui depois de reconferir a senha (RN8); o banco
-- exige, além do sub, a sessão viva do claim session_id: forjar só o sub não basta (L59).
create function public.create_personal_access_token(
  p_name text, p_token_hash bytea, p_last_four text, p_expires_at timestamptz)
returns uuid
language plpgsql
security definer
set search_path = ''
as $$
declare
  v_user    uuid := auth.uid();
  v_session text := auth.jwt() ->> 'session_id';
  v_id      uuid;
begin
  if v_user is null or v_session is null or not exists (
    select 1 from auth.sessions s where s.id::text = v_session and s.user_id = v_user) then
    raise exception 'sem sessão válida' using errcode = '42501';
  end if;

  if p_expires_at is null
     or p_expires_at < now() + interval '1 day'
     or p_expires_at > now() + interval '366 days' then
    raise exception 'validade fora do intervalo' using errcode = '22023';
  end if;

  -- Duas criações paralelas da mesma pessoa esperam uma pela outra (L25): sem isso, as duas
  -- contariam 4 ativas e passariam do teto juntas.
  perform pg_advisory_xact_lock(hashtextextended('pat:' || v_user::text, 0));

  -- RN9: revogadas ou vencidas há mais de 30 dias saem sozinhas.
  delete from public.personal_access_tokens t
  where t.user_id = v_user
    and least(coalesce(t.revoked_at, 'infinity'::timestamptz), t.expires_at) < now() - interval '30 days';

  if (select count(*) from public.personal_access_tokens t
      where t.user_id = v_user and t.revoked_at is null and t.expires_at > now()) >= 5 then
    raise exception 'limite de chaves ativas' using errcode = '54000', hint = 'personal_access_tokens';
  end if;

  if (select count(*) from public.personal_access_tokens t where t.user_id = v_user) >= 50 then
    raise exception 'limite de chaves guardadas' using errcode = '54000', hint = 'personal_access_tokens_stored';
  end if;

  insert into public.personal_access_tokens (user_id, name, token_hash, last_four, expires_at)
  values (v_user, p_name, p_token_hash, p_last_four, p_expires_at)
  returning id into v_id;

  return v_id;
end;
$$;

revoke all on function public.resolve_personal_access_token(bytea) from public, anon, authenticated, service_role;
grant execute on function public.resolve_personal_access_token(bytea) to velos_pat_resolver;

revoke all on function public.create_personal_access_token(text, bytea, text, timestamptz)
  from public, anon, authenticated, service_role;
grant execute on function public.create_personal_access_token(text, bytea, text, timestamptz) to velos_pat_issuer;
