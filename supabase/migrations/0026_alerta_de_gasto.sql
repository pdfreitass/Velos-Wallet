-- Spec 024, parte (a): o alerta de gasto acima do normal. Mesmo padrão da 0017 e da 0019: o banco
-- decide e marca numa instrução, e o agendador (velos_jobs) só executa a função.
--
-- RN2: sai uma vez por mês, entre 15:00 e 17:59 de Brasília, quando as despesas do mês corrente passam
-- (estritamente) da média mensal dos 3 meses completos anteriores: a soma das despesas ÷ os meses com
-- despesa, como a spec 012. O mês do primeiro lançamento da pessoa não entra (está incompleto). No dia
-- em que sai, o aviso das 15h (0019) não sai: a função marca os dois.

alter table public.reminder_settings
  add column spending_enabled      boolean not null default true,
  add column spending_last_sent_on date;

comment on column public.reminder_settings.spending_enabled is
  'Alerta de gasto acima da média, das 15h às 18h, uma vez por mês (spec 024).';

-- Como na 0018 e na 0019: a pessoa escreve o interruptor, nunca a data de envio.
grant insert (spending_enabled) on public.reminder_settings to authenticated;
grant update (spending_enabled) on public.reminder_settings to authenticated;

create or replace function public.claim_due_spending_alerts(p_now timestamptz, p_user_id uuid default null)
returns table (user_id uuid, local_date date)
language sql
security definer
set search_path = ''
as $$
  with local_now as (
    select (p_now at time zone 'America/Sao_Paulo') as ts
  ),
  bounds as (
    select n.ts::date                                              as today,
           date_trunc('month', n.ts)::date                         as month_start,
           (date_trunc('month', n.ts) + interval '1 month')::date  as next_month,
           (date_trunc('month', n.ts) - interval '3 months')::date as window_start
    from local_now n
  ),
  -- Quem pode receber agora, antes de somar nada: ligado, com aparelho, na janela, sem alerta neste
  -- mês e sem o aviso das 15h hoje. "materialized": desde o PG 12 um CTE usado uma vez é embutido e a
  -- ordem fica com o planejador; assim as somas só rodam para estas linhas. A janela usa só o
  -- parâmetro: vira um filtro avaliado uma vez, e fora dela nada abaixo executa.
  candidates as materialized (
    select rs.user_id
    from public.reminder_settings rs, bounds b
    where (p_now at time zone 'America/Sao_Paulo')::time >= time '15:00'
      and (p_now at time zone 'America/Sao_Paulo')::time < time '18:00'
      and rs.spending_enabled
      and (p_user_id is null or rs.user_id = p_user_id)
      and (rs.spending_last_sent_on is null or rs.spending_last_sent_on < b.month_start)
      and (rs.month_last_sent_on is null or rs.month_last_sent_on < b.today)
      and exists (select 1 from public.push_subscriptions ps where ps.user_id = rs.user_id)
  ),
  over_average as (
    select c.user_id
    from candidates c, bounds b
    where (
        select coalesce(sum(t.amount_cents), 0)
        from public.transactions t
        where t.user_id = c.user_id
          and t.type = 'expense'
          and t.date >= b.month_start and t.date < b.next_month
      ) > (
        -- null sem nenhum mês com despesa: a comparação dá null e o alerta não sai.
        select round(sum(m.cents)::numeric / count(*))
        from (
          select sum(t.amount_cents) as cents
          from public.transactions t
          where t.user_id = c.user_id
            and t.type = 'expense'
            and t.date < b.month_start
            and t.date >= greatest(
                  b.window_start,
                  (select (date_trunc('month', min(f.date)) + interval '1 month')::date
                   from public.transactions f
                   where f.user_id = c.user_id))
          group by date_trunc('month', t.date)
        ) m
      )
  ),
  due as (
    select rs.user_id
    from public.reminder_settings rs, bounds b
    where rs.user_id in (select o.user_id from over_average o)
      -- As condições de novo: o FOR UPDATE só revê o que está aqui (a pessoa pode ter desligado agora).
      and rs.spending_enabled
      and (rs.spending_last_sent_on is null or rs.spending_last_sent_on < b.month_start)
      and (rs.month_last_sent_on is null or rs.month_last_sent_on < b.today)
    for update of rs skip locked
  )
  update public.reminder_settings rs
  set spending_last_sent_on = (select b.today from bounds b),
      month_last_sent_on    = (select b.today from bounds b)
  from due
  where rs.user_id = due.user_id
  returning rs.user_id, rs.spending_last_sent_on;
$$;

revoke all on function public.claim_due_spending_alerts(timestamptz, uuid) from public, anon, authenticated, service_role;
grant execute on function public.claim_due_spending_alerts(timestamptz, uuid) to velos_jobs;
