-- Cotas por usuário (spec 021, achado VW-08).
--
-- Sem teto, uma conta só (de um robô ou de alguém mal-intencionado) podia criar linhas sem fim:
-- o banco do plano gratuito tem 500 MB, e as listas de contas e categorias não são paginadas.
-- Com as cotas, as listas também ficam limitadas por construção.
--
-- Tetos (folgados para uso humano; em produção o maior usuário tem 6 contas, 14 categorias,
-- 4 metas e 81 lançamentos num dia, por importação):
--   contas 50 · categorias 200 · metas 100 (no total)
--   lançamentos 5.000 e aportes 1.000 criados nas últimas 24 horas
-- Aparelhos de push já têm teto de 10 (0018).
--
-- Erro: SQLSTATE 54000 (program_limit_exceeded). A API traduz em 409 "limite atingido".

create or replace function public.enforce_user_quota()
returns trigger
language plpgsql
set search_path = ''
as $$
declare
  v_limit  integer  := tg_argv[0]::integer;
  v_window interval := nullif(tg_argv[1], '')::interval;  -- vazio = total, sem janela
  v_count  integer;
begin
  -- Duas gravações paralelas do mesmo usuário esperam uma pela outra: sem isso, as duas contariam
  -- 49 e passariam do teto juntas.
  perform pg_advisory_xact_lock(hashtextextended('quota:' || tg_table_name || ':' || new.user_id::text, 0));

  if v_window is null then
    execute format('select count(*) from public.%I where user_id = $1', tg_table_name)
      into v_count using new.user_id;
  else
    -- A janela conta pela hora de criação, que o cliente não escolhe.
    new.created_at := now();
    execute format('select count(*) from public.%I where user_id = $1 and created_at > now() - $2',
                   tg_table_name)
      into v_count using new.user_id, v_window;
  end if;

  if v_count >= v_limit then
    raise exception 'limite de % atingido', tg_table_name
      using errcode = '54000', hint = tg_table_name;
  end if;

  return new;
end;
$$;

revoke execute on function public.enforce_user_quota() from public, anon, authenticated;

create trigger accounts_quota before insert on public.accounts
  for each row execute function public.enforce_user_quota('50', '');
create trigger categories_quota before insert on public.categories
  for each row execute function public.enforce_user_quota('200', '');
create trigger goals_quota before insert on public.goals
  for each row execute function public.enforce_user_quota('100', '');
create trigger transactions_quota before insert on public.transactions
  for each row execute function public.enforce_user_quota('5000', '24 hours');
create trigger goal_contributions_quota before insert on public.goal_contributions
  for each row execute function public.enforce_user_quota('1000', '24 hours');

-- A contagem por janela usa estes índices (user_id + hora de criação).
create index transactions_user_created_idx       on public.transactions (user_id, created_at);
create index goal_contributions_user_created_idx on public.goal_contributions (user_id, created_at);

-- A janela de 24 h conta pelo created_at, que o INSERT já força para now(). Sem isto, um UPDATE
-- (authenticated tem UPDATE na linha inteira) o mudaria para o passado e abriria espaço para mais
-- 5 000 linhas, sem fim (revisão de segurança da spec 021). Nada no app muda o created_at.
create function public.keep_created_at()
returns trigger
language plpgsql
set search_path = ''
as $$
begin
  new.created_at := old.created_at;
  return new;
end;
$$;

revoke execute on function public.keep_created_at() from public, anon, authenticated;

create trigger transactions_keep_created_at before update of created_at on public.transactions
  for each row execute function public.keep_created_at();
create trigger goal_contributions_keep_created_at before update of created_at on public.goal_contributions
  for each row execute function public.keep_created_at();
