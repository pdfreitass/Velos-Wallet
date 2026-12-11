-- Limites e regras que só a API garantia passam a valer também no banco (spec 021).
--
-- Achados: VW-07 (sem teto de valores, datas e textos), VW-13 (lista de serviços de push só na
-- API), VW-15 (regras de negócio só na Application), VW-09 (lembrete apagado e recriado zera o
-- "já enviado hoje"), VW-33 (troca do dono de um aparelho de push) e P-12 (FKs compostas sem
-- índice).
--
-- Por quê: a API valida tudo, mas qualquer caminho que chegue ao banco como authenticated sem
-- passar por ela (o Data API, enquanto existir, ou um erro futuro de código) gravava valores que a
-- API nunca aceitaria. Os números são os mesmos da API (Velos.Domain):
--   AccountRules.MaxBalanceCents = TransactionRules.MaxAmountCents = 99.999.999.999 centavos
--   TransactionRules.MinDate = 2000-01-01; AuthRules: nome até 80 caracteres.
-- Conferido antes em produção (só máximos agregados): nenhuma linha atual viola as checks novas.
--
-- Erros das checks e dos triggers usam o SQLSTATE 23514 (check_violation), que o StoreGuard da API
-- já traduz em "Revise os campos destacados", sem repassar a mensagem do Postgres.

-- 1. Tetos de valor, faixas de data e tamanho de texto ----------------------------------------

alter table public.accounts add constraint accounts_initial_balance_range
  check (initial_balance_cents between -99999999999 and 99999999999);

alter table public.transactions add constraint transactions_amount_max
  check (amount_cents <= 99999999999);
-- Teto fixo e folgado (as parcelas vão até 24 meses à frente). Check com current_date não é
-- imutável e quebraria um restore futuro.
alter table public.transactions add constraint transactions_date_range
  check (date between date '2000-01-01' and date '2100-12-31');

alter table public.goals add constraint goals_target_max
  check (target_cents <= 99999999999);
alter table public.goals add constraint goals_deadline_range
  check (deadline is null or deadline between date '2000-01-01' and date '2100-12-31');

alter table public.goal_contributions add constraint goal_contributions_amount_max
  check (amount_cents <= 99999999999);
alter table public.goal_contributions add constraint goal_contributions_date_range
  check (date between date '2000-01-01' and date '2100-12-31');

-- Os ícones do catálogo (CategoryCatalog.Icons) são nomes do lucide: minúsculas, dígitos e hífen.
alter table public.categories add constraint categories_icon_format
  check (icon ~ '^[a-z0-9-]{1,40}$');

alter table public.profiles add constraint profiles_name_length
  check (length(name) <= 80);

-- Nome vindo do Google (full_name) pode ser longo: corta em 80 em vez de recusar o cadastro.
create or replace function public.handle_new_user()
returns trigger
language plpgsql
security definer
set search_path = ''
as $$
begin
  insert into public.profiles (id, name)
  values (
    new.id,
    trim(left(coalesce(
      nullif(trim(new.raw_user_meta_data ->> 'full_name'), ''),
      nullif(trim(new.raw_user_meta_data ->> 'name'), ''),
      nullif(split_part(coalesce(new.email, ''), '@', 1), ''),
      'Você'
    ), 80))
  );

  insert into public.categories (user_id, name, type, color, icon) values
    (new.id, 'Alimentação', 'expense', '#E8833A', 'utensils-crossed'),
    (new.id, 'Moradia',     'expense', '#4F8DF7', 'house'),
    (new.id, 'Transporte',  'expense', '#7C5CF5', 'car'),
    (new.id, 'Saúde',       'expense', '#E05260', 'heart-pulse'),
    (new.id, 'Lazer',       'expense', '#D94FA8', 'gamepad-2'),
    (new.id, 'Educação',    'expense', '#2F9BB8', 'graduation-cap'),
    (new.id, 'Outros',      'expense', '#6B8075', 'circle-dashed'),
    (new.id, 'Salário',     'income',  '#1C7F54', 'wallet'),
    (new.id, 'Freelance',   'income',  '#2ED38C', 'briefcase'),
    (new.id, 'Outros',      'income',  '#4FA37A', 'circle-dashed');

  return new;
end;
$$;

revoke execute on function public.handle_new_user() from public, anon, authenticated;

-- 2. Serviços de push aceitos (os mesmos de PushEndpoints.cs) ---------------------------------

-- O agendador faz um POST para o endereço gravado: fora desta lista seria SSRF. A API já recusa
-- (ao gravar e ao enviar); agora o banco também. Em produção só há endereços de web.push.apple.com.
alter table public.push_subscriptions add constraint push_subscriptions_endpoint_host
  check (endpoint ~ '^https://(fcm\.googleapis\.com|updates\.push\.services\.mozilla\.com|([a-z0-9-]+\.)+push\.apple\.com|([a-z0-9-]+\.)+notify\.windows\.com)/');

-- 3. Regras de negócio --------------------------------------------------------------------------

-- O tipo da conta não muda depois de criada: a API nunca troca (o update não tem a coluna), e
-- trocar quebraria o histórico (cartão vira corrente com parcelas e fatura).
create or replace function public.accounts_keep_type()
returns trigger
language plpgsql
set search_path = ''
as $$
begin
  if new.type is distinct from old.type then
    raise exception 'o tipo da conta não muda depois de criada' using errcode = '23514';
  end if;
  return new;
end;
$$;

create trigger accounts_keep_type before update of type on public.accounts
  for each row execute function public.accounts_keep_type();

-- Parcela só em conta de cartão (spec 016, RN5). Uma check não lê outra tabela, por isso trigger.
-- Roda como quem grava (sem security definer): a conta tem de ser visível para ele, e a FK
-- composta já garante que é dele.
create or replace function public.transactions_installment_on_card()
returns trigger
language plpgsql
set search_path = ''
as $$
begin
  if new.installment_group_id is not null and not exists (
    select 1 from public.accounts a
    where a.id = new.account_id and a.user_id = new.user_id and a.type = 'credit_card'
  ) then
    raise exception 'parcela só em conta de cartão' using errcode = '23514';
  end if;
  return new;
end;
$$;

create trigger transactions_installment_on_card
  before insert or update of installment_group_id, account_id on public.transactions
  for each row execute function public.transactions_installment_on_card();

revoke execute on function public.accounts_keep_type() from public, anon, authenticated;
revoke execute on function public.transactions_installment_on_card() from public, anon, authenticated;

-- 4. Lembretes: só ligar e desligar, nunca apagar ----------------------------------------------

-- Apagar e recriar a linha zerava last_sent_on e permitia receber o mesmo aviso de novo no dia.
-- A API desliga por update (enabled = false). A linha só some com a conta (cascade de auth.users).
drop policy "reminder_settings_delete_own" on public.reminder_settings;
revoke delete on public.reminder_settings from anon, authenticated;

-- 5. Aparelho de push: trocar de dono só com as mesmas chaves ----------------------------------

-- Antes, quem soubesse o endereço de push de outra pessoa podia "adotar" o aparelho dela. Agora a
-- troca de dono só acontece quando as chaves também são as mesmas, ou seja, é o MESMO navegador
-- (alguém saiu de uma conta e entrou noutra). Fora isso, nada muda (sem erro, sem pista).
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

  insert into public.push_subscriptions (user_id, endpoint, p256dh, auth)
  values (v_user, p_endpoint, p_p256dh, p_auth)
  on conflict (endpoint) do update
    set user_id = excluded.user_id, p256dh = excluded.p256dh, auth = excluded.auth
    where push_subscriptions.user_id = excluded.user_id
       or (push_subscriptions.p256dh = excluded.p256dh and push_subscriptions.auth = excluded.auth);

  -- Teto da 0018: o aparelho que acabou de entrar e os 9 mais recentes.
  delete from public.push_subscriptions
  where user_id = v_user
    and endpoint <> p_endpoint
    and id not in (
      select id from public.push_subscriptions
      where user_id = v_user and endpoint <> p_endpoint
      order by updated_at desc, id
      limit 9);
end;
$$;

revoke all on function public.save_push_subscription(text, text, text) from public, anon, authenticated;
grant execute on function public.save_push_subscription(text, text, text) to authenticated;

-- 6. Índices das FKs compostas -----------------------------------------------------------------

-- Cada FK composta ganha um índice com as mesmas colunas; os índices de uma coluna que eles
-- substituem saem (a primeira coluna do composto cobre as mesmas buscas).
create index transactions_account_user_idx      on public.transactions (account_id, user_id);
create index transactions_transfer_acc_user_idx on public.transactions (transfer_account_id, user_id);
create index transactions_category_user_idx     on public.transactions (category_id, user_id);
create index transactions_category_type_idx     on public.transactions (category_id, type);
create index goal_contributions_goal_user_idx   on public.goal_contributions (goal_id, user_id);

drop index public.transactions_account_idx;
drop index public.transactions_transfer_acc_idx;
drop index public.transactions_category_idx;
drop index public.goal_contributions_goal_idx;

-- Nome com tamanho bruto (revisão de segurança da spec 021): as checks da 0009 e da 0013 medem
-- length(trim(name)) e aceitavam 'Conta' seguido de um milhão de espaços. Conferido em produção
-- antes (só máximos agregados): nenhuma linha passa destes limites.
alter table public.accounts   add constraint accounts_name_raw_length   check (length(name) <= 40);
alter table public.categories add constraint categories_name_raw_length check (length(name) <= 30);
alter table public.goals      add constraint goals_name_raw_length      check (length(name) <= 60);
