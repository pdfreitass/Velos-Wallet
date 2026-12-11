-- Importação de extrato (spec 015 · fase 1).
--
--  1. import_id: o identificador do movimento no arquivo do banco (FITID do OFX, ou um resumo do
--     CSV). Nulo nas transações lançadas à mão: nada muda para elas.
--  2. O mesmo movimento nunca entra duas vezes na mesma conta (RN4), nem com duas abas a importar
--     ao mesmo tempo: índice único parcial, e a API insere com "on conflict do nothing".
--
-- A RLS da tabela já cobre a coluna nova (as políticas são por linha e as permissões por tabela).

alter table public.transactions add column import_id text;

alter table public.transactions add constraint transactions_import_id_length
  check (import_id is null or length(import_id) between 1 and 300);

create unique index transactions_import_id_uq
  on public.transactions (account_id, import_id)
  where import_id is not null;

comment on column public.transactions.import_id is
  'Spec 015: id do movimento no extrato importado (FITID ou resumo do CSV); nulo quando lançada à mão.';
