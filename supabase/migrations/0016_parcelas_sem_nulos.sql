-- Corrige a check de parcelas da 0015 (spec 016).
--
-- Na 0015, "installment_number between 1 and installment_count" com um dos dois nulo dá NULL, e
-- uma check só recusa quando a condição é FALSE. Assim passava uma linha com grupo mas sem número
-- (ou sem total). O teste de integração CardInstallmentRulesTests apanhou o furo.
-- Nenhuma parcela existe ainda (a API não grava parcelas antes da spec 016 estar pronta), então
-- trocar a check não esbarra em dado nenhum.

alter table public.transactions drop constraint transactions_installment_shape;

alter table public.transactions add constraint transactions_installment_shape check (
  (installment_group_id is null and installment_number is null and installment_count is null)
  or (installment_group_id is not null
      and installment_number is not null
      and installment_count is not null
      and type = 'expense'
      and installment_count between 2 and 24
      and installment_number between 1 and installment_count)
);
