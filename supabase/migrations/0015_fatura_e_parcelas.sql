-- Cartão de crédito, fatura e compras parceladas (spec 016).
--
--  1. accounts: limite, dia de fechamento e dia de vencimento do cartão (RN1). Tudo opcional: um
--     cartão sem eles funciona como hoje (RN13). Os dois dias andam juntos, e nenhum dos três
--     campos existe fora do cartão.
--  2. transactions: a parcela k de N de uma compra (RN5). As N linhas partilham o
--     installment_group_id. Só despesa, de 2 a 24 parcelas. "Só em conta de cartão" precisa de
--     olhar a conta e fica na Application (uma check não lê outra tabela).
--  3. A fatura NÃO é guardada: sai dos dias do cartão e das datas das transações (ADR 0024).
--
-- Nenhuma view muda: account_balances, monthly_summary e category_spending somam por data, e cada
-- parcela já tem a data do seu mês (RN6, RN9, RN12).
-- A RLS das duas tabelas já cobre as colunas novas (políticas por linha, permissões por tabela).
-- As colunas entram nulas, então nenhum dado existente viola as checks novas.

-- 1. Cartão -------------------------------------------------------------------------------------

alter table public.accounts
  add column credit_limit_cents bigint,
  add column closing_day smallint,
  add column due_day smallint;

-- Mesmo teto do saldo (AccountRules.MaxBalanceCents = R$ 999.999.999,99).
alter table public.accounts add constraint accounts_credit_limit_range
  check (credit_limit_cents is null or credit_limit_cents between 1 and 99999999999);

-- Dias 29 a 31 valem: em meses mais curtos o fechamento cai no último dia (RN2, na Application).
alter table public.accounts add constraint accounts_card_days_range
  check ((closing_day is null or closing_day between 1 and 31)
     and (due_day is null or due_day between 1 and 31));

alter table public.accounts add constraint accounts_card_days_together
  check ((closing_day is null) = (due_day is null));

alter table public.accounts add constraint accounts_card_fields_only_on_card
  check (type = 'credit_card'
         or (credit_limit_cents is null and closing_day is null and due_day is null));

comment on column public.accounts.credit_limit_cents is
  'Spec 016: limite do cartão em centavos; nulo = não informado. Só em credit_card.';
comment on column public.accounts.closing_day is
  'Spec 016: dia do fechamento da fatura (1–31; no mês curto, o último dia). Só em credit_card.';
comment on column public.accounts.due_day is
  'Spec 016: dia do vencimento da fatura (1–31). Só em credit_card, sempre junto do closing_day.';

-- 2. Parcelas -----------------------------------------------------------------------------------

alter table public.transactions
  add column installment_group_id uuid,
  add column installment_number smallint,
  add column installment_count smallint;

alter table public.transactions add constraint transactions_installment_shape check (
  (installment_group_id is null and installment_number is null and installment_count is null)
  or (installment_group_id is not null
      and type = 'expense'
      and installment_count between 2 and 24
      and installment_number between 1 and installment_count)
);

-- Uma parcela de cada número por compra. Também serve à busca do grupo inteiro (editar e
-- excluir agem na compra toda, RN8), que filtra por user_id e installment_group_id.
create unique index transactions_installment_uq
  on public.transactions (user_id, installment_group_id, installment_number)
  where installment_group_id is not null;

comment on column public.transactions.installment_group_id is
  'Spec 016: compra parcelada a que a linha pertence; as N parcelas partilham o id. Nulo = à vista.';
comment on column public.transactions.installment_number is
  'Spec 016: número da parcela (1..installment_count).';
comment on column public.transactions.installment_count is
  'Spec 016: total de parcelas da compra (2–24).';
