-- Spec 024, parte (b): os avisos de meta. Mesmo padrão da 0019 e da 0026: o banco decide e marca numa
-- instrução, e o agendador (velos_jobs) só executa a função.
--
-- RN3: no máximo um aviso de meta a cada 7 dias, entre 12:00 e 13:59 de Brasília, nesta ordem:
--   near     — uma meta não atingida chegou a 90% do alvo (uma vez por meta);
--   deadline — faltam 30 dias ou menos para o prazo de uma meta não atingida (uma vez por meta);
--   stalled  — 30 dias sem movimento nas metas não atingidas (no máximo uma vez por mês).
-- O texto (na API) não leva valor nem o nome da meta (RN1).

alter table public.reminder_settings
  add column goal_enabled         boolean not null default true,
  add column goal_last_sent_on    date,
  add column goal_stalled_sent_on date;

comment on column public.reminder_settings.goal_enabled is
  'Avisos de meta, das 12h às 14h, no máximo um por semana (spec 024).';

-- Como na 0018, 0019 e 0026: a pessoa escreve o interruptor, nunca as datas de envio.
grant insert (goal_enabled) on public.reminder_settings to authenticated;
grant update (goal_enabled) on public.reminder_settings to authenticated;

-- "Uma vez por meta": o que já saiu de cada meta. Tabela à parte para não mexer em goals, que a pessoa
-- edita. Só a função grava; a pessoa lê as próprias linhas (entram na exportação de dados, LGPD art. 18,
-- II; L68). Apagar a meta, ou a conta, apaga as linhas.
create table public.goal_notices (
  goal_id uuid not null,
  user_id uuid not null,
  kind    text not null check (kind in ('near', 'deadline')),
  sent_on date not null,
  primary key (goal_id, user_id, kind),
  foreign key (goal_id, user_id) references public.goals (id, user_id) on delete cascade
);

comment on table public.goal_notices is
  'Avisos de meta já enviados, um de cada tipo por meta (spec 024, RN3). Só a claim_due_goal_alerts escreve.';

alter table public.goal_notices enable row level security;
revoke all on public.goal_notices from public, anon, authenticated, service_role;
grant select on public.goal_notices to authenticated;

create policy goal_notices_select_own on public.goal_notices
  for select to authenticated using (user_id = (select auth.uid()));

create or replace function public.claim_due_goal_alerts(p_now timestamptz, p_user_id uuid default null)
returns table (user_id uuid, local_date date, notice text)
language sql
security definer
set search_path = ''
as $$
  with bounds as (
    select (p_now at time zone 'America/Sao_Paulo')::date                     as today,
           date_trunc('month', p_now at time zone 'America/Sao_Paulo')::date as month_start
  ),
  -- Quem pode receber agora, antes de somar nada: ligado, com aparelho, na janela e sem aviso de meta
  -- nos últimos 7 dias. A janela usa só o parâmetro: fora dela, nada abaixo executa (ver a 0026).
  candidates as materialized (
    select rs.user_id, rs.goal_stalled_sent_on
    from public.reminder_settings rs, bounds b
    where (p_now at time zone 'America/Sao_Paulo')::time >= time '12:00'
      and (p_now at time zone 'America/Sao_Paulo')::time < time '14:00'
      and rs.goal_enabled
      and (p_user_id is null or rs.user_id = p_user_id)
      and (rs.goal_last_sent_on is null or rs.goal_last_sent_on <= b.today - 7)
      and exists (select 1 from public.push_subscriptions ps where ps.user_id = rs.user_id)
  ),
  -- As metas não atingidas dessas pessoas. Só aportes do dono da meta (CA-seg). O último movimento é o
  -- mais recente entre a criação da meta, a data de cada aporte e o dia em que ele foi lançado.
  open_goals as materialized (
    select g.id, g.user_id, g.target_cents, g.deadline,
           coalesce(sum(c.amount_cents), 0) as saved_cents,
           greatest((g.created_at at time zone 'America/Sao_Paulo')::date,
                    max(c.date),
                    max((c.created_at at time zone 'America/Sao_Paulo')::date)) as last_move
    from candidates k
    join public.goals g on g.user_id = k.user_id
    left join public.goal_contributions c on c.goal_id = g.id and c.user_id = g.user_id
    group by g.id
    having coalesce(sum(c.amount_cents), 0) < g.target_cents
  ),
  -- O último movimento de cada pessoa numa passada só. Uma subconsulta correlacionada sobre o CTE
  -- materializado (sem índice) relia todas as metas para cada candidato: custo ao quadrado (L69).
  last_moves as (
    select o.user_id, max(o.last_move) as last_move
    from open_goals o
    group by o.user_id
  ),
  options as (
    -- near: 90% ou mais, em inteiros (aportado × 10 ≥ alvo × 9); a de maior percentual primeiro.
    select o.user_id, o.id as goal_id, 'near'::text as kind, 1 as rank,
           -(o.saved_cents::numeric / o.target_cents) as tiebreak
    from open_goals o
    where o.saved_cents * 10 >= o.target_cents * 9
      and not exists (select 1 from public.goal_notices n
                      where n.goal_id = o.id and n.user_id = o.user_id and n.kind = 'near')
    union all
    -- deadline: prazo entre hoje e hoje + 30; o mais próximo primeiro. Vencido não conta.
    select o.user_id, o.id, 'deadline', 2, (o.deadline - b.today)::numeric
    from open_goals o, bounds b
    where o.deadline between b.today and b.today + 30
      and not exists (select 1 from public.goal_notices n
                      where n.goal_id = o.id and n.user_id = o.user_id and n.kind = 'deadline')
    union all
    -- stalled: 30 dias ou mais sem movimento em todas as metas não atingidas; uma vez por mês.
    -- Sem meta em andamento, a pessoa não está em last_moves e não entra.
    select k.user_id, null::uuid, 'stalled', 3, 0::numeric
    from candidates k
    join last_moves lm on lm.user_id = k.user_id
    cross join bounds b
    where (k.goal_stalled_sent_on is null or k.goal_stalled_sent_on < b.month_start)
      and lm.last_move <= b.today - 30
  ),
  chosen as materialized (
    select distinct on (op.user_id) op.user_id, op.goal_id, op.kind
    from options op
    order by op.user_id, op.rank, op.tiebreak, op.goal_id
  ),
  due as (
    select rs.user_id, ch.goal_id, ch.kind
    from public.reminder_settings rs
    join chosen ch on ch.user_id = rs.user_id
    cross join bounds b
    -- As condições de novo: o FOR UPDATE só revê o que está aqui (a pessoa pode ter desligado agora).
    where rs.goal_enabled
      and (rs.goal_last_sent_on is null or rs.goal_last_sent_on <= b.today - 7)
    for update of rs skip locked
  ),
  marked as (
    update public.reminder_settings rs
    set goal_last_sent_on    = b.today,
        goal_stalled_sent_on = case when d.kind = 'stalled' then b.today else rs.goal_stalled_sent_on end
    from due d, bounds b
    where rs.user_id = d.user_id
    returning rs.user_id
  ),
  noted as (
    insert into public.goal_notices (goal_id, user_id, kind, sent_on)
    select d.goal_id, d.user_id, d.kind, b.today
    from due d, bounds b
    where d.kind <> 'stalled'
    on conflict do nothing
    returning goal_id
  )
  select d.user_id, b.today, d.kind
  from due d, bounds b
  where d.user_id in (select m.user_id from marked m);
$$;

revoke all on function public.claim_due_goal_alerts(timestamptz, uuid) from public, anon, authenticated, service_role;
grant execute on function public.claim_due_goal_alerts(timestamptz, uuid) to velos_jobs;
