# Tasks — Spec 016: Cartão de crédito, fatura e compras parceladas

> Passos **pequenos e verificáveis**, derivados do [plan.md](plan.md). Cada task cabe num commit.
> Marque `[x]` ao concluir e anote o hash do commit. Ao terminar uma task: parar, mostrar e esperar aprovação.

**Branch:** `devpedro` · **Spec:** aprovada em 2026-12-10 · **Plano:** aprovado em 2026-12-10

## Preparação
- [x] **T0** — Recriar o usuário dos testes de integração (o `Tests:UserId` aponta para um usuário apagado)
  - Pedro cria o usuário de teste no Supabase e atualiza o user-secret `Tests:UserId` (o id não passa pelo chat).
  - Verificação: `dotnet test api` volta a passar os testes de integração que estavam falhando com `validation_failed`.

## Banco
- [x] **T1** — Escrever `supabase/migrations/0015_fatura_e_parcelas.sql` (colunas do cartão, colunas da parcela, checks, índice único parcial)
  - Verificação: `npx supabase db push --dry-run` lista só a 0015.
- [x] **T2** — Pedro aplica (`npx supabase db push`); regenerar os tipos do banco, se o `web` os usa
  - Verificação: `npx supabase migration list` sincronizado; teste de integração prova as checks (parcela em receita recusada; dias de cartão em conta corrente recusados).

## Domínio
- [x] **T3** — `Installments` (divisão com sobra na 1ª; datas a partir da compra) + testes
  - Verificação: CA1 (650 em 2x), CA2 (100 em 3x = 33,34 + 33,33 + 33,33), CA3 (31/01 → 28/02 → 31/03); soma das parcelas = total para vários valores.
- [x] **T4** — `InvoiceCalendar` (fechamento no fim do mês, período, vencimento, fatura por mês) + regras do cartão em `AccountRules` + testes
  - Verificação: CA4 (compra no dia do fechamento e no dia seguinte), RN2 (dia 31 em fevereiro), RN4 (vencimento antes e depois do fechamento); cartão que fecha 27 e vence 7 → compra de 10/12 cai na fatura de janeiro/2027.

## Contas (cartão)
- [x] **T5** — API: limite, fechamento e vencimento em criar/editar/ler conta; a lista devolve usado e disponível
  - Verificação: testes de Application e de integração; dias sem o par ou em conta corrente são recusados com a mesma mensagem do Zod.
- [x] **T6** — Front: campos do cartão no formulário de conta; "Usado / Disponível" e "Ver fatura" na lista
  - Verificação: 375 px, dois temas; "Passou do limite" com texto e ícone, não só cor.

## Parcelas
- [x] **T7** — API: criar compra parcelada (`installmentCount`), só despesa em cartão; lista e detalhe com a parcela
  - Verificação: parcelar na conta corrente é recusado; receita parcelada é recusada; despesa à vista com data futura continua recusada (CA8).
- [x] **T8** — API: editar e excluir agem no grupo inteiro (na mesma transação do banco)
  - Verificação: 2x → 3x refaz o grupo; parcelada → à vista volta a uma linha; excluir uma parcela exclui todas (CA7).
- [x] **T9** — Front: campo de parcelas com prévia, "Parcela k/N" na lista, diálogo de exclusão do grupo, `MonthSwitcher` até 24 meses à frente
  - Verificação: lançar 650 em 2x e ver R$ 325 em dezembro e em janeiro (CA9); a prévia bate com o back (mesmo `split`).

## Fatura
- [x] **T10** — API: `GET /api/accounts/{id}/invoice?month=yyyy-MM` (itens, total, pagamentos, datas)
  - Verificação: soma só o período (CA4/CA6); cartão sem dias devolve o erro próprio (CA11); outro usuário recebe 404 (CA-seg).
- [x] **T11** — Front: tela `/contas/:id/fatura` com seletor de mês, resumo, lista, pagamentos e "Pagar fatura" (transferência pré-preenchida)
  - Verificação: estados skeleton, sem dias, vazia e erro; pagar abre a transferência com o valor e o cartão (CA10); limite e disponível conferem com o banco (CA5).

## Fechamento
- [x] **T12** — ADR 0024; VISAO e CLAUDE.md (parcelamento e fatura saem do "fora do MVP"; recorrência continua fora)
- [x] **T13** — `dotnet build api`, `dotnet test api`, `npm run typecheck`, `lint` e `build` do `web`
- [x] **T14** — Conferir CA1–CA11 no site com um cartão real (limite, fechamento, vencimento e uma compra convertida em 2x)
- [x] **T15** — ROADMAP, CHANGELOG e LICOES; commits Conventional Commits e PR para `main` (com autorização do Pedro)

## Registro

| Task | Commit | Observação |
|---|---|---|
| T0 | — (sem código) | Usuário teste-integracao criado no Supabase em 2026-12-10; Tests:UserId atualizado; `dotnet test api`: 458 testes passam, 34 de integração, 0 ignorados. |
| T1 | — (sem commit) | `0015_fatura_e_parcelas.sql` escrita; `db push --dry-run` lista só a 0015. |
| T2 | — (sem commit) | 0015 aplicada pelo Pedro. Teste de integração achou furo (NULL passa na check) → `0016_parcelas_sem_nulos.sql`, aplicada. `dotnet test api`: 461 passam (37 de integração), 0 falhas. Helper de SQL extraído para `DbRules.cs`. |
| T3–T5 | — | `Installments`, `InvoiceCalendar`, `AccountRules` do cartão; conta com limite, dias, usado e disponível. |
| T6 | — | `CardFields.tsx`, `CardAccountRow.tsx`; validação Zod com as mensagens da API. |
| T7–T8 | — | Criar, editar e excluir agem no grupo; `InstallmentStoreTests` contra o banco real. |
| T9 | — | `InstallmentsField.tsx` com prévia, `splitInstallments` com teste, "Parcela k/N", diálogo do grupo, `MonthSwitcher` até 24 meses. |
| T10 | — | `GetInvoiceHandler` + `InvoiceStore` (somas no SQL); 8 testes de Application, 2 de integração. |
| T11 | — | `InvoicePage.tsx` + `features/cards/*`; "Pagar fatura" pré-preenche a transferência. |
| T12 | — | ADR 0024; VISAO e CLAUDE.md atualizados. |
| T13 | — | `dotnet build api` 0 avisos; `dotnet test api` 541 passam (204 + 239 + 56 + 42), 0 falhas; `web`: typecheck, lint, build e 73 testes passam. |
| T14 | `c209aed` | Conferido no site: limite e dias salvos, disponível certo, compra convertida em 2x com as parcelas 1/2 e 2/2 nas faturas seguintes. |
| T15 | PR #47 (merge) | Deploy na VPS (`docker compose up -d --build`). |
