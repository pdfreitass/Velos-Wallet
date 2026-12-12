-- Spec 024, parte (c): os resumos da semana e do mês. Mesmo padrão da 0019, 0026 e 0027: o banco decide
-- e marca numa instrução, e o agendador (velos_jobs) só executa a função.
--
-- RN4: o resumo da semana sai na segunda, das 08:00 às 09:59 de Brasília, se a semana de segunda a
--      domingo anterior teve pelo menos uma receita ou despesa.
-- RN5: o resumo do mês sai no dia 1, das 08:00 às 09:59, se o mês que fechou teve receita ou despesa.
-- RN6: cada um no máximo uma vez por período e só na janela. A transferência não é lançamento aqui:
--      não é receita nem despesa (como na monthly_summary da 0004).
-- O texto (na API) não leva valor (RN1). Os números ficam só dentro do app.

alter table public.reminder_settings
  add column week_summary_enabled       boolean not null default true,
  add column week_summary_last_sent_on  date,
  add column month_summary_enabled      boolean not null default true,
  add column month_summary_last_sent_on date;

comment on column public.reminder_settings.week_summary_enabled is
  'Resumo da semana, às segundas das 8h às 10h (spec 024).';
comment on column public.reminder_settings.month_summary_enabled is
  'Resumo do mês, no dia 1 das 8h às 10h (spec 024).';

-- Como na 0018, 0019, 0026 e 0027: a pessoa escreve os interruptores, nunca as datas de envio.
grant insert (week_summary_enabled, month_summary_enabled) on public.reminder_settings to authenticated;
grant update (week_summary_enabled, month_summary_enabled) on public.reminder_settings to authenticated;

create or replace function public.claim_due_week_summaries(p_now timestamptz, p_user_id uuid default null)
returns table (user_id uuid, local_date date)
language sql
security definer
set search_path = ''
as $$
  with bounds as (
    select (p_now at time zone 'America/Sao_Paulo')::date as today
  ),
  -- Quem pode receber agora, antes de olhar as transações: segunda, na janela, ligado, com aparelho e
  -- sem o resumo de hoje. A janela usa só o parâmetro: fora dela, nada abaixo executa (L66).
  candidates as materialized (
    select rs.user_id
    from public.reminder_settings rs, bounds b
    where extract(isodow from b.today) = 1
      and (p_now at time zone 'America/Sao_Paulo')::time >= time '08:00'
      and (p_now at time zone 'America/Sao_Paulo')::time < time '10:00'
      and rs.week_summary_enabled
      and (p_user_id is null or rs.user_id = p_user_id)
      and (rs.week_summary_last_sent_on is null or rs.week_summary_last_sent_on < b.today)
      and exists (select 1 from public.push_subscriptions ps where ps.user_id = rs.user_id)
  ),
  due as (
    select rs.user_id
    from public.reminder_settings rs
    join candidates k on k.user_id = rs.user_id
    cross join bounds b
    -- As condições de novo: o FOR UPDATE só revê o que está aqui (a pessoa pode ter desligado agora).
    -- O exists vai pelo índice (user_id, date) da transactions, só do dono (CA-seg, L69).
    where rs.week_summary_enabled
      and (rs.week_summary_last_sent_on is null or rs.week_summary_last_sent_on < b.today)
      and exists (select 1 from public.transactions t
                  where t.user_id = rs.user_id
                    and t.type <> 'transfer'
                    and t.date between b.today - 7 and b.today - 1)
    for update of rs skip locked
  )
  update public.reminder_settings rs
  set week_summary_last_sent_on = b.today
  from due d, bounds b
  where rs.user_id = d.user_id
  returning rs.user_id, rs.week_summary_last_sent_on;
$$;

create or replace function public.claim_due_month_summaries(p_now timestamptz, p_user_id uuid default null)
returns table (user_id uuid, local_date date)
language sql
security definer
set search_path = ''
as $$
  with bounds as (
    select (p_now at time zone 'America/Sao_Paulo')::date as today
  ),
  candidates as materialized (
    select rs.user_id
    from public.reminder_settings rs, bounds b
    where extract(day from b.today) = 1
      and (p_now at time zone 'America/Sao_Paulo')::time >= time '08:00'
      and (p_now at time zone 'America/Sao_Paulo')::time < time '10:00'
      and rs.month_summary_enabled
      and (p_user_id is null or rs.user_id = p_user_id)
      and (rs.month_summary_last_sent_on is null or rs.month_summary_last_sent_on < b.today)
      and exists (select 1 from public.push_subscriptions ps where ps.user_id = rs.user_id)
  ),
  due as (
    select rs.user_id
    from public.reminder_settings rs
    join candidates k on k.user_id = rs.user_id
    cross join bounds b
    where rs.month_summary_enabled
      and (rs.month_summary_last_sent_on is null or rs.month_summary_last_sent_on < b.today)
      and exists (select 1 from public.transactions t
                  where t.user_id = rs.user_id
                    and t.type <> 'transfer'
                    and t.date between (b.today - interval '1 month')::date and b.today - 1)
    for update of rs skip locked
  )
  update public.reminder_settings rs
  set month_summary_last_sent_on = b.today
  from due d, bounds b
  where rs.user_id = d.user_id
  returning rs.user_id, rs.month_summary_last_sent_on;
$$;

revoke all on function public.claim_due_week_summaries(timestamptz, uuid) from public, anon, authenticated, service_role;
revoke all on function public.claim_due_month_summaries(timestamptz, uuid) from public, anon, authenticated, service_role;
grant execute on function public.claim_due_week_summaries(timestamptz, uuid) to velos_jobs;
grant execute on function public.claim_due_month_summaries(timestamptz, uuid) to velos_jobs;
