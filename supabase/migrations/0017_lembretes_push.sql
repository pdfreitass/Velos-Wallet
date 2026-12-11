-- Lembrete diário por Web Push (spec 018 · ADR 0025).
--
--  1. Papel velos_jobs: o agendador da API assume-o dentro da transação do ciclo, como já assume
--     anon/authenticated (0007). Sozinho não lê nenhuma tabela: só executa as funções abaixo.
--  2. push_subscriptions: um aparelho (endereço do serviço de push + chaves) pertence a uma conta.
--     Gravar passa por save_push_subscription, que muda o dono quando o mesmo navegador troca de
--     conta (RN7); por isso não há policy de insert/update.
--  3. reminder_settings: lembrete ligado, hora e o último dia em que foi enviado.
--  4. Funções do agendador: decidir e marcar numa só instrução (RN1), listar aparelhos e esquecer
--     os que o serviço de push deu como expirados (RN8).
--
-- Horário de Brasília em tudo (spec 018, pergunta 1): o resto do app também usa America/Sao_Paulo.

-- ---------------------------------------------------------------- papel do agendador

create role velos_jobs with nologin noinherit nobypassrls;

comment on role velos_jobs is
  'Agendador da API (spec 018). Sem login; o velos_api assume-o só dentro da transação do ciclo.';

grant velos_jobs to velos_api with inherit false, set true;
grant usage on schema public to velos_jobs;

-- ---------------------------------------------------------------- aparelhos

create table public.push_subscriptions (
  id          uuid primary key default gen_random_uuid(),
  user_id     uuid        not null references auth.users (id) on delete cascade,
  endpoint    text        not null unique
              check (endpoint like 'https://%' and length(endpoint) <= 2048),
  p256dh      text        not null check (length(p256dh) between 80 and 100),
  auth        text        not null check (length(auth) between 16 and 32),
  created_at  timestamptz not null default now(),
  updated_at  timestamptz not null default now()
);

comment on table public.push_subscriptions is
  'Inscrições de Web Push (spec 018). Gravar só por save_push_subscription (RN7).';

create index push_subscriptions_user_id_idx on public.push_subscriptions (user_id);

create trigger push_subscriptions_set_updated_at before update on public.push_subscriptions
  for each row execute function public.set_updated_at();

alter table public.push_subscriptions enable row level security;

create policy "push_subscriptions_select_own" on public.push_subscriptions
  for select to authenticated using (user_id = (select auth.uid()));

create policy "push_subscriptions_delete_own" on public.push_subscriptions
  for delete to authenticated using (user_id = (select auth.uid()));

-- ---------------------------------------------------------------- preferências

create table public.reminder_settings (
  user_id       uuid primary key references auth.users (id) on delete cascade,
  enabled       boolean     not null default true,
  -- RN3: de 08:00 a 21:30, de 30 em 30 minutos.
  remind_at     time        not null default time '21:00'
                check (remind_at between time '08:00' and time '21:30'
                       and extract(minute from remind_at) in (0, 30)
                       and extract(second from remind_at) = 0),
  last_sent_on  date,
  created_at    timestamptz not null default now(),
  updated_at    timestamptz not null default now()
);

comment on table public.reminder_settings is
  'Lembrete diário de cada pessoa (spec 018). last_sent_on garante um por dia (RN1).';

create trigger reminder_settings_set_updated_at before update on public.reminder_settings
  for each row execute function public.set_updated_at();

alter table public.reminder_settings enable row level security;

create policy "reminder_settings_select_own" on public.reminder_settings
  for select to authenticated using (user_id = (select auth.uid()));

create policy "reminder_settings_insert_own" on public.reminder_settings
  for insert to authenticated with check (user_id = (select auth.uid()));

create policy "reminder_settings_update_own" on public.reminder_settings
  for update to authenticated
  using (user_id = (select auth.uid()))
  with check (user_id = (select auth.uid()));

create policy "reminder_settings_delete_own" on public.reminder_settings
  for delete to authenticated using (user_id = (select auth.uid()));

-- ---------------------------------------------------------------- gravar aparelho (RN7)

create or replace function public.save_push_subscription(p_endpoint text, p_p256dh text, p_auth text)
returns void
language plpgsql
security definer
set search_path = ''
as $$
declare
  v_user uuid := auth.uid();
begin
  if v_user is null then
    raise exception 'save_push_subscription: sem usuário' using errcode = '42501';
  end if;

  -- O mesmo navegador numa conta nova: o aparelho passa para ela (o endereço é único).
  insert into public.push_subscriptions (user_id, endpoint, p256dh, auth)
  values (v_user, p_endpoint, p_p256dh, p_auth)
  on conflict (endpoint) do update
    set user_id = excluded.user_id, p256dh = excluded.p256dh, auth = excluded.auth;
end;
$$;

revoke all on function public.save_push_subscription(text, text, text) from public, anon, authenticated;
grant execute on function public.save_push_subscription(text, text, text) to authenticated;

-- ---------------------------------------------------------------- agendador

-- Decide e marca numa só instrução (RN1, ADR 0025): quem volta aqui já está marcado como enviado
-- hoje, e um segundo ciclo (ou outra réplica) não o vê. skip locked: ciclos simultâneos não esperam
-- um pelo outro nem pegam a mesma linha.
create or replace function public.claim_due_reminders(p_now timestamptz, p_user_id uuid default null)
returns table (user_id uuid, local_date date, entries_today integer)
language sql
security definer
set search_path = ''
as $$
  with local_now as (
    select (p_now at time zone 'America/Sao_Paulo') as ts
  ),
  due as (
    select rs.user_id
    from public.reminder_settings rs, local_now n
    where rs.enabled
      and (p_user_id is null or rs.user_id = p_user_id)
      and n.ts::time >= rs.remind_at
      and n.ts::time < time '22:00'                                    -- RN2
      and (rs.last_sent_on is null or rs.last_sent_on < n.ts::date)
      and exists (select 1 from public.push_subscriptions ps where ps.user_id = rs.user_id)
    for update of rs skip locked
  ),
  claimed as (
    update public.reminder_settings rs
    set last_sent_on = (select n.ts::date from local_now n)
    from due
    where rs.user_id = due.user_id
    returning rs.user_id, rs.last_sent_on
  )
  select
    c.user_id,
    c.last_sent_on,
    -- RN5: criados hoje no horário de Brasília; uma compra parcelada conta uma vez.
    (select count(distinct coalesce(t.installment_group_id, t.id))
     from public.transactions t
     where t.user_id = c.user_id
       and (t.created_at at time zone 'America/Sao_Paulo')::date = c.last_sent_on)::integer
  from claimed c;
$$;

create or replace function public.reminder_push_targets(p_user_ids uuid[])
returns table (user_id uuid, endpoint text, p256dh text, auth text)
language sql
stable
security definer
set search_path = ''
as $$
  select ps.user_id, ps.endpoint, ps.p256dh, ps.auth
  from public.push_subscriptions ps
  where ps.user_id = any (p_user_ids);
$$;

-- RN8: o serviço de push respondeu 404/410 — a inscrição não existe mais.
create or replace function public.forget_push_subscription(p_endpoint text)
returns void
language sql
security definer
set search_path = ''
as $$
  delete from public.push_subscriptions where endpoint = p_endpoint;
$$;

revoke all on function public.claim_due_reminders(timestamptz, uuid) from public, anon, authenticated;
revoke all on function public.reminder_push_targets(uuid[]) from public, anon, authenticated;
revoke all on function public.forget_push_subscription(text) from public, anon, authenticated;

grant execute on function public.claim_due_reminders(timestamptz, uuid) to velos_jobs;
grant execute on function public.reminder_push_targets(uuid[]) to velos_jobs;
grant execute on function public.forget_push_subscription(text) to velos_jobs;
