-- Fatura que fecha N dias antes do vencimento (spec 026).
--
-- Alguns bancos (a Cresol, por exemplo) não fecham num dia fixo do mês: fecham um número fixo de
-- dias antes do vencimento. Com vencimento no dia 7 e 11 dias antes, o fechamento cai em 27/12,
-- mas em 26/11 e em 24/02.
--
--  1. accounts.closing_days_before_due: de 1 a 25 dias (RN5). Nula para os cartões de hoje.
--  2. RN1: com vencimento, exatamente UM modo de fechamento (o dia ou os dias antes); sem
--     vencimento, nenhum. Nenhum dos três existe fora do cartão.
--  3. A fatura continua NÃO guardada (ADR 0024): sai destes campos e das datas das transações.
--
-- A RLS e as permissões são por linha e por tabela: já cobrem a coluna nova. A exportação de dados
-- (to_jsonb da linha) a leva sozinha. A coluna entra nula, então nenhum dado existente viola as
-- checks refeitas.
--
-- DEPLOY: aplicar ANTES de subir a API nova, que lê a coluna (AccountStore).

alter table public.accounts add column closing_days_before_due smallint;

alter table public.accounts add constraint accounts_closing_days_before_due_range
  check (closing_days_before_due is null or closing_days_before_due between 1 and 25);

alter table public.accounts drop constraint accounts_card_days_together;
alter table public.accounts add constraint accounts_card_days_together
  check (case when due_day is null
              then closing_day is null and closing_days_before_due is null
              else (closing_day is null) <> (closing_days_before_due is null)
         end);

alter table public.accounts drop constraint accounts_card_fields_only_on_card;
alter table public.accounts add constraint accounts_card_fields_only_on_card
  check (type = 'credit_card'
         or (credit_limit_cents is null and closing_day is null and due_day is null
             and closing_days_before_due is null));

comment on column public.accounts.closing_days_before_due is
  'Spec 026: a fatura fecha N dias (1–25) antes do vencimento. Só em credit_card; com due_day e sem closing_day.';
comment on column public.accounts.due_day is
  'Spec 016: dia do vencimento da fatura (1–31). Só em credit_card, sempre com closing_day ou closing_days_before_due (spec 026).';
