-- Spec 030 (a): contas fixas (ADR 0033).
--
-- fixed_items guarda o que se repete todo mês; fixed_item_months, o que aconteceu com ele em cada mês:
-- foi ligado a um lançamento ou foi pulado. Sem linha = ainda falta. A conta fixa nunca entra em saldo
-- nem em total: só o lançamento conta (RN1).
-- Esta migration só acrescenta: a versão anterior do app continua a funcionar com ela aplicada.

-- A chave nova prende transactions por um instante. Se algo demorado estiver na frente (o backup, por exemplo),
-- desiste em 5 s em vez de deixar o app inteiro à espera; é só aplicar de novo.
set lock_timeout = '5s';

-- A ligação guarda a dona junto (FK composta, como nas outras tabelas): um lançamento de outra pessoa não
-- pode ser ligado, mesmo que a RLS fosse contornada. A 0001 só criou esta chave em accounts, categories e goals.
alter table public.transactions add constraint transactions_id_user_id_key unique (id, user_id);

create table public.fixed_items (
  id           uuid primary key default gen_random_uuid(),
  user_id      uuid        not null references auth.users (id) on delete cascade,
  type         public.transaction_type not null check (type <> 'transfer'),
  name         text        not null check (length(btrim(name)) > 0 and length(name) <= 100),
  amount_cents bigint      not null check (amount_cents between 1 and 99999999999),
  due_day      smallint    not null check (due_day between 1 and 31),
  account_id   uuid        not null,
  category_id  uuid,
  -- O primeiro mês em que ela vale (RN3), sempre no dia 1.
  starts_on    date        not null
    check (extract(day from starts_on) = 1 and starts_on between date '2000-01-01' and date '2100-12-31'),
  paused_at    timestamptz,
  created_at   timestamptz not null default now(),
  updated_at   timestamptz not null default now(),
  unique (id, user_id),
  -- RN10: excluir a conta exclui as contas fixas dela; excluir a categoria só a desliga.
  foreign key (account_id, user_id) references public.accounts (id, user_id) on delete cascade,
  foreign key (category_id, user_id) references public.categories (id, user_id) on delete set null (category_id),
  foreign key (category_id, type) references public.categories (id, type) on delete set null (category_id)
);

comment on table public.fixed_items is
  'Contas fixas: o que a pessoa paga ou recebe todo mês (spec 030). Não é lançamento e não entra em soma nenhuma.';

create index fixed_items_user_idx          on public.fixed_items (user_id);
create index fixed_items_account_user_idx  on public.fixed_items (account_id, user_id);
create index fixed_items_category_user_idx on public.fixed_items (category_id, user_id);
create index fixed_items_category_type_idx on public.fixed_items (category_id, type);

create table public.fixed_item_months (
  item_id        uuid        not null,
  user_id        uuid        not null references auth.users (id) on delete cascade,
  month          date        not null
    check (extract(day from month) = 1 and month between date '2000-01-01' and date '2100-12-31'),
  -- Nulo = pulado neste mês.
  transaction_id uuid,
  created_at     timestamptz not null default now(),
  -- RN7: no máximo um lançamento por mês, e um lançamento só serve a uma conta fixa.
  -- Com o user_id: sem ele, o erro ao inserir revelaria se outra pessoa já marcou o mês.
  primary key (item_id, user_id, month),
  unique (transaction_id, user_id),
  foreign key (item_id, user_id) references public.fixed_items (id, user_id) on delete cascade,
  -- Excluir o lançamento devolve a conta fixa para "falta".
  foreign key (transaction_id, user_id) references public.transactions (id, user_id) on delete cascade
);

comment on table public.fixed_item_months is
  'O que aconteceu com a conta fixa em cada mês (spec 030): o lançamento ligado, ou pulada quando transaction_id é nulo.';

-- As FKs já têm índice: a chave primária (item_id, user_id) e o unique (transaction_id). Este é o da cota.
create index fixed_item_months_user_created_idx on public.fixed_item_months (user_id, created_at);

create trigger fixed_items_updated_at before update on public.fixed_items
  for each row execute function public.set_updated_at();

-- RN12 e o teto de gravações por dia, como na 0023.
create trigger fixed_items_quota before insert on public.fixed_items
  for each row execute function public.enforce_user_quota('100', '');
create trigger fixed_item_months_quota before insert on public.fixed_item_months
  for each row execute function public.enforce_user_quota('1000', '24 hours');

-- Uma despesa editada para receita deixa de ser o pagamento da conta fixa: a ligação sai.
create function public.fixed_item_months_unlink_on_type_change()
returns trigger
language plpgsql
set search_path = ''
as $$
begin
  delete from public.fixed_item_months where transaction_id = new.id and user_id = new.user_id;
  return null;
end;
$$;

revoke execute on function public.fixed_item_months_unlink_on_type_change() from public, anon, authenticated;

create trigger transactions_unlink_fixed_item after update of type on public.transactions
  for each row when (old.type is distinct from new.type)
  execute function public.fixed_item_months_unlink_on_type_change();

alter table public.fixed_items enable row level security;
alter table public.fixed_item_months enable row level security;
revoke all on public.fixed_items, public.fixed_item_months from public, anon, authenticated, service_role;
grant select, insert, update, delete on public.fixed_items to authenticated;
-- Sem UPDATE: a API só insere e apaga, e quem alterasse o created_at voltaria a cota de 24 horas a zero.
grant select, insert, delete on public.fixed_item_months to authenticated;

create policy fixed_items_select_own on public.fixed_items
  for select to authenticated using (user_id = (select auth.uid()));
create policy fixed_items_insert_own on public.fixed_items
  for insert to authenticated with check (user_id = (select auth.uid()));
create policy fixed_items_update_own on public.fixed_items
  for update to authenticated
  using (user_id = (select auth.uid())) with check (user_id = (select auth.uid()));
create policy fixed_items_delete_own on public.fixed_items
  for delete to authenticated using (user_id = (select auth.uid()));

create policy fixed_item_months_select_own on public.fixed_item_months
  for select to authenticated using (user_id = (select auth.uid()));
create policy fixed_item_months_insert_own on public.fixed_item_months
  for insert to authenticated with check (user_id = (select auth.uid()));
create policy fixed_item_months_delete_own on public.fixed_item_months
  for delete to authenticated using (user_id = (select auth.uid()));

reset lock_timeout;
