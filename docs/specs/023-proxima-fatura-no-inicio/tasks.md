# Tarefas — Spec 023, próxima fatura no Início

- [x] **T1** — Domínio: `NextInvoiceRules` e os testes (RN2 a RN4).
- [x] **T2** — Aplicação: `ListNextInvoicesHandler`, registro no DI e os testes (RN1, RN5).
- [x] **T3** — API: `GET /api/dashboard/invoices` e o teste de 403 com a chave de acesso.
- [x] **T4** — Front: `useNextInvoices`, os textos (`next-invoice.ts`, com teste) e o `InvoicesHomeBlock` no Início.
- [x] **T5** — Checks: `scripts/test-db.ps1 -All` (875: Domain 286, Application 341, Integration 121, Api 127), `dotnet build` sem avisos, e `typecheck`, `lint`, `vitest` (106) e `build` do `web`.
- [x] **T5b** — Revisões `qa` e `security`: nenhum crítico nem alto. Corrigidos: soma em lote (médio, L65), testes das bordas do calendário, lista fixa das ações da chave, dublê que confere o `userId`, texto do vencimento que pode quebrar em 375 px.
- [x] **T6** — Docs: CHANGELOG, ROADMAP e a I8 no IDEIAS.
- [ ] **T7** — Depois do deploy: CA1 a CA6 e CA-a11y no navegador, com o Pedro logado. Deploy feito em 2026-12-11 (PR #60, merge 37f39e4): container saudável, `ready` 200, `GET /api/dashboard/invoices` responde 401 sem sessão.
