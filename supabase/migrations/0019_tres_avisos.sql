-- Spec 020: três avisos por dia. Além do lembrete das 21h (spec 018), o do mercado às 10h (dias
-- úteis) e o dos gastos do mês às 15h. Mesmo padrão da 0017: o banco decide e marca numa instrução.

alter table public.reminder_settings
  add column market_enabled      boolean not null default true,
  add column market_last_sent_on date,
  add column month_enabled       boolean not null default true,
  add column month_last_sent_on  date;

comment on column public.reminder_settings.market_enabled is 'Aviso do mercado às 10h, dias úteis (spec 020).';
comment on column public.reminder_settings.month_enabled is 'Aviso dos gastos do mês às 15h (spec 020).';

-- Como na 0018: a pessoa escreve os interruptores, nunca as datas de envio.
grant insert (market_enabled, month_enabled) on public.reminder_settings to authenticated;
grant update (market_enabled, month_enabled) on public.reminder_settings to authenticated;

-- ---------------------------------------------------------------- mercado, 10:00–11:59, seg–sex

create or replace function public.claim_due_market_reminders(p_now timestamptz, p_user_id uuid default null)
returns table (user_id uuid, local_date date)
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
    where rs.market_enabled
      and (p_user_id is null or rs.user_id = p_user_id)
      and extract(isodow from n.ts) between 1 and 5                    -- sem pregão no fim de semana
      and n.ts::time >= time '10:00'
      and n.ts::time < time '12:00'                                    -- "Bom dia" até o meio-dia
      and (rs.market_last_sent_on is null or rs.market_last_sent_on < n.ts::date)
      and exists (select 1 from public.push_subscriptions ps where ps.user_id = rs.user_id)
    for update of rs skip locked
  )
  update public.reminder_settings rs
  set market_last_sent_on = (select n.ts::date from local_now n)
  from due
  where rs.user_id = due.user_id
  returning rs.user_id, rs.market_last_sent_on;
$$;

-- ---------------------------------------------------------------- gastos do mês, 15:00–17:59

create or replace function public.claim_due_month_reminders(p_now timestamptz, p_user_id uuid default null)
returns table (user_id uuid, local_date date)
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
    where rs.month_enabled
      and (p_user_id is null or rs.user_id = p_user_id)
      and n.ts::time >= time '15:00'
      and n.ts::time < time '18:00'
      and (rs.month_last_sent_on is null or rs.month_last_sent_on < n.ts::date)
      and exists (select 1 from public.push_subscriptions ps where ps.user_id = rs.user_id)
    for update of rs skip locked
  )
  update public.reminder_settings rs
  set month_last_sent_on = (select n.ts::date from local_now n)
  from due
  where rs.user_id = due.user_id
  returning rs.user_id, rs.month_last_sent_on;
$$;

revoke all on function public.claim_due_market_reminders(timestamptz, uuid) from public, anon, authenticated;
revoke all on function public.claim_due_month_reminders(timestamptz, uuid) from public, anon, authenticated;
grant execute on function public.claim_due_market_reminders(timestamptz, uuid) to velos_jobs;
grant execute on function public.claim_due_month_reminders(timestamptz, uuid) to velos_jobs;
