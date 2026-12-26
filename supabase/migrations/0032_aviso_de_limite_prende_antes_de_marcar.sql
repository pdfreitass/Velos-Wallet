-- Spec 029, parte (b): o aviso de limite prende a categoria antes de marcar a pessoa (L84).
--
-- A claim_due_limit_alerts (0030) marcava a pessoa e só depois prendia as categorias. Duas falhas:
--   1. uma categoria presa naquele instante (a ser renomeada ou excluída) ficava sem registro, mas a pessoa
--      já estava marcada e avisada: o mesmo aviso saía de novo no dia seguinte (contra a RN6), ou falava de
--      uma categoria que deixou de existir;
--   2. "held" juntava dois CTEs, e a resposta conferia "marked" linha a linha: com milhares de pessoas a
--      avisar no mesmo minuto, o custo crescia ao quadrado e chegava ao tempo máximo de um comando da API.
-- Agora a ordem é escolher, prender, marcar, anotar, e cada passo lê só o anterior. Uma categoria presa fica
-- de fora deste minuto e volta a ser avaliada no seguinte.
--
-- É a função da 0030 até "fresh". O "create or replace" mantém as permissões.

create or replace function public.claim_due_limit_alerts(p_now timestamptz, p_user_id uuid default null)
returns table (user_id uuid, local_date date, notice text)
language sql
security definer
set search_path = ''
as $$
  with bounds as (
    select (p_now at time zone 'America/Sao_Paulo')::date                     as today,
           date_trunc('month', p_now at time zone 'America/Sao_Paulo')::date as month_start,
           (date_trunc('month', p_now at time zone 'America/Sao_Paulo') + interval '1 month')::date as next_month
  ),
  -- Quem pode receber agora, antes de somar nada: ligado, com aparelho, na janela, sem aviso hoje e com
  -- algum limite. A janela usa só o parâmetro: fora dela, nada abaixo executa (ver a 0026).
  candidates as materialized (
    select rs.user_id
    from public.reminder_settings rs, bounds b
    where (p_now at time zone 'America/Sao_Paulo')::time >= time '18:00'
      and (p_now at time zone 'America/Sao_Paulo')::time < time '20:00'
      and rs.limit_enabled
      and (p_user_id is null or rs.user_id = p_user_id)
      and (rs.limit_last_sent_on is null or rs.limit_last_sent_on < b.today)
      and exists (select 1 from public.push_subscriptions ps where ps.user_id = rs.user_id)
      and exists (select 1 from public.categories c
                  where c.user_id = rs.user_id and c.monthly_limit_cents is not null)
  ),
  -- RN2: a mesma soma da category_spending (0012), que o Início mostra: despesas com data no mês.
  spending as materialized (
    select c.user_id, c.id as category_id, c.monthly_limit_cents as limit_cents,
           sum(t.amount_cents) as spent_cents
    from candidates k
    join public.categories c on c.user_id = k.user_id and c.monthly_limit_cents is not null
    cross join bounds b
    join public.transactions t
      on t.user_id = c.user_id and t.category_id = c.id and t.type = 'expense'
     and t.date >= b.month_start and t.date < b.next_month
    group by c.user_id, c.id
  ),
  -- RN3, em inteiros, como o LimitRules da API: 80% ou mais é 'near'; só acima de 100% é 'over'.
  crossed as (
    select s.user_id, s.category_id,
           case when s.spent_cents > s.limit_cents then 'over' else 'near' end as kind
    from spending s
    where s.spent_cents * 100 >= s.limit_cents * 80
  ),
  -- O que ainda não saiu neste mês. Depois do 'over', um 'near' (o gasto baixou) já não interessa.
  fresh as materialized (
    select x.user_id, x.category_id, x.kind
    from crossed x, bounds b
    where not exists (select 1 from public.category_limit_notices n
                      where n.category_id = x.category_id and n.user_id = x.user_id
                        and n.month = b.month_start and n.kind in (x.kind, 'over'))
  ),
  -- Uma categoria excluída neste instante daria erro de FK ao anotar o aviso, que o ON CONFLICT não cobre, e
  -- cancelaria o aviso de todas as pessoas deste ciclo. Presa aqui, antes de marcar a pessoa, a que está a
  -- ser excluída ou renomeada só fica de fora: o aviso não fala dela nem fica sem registro.
  held as materialized (
    select f.category_id, f.user_id, f.kind
    from fresh f
    join public.categories c on c.id = f.category_id and c.user_id = f.user_id
    for key share of c skip locked
  ),
  -- Várias categorias no mesmo dia: uma notificação só, com o caso mais grave. As categorias seguem junto,
  -- para anotar depois sem juntar de novo.
  worst as (
    select h.user_id, case when bool_or(h.kind = 'over') then 'over' else 'near' end as kind,
           array_agg(h.category_id) as category_ids, array_agg(h.kind) as kinds
    from held h
    group by h.user_id
  ),
  due as (
    select rs.user_id, w.kind, w.category_ids, w.kinds
    from public.reminder_settings rs
    join worst w on w.user_id = rs.user_id
    cross join bounds b
    -- As condições de novo: o FOR UPDATE só revê o que está aqui (a pessoa pode ter desligado agora).
    where rs.limit_enabled
      and (rs.limit_last_sent_on is null or rs.limit_last_sent_on < b.today)
    for update of rs skip locked
  ),
  marked as (
    update public.reminder_settings rs
    set limit_last_sent_on = b.today
    from due d, bounds b
    where rs.user_id = d.user_id
    returning rs.user_id, d.kind, d.category_ids, d.kinds
  ),
  -- Os meses passados já não servem para nada: não se guarda histórico (LGPD art. 6º, III).
  cleaned as (
    delete from public.category_limit_notices n
    using marked m, bounds b
    where n.user_id = m.user_id and n.month < b.month_start
  ),
  noted as (
    insert into public.category_limit_notices (category_id, user_id, month, kind, sent_on)
    select x.category_id, m.user_id, b.month_start, x.kind, b.today
    from marked m
    cross join bounds b
    cross join lateral unnest(m.category_ids, m.kinds) as x (category_id, kind)
    on conflict do nothing
  )
  select m.user_id, b.today, m.kind
  from marked m, bounds b;
$$;
