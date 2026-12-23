-- Spec 029: limite de gasto por categoria (ADR 0032).
--
-- O limite é um campo da categoria: há no máximo um por categoria e nenhum histórico. A RLS da linha, a
-- exportação dos dados (to_jsonb da categoria) e a exclusão em cascata já o cobrem.
-- Esta migration só acrescenta: a versão anterior do app continua a funcionar com ela aplicada.
--
-- Os avisos seguem o padrão da 0026 e da 0027: o banco decide e marca numa instrução, e o agendador
-- (velos_jobs) só executa a função. RN6: entre 18:00 e 19:59 de Brasília, no máximo um por dia; cada
-- categoria dá no máximo um 'near' (de 80% a 100%) e um 'over' (acima de 100%) por mês.

-- RN1: só despesa, maior que zero e até o teto das transações (0022).
alter table public.categories
  add column monthly_limit_cents bigint,
  add constraint categories_monthly_limit check (
    monthly_limit_cents is null
    or (type = 'expense' and monthly_limit_cents between 1 and 99999999999)
  );

comment on column public.categories.monthly_limit_cents is
  'Limite de gasto por mês, em centavos (spec 029). Nulo = sem limite. Vale até a pessoa mudar.';

alter table public.reminder_settings
  add column limit_enabled      boolean not null default true,
  add column limit_last_sent_on date;

comment on column public.reminder_settings.limit_enabled is
  'Avisos de limite por categoria, das 18h às 20h, no máximo um por dia (spec 029).';

-- Como na 0018, 0019, 0026 e 0027: a pessoa escreve o interruptor, nunca a data de envio.
grant insert (limit_enabled) on public.reminder_settings to authenticated;
grant update (limit_enabled) on public.reminder_settings to authenticated;

-- O que já saiu de cada categoria em cada mês. Só a função grava; a pessoa lê as próprias linhas, que
-- entram na exportação (LGPD art. 18, II; L68). Apagar a categoria, ou a conta, apaga as linhas.
create table public.category_limit_notices (
  category_id uuid not null,
  user_id     uuid not null,
  month       date not null check (extract(day from month) = 1),
  kind        text not null check (kind in ('near', 'over')),
  sent_on     date not null,
  primary key (category_id, user_id, month, kind),
  foreign key (category_id, user_id) references public.categories (id, user_id) on delete cascade
);

comment on table public.category_limit_notices is
  'Avisos de limite já enviados, um de cada tipo por categoria e mês (spec 029, RN6). Só a claim_due_limit_alerts escreve.';

alter table public.category_limit_notices enable row level security;
revoke all on public.category_limit_notices from public, anon, authenticated, service_role;
grant select on public.category_limit_notices to authenticated;

create policy category_limit_notices_select_own on public.category_limit_notices
  for select to authenticated using (user_id = (select auth.uid()));

create function public.claim_due_limit_alerts(p_now timestamptz, p_user_id uuid default null)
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
  -- Várias categorias no mesmo dia: uma notificação só, com o caso mais grave.
  worst as (
    select f.user_id, case when bool_or(f.kind = 'over') then 'over' else 'near' end as kind
    from fresh f
    group by f.user_id
  ),
  due as (
    select rs.user_id, w.kind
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
    returning rs.user_id
  ),
  -- Uma categoria excluída neste instante daria erro de FK, que o ON CONFLICT não cobre, e cancelaria o
  -- aviso de todas as pessoas deste ciclo. Com a linha presa antes, ela só sai do resultado.
  held as materialized (
    select f.category_id, f.user_id, f.kind
    from fresh f
    join due d on d.user_id = f.user_id
    join public.categories c on c.id = f.category_id and c.user_id = f.user_id
    for key share of c skip locked
  ),
  -- Os meses passados já não servem para nada: não se guarda histórico (LGPD art. 6º, III).
  cleaned as (
    delete from public.category_limit_notices n
    using due d, bounds b
    where n.user_id = d.user_id and n.month < b.month_start
  ),
  noted as (
    insert into public.category_limit_notices (category_id, user_id, month, kind, sent_on)
    select h.category_id, h.user_id, b.month_start, h.kind, b.today
    from held h
    cross join bounds b
    on conflict do nothing
    returning category_id
  )
  select d.user_id, b.today, d.kind
  from due d, bounds b
  where d.user_id in (select m.user_id from marked m);
$$;

revoke all on function public.claim_due_limit_alerts(timestamptz, uuid) from public, anon, authenticated, service_role;
grant execute on function public.claim_due_limit_alerts(timestamptz, uuid) to velos_jobs;
