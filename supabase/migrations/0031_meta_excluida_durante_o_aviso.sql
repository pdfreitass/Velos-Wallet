-- L81: uma meta excluída no minuto do aviso não pode deixar as outras pessoas sem ele.
--
-- A claim_due_goal_alerts (0027) anota o aviso em goal_notices, que aponta para a meta. Se a pessoa
-- excluísse a meta nesse instante, a função esperava pela exclusão e depois falhava pela chave estrangeira:
-- o ciclo inteiro era desfeito. A claim_due_limit_alerts (0030) já nasceu sem isto.
--
-- É a função da 0027 até "chosen". Dali em diante a ordem é escolher, prender, marcar, anotar, e cada passo lê
-- só o anterior: voltar a juntar dois CTEs custa ao quadrado com muita gente no mesmo minuto (L84).
-- O "create or replace" mantém as permissões.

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
  -- Uma meta excluída neste instante daria erro de FK ao anotar o aviso, que o ON CONFLICT não cobre, e
  -- cancelaria o aviso de todas as pessoas deste ciclo. Com a linha presa antes, a pessoa fica só de fora:
  -- não é marcada e volta a ser avaliada no minuto seguinte.
  held as materialized (
    select ch.user_id, ch.goal_id, ch.kind
    from chosen ch
    join public.goals g on g.id = ch.goal_id and g.user_id = ch.user_id
    for key share of g skip locked
  ),
  -- O 'stalled' não é de uma meta só: não há linha a prender.
  ready as (
    select h.user_id, h.goal_id, h.kind from held h
    union all
    select ch.user_id, ch.goal_id, ch.kind from chosen ch where ch.goal_id is null
  ),
  due as (
    select rs.user_id, r.goal_id, r.kind
    from public.reminder_settings rs
    join ready r on r.user_id = rs.user_id
    cross join bounds b
    -- As condições de novo: o FOR UPDATE só revê o que está aqui (a pessoa pode ter desligado agora).
    where rs.goal_enabled
      and (rs.goal_last_sent_on is null or rs.goal_last_sent_on <= b.today - 7)
    for update of rs skip locked
  ),
  -- A meta e o tipo seguem pelo RETURNING: quem anota e quem responde lê só as pessoas marcadas.
  marked as (
    update public.reminder_settings rs
    set goal_last_sent_on    = b.today,
        goal_stalled_sent_on = case when d.kind = 'stalled' then b.today else rs.goal_stalled_sent_on end
    from due d, bounds b
    where rs.user_id = d.user_id
    returning rs.user_id, d.goal_id, d.kind
  ),
  noted as (
    insert into public.goal_notices (goal_id, user_id, kind, sent_on)
    select m.goal_id, m.user_id, m.kind, b.today
    from marked m, bounds b
    where m.goal_id is not null
    on conflict do nothing
  )
  select m.user_id, b.today, m.kind
  from marked m, bounds b;
$$;
