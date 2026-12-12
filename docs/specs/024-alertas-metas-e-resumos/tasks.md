# Tarefas — Spec 024

> Passos pequenos e verificáveis, derivados do [plan.md](plan.md). Marque `[x]` ao concluir.

## Parte (a) — alerta de gasto acima do normal

- [x] **T1** — `0026_alerta_de_gasto.sql` (colunas, `claim_due_spending_alerts`, grants) + testes de SQL (`SpendingAlertSqlTests`, 6 casos; a lista de colunas exportadas em `SecurityHardeningTests` ganhou as duas novas)
- [x] **T2** — Domínio: `ReminderKind.Spending` e os textos sem valor + testes
- [x] **T3** — Aplicação e Infra: o claim no `ReminderJobStore`, o `Spending` antes do `Month` no job, `SpendingEnabled` nas preferências + testes
- [x] **T4** — Front: o interruptor "Alerta de gastos" na página Notificações
- [x] **T5** — Checks completos, revisões `qa` e `security`, docs (CHANGELOG, ROADMAP, IDEIAS). API: 892 testes com o banco local; front: 107. Revisões sem crítico, alto nem médio; correções aplicadas (L66, L67, política v3). Fica para depois o push de tamanho fixo (risco baixo, mexe em todos os avisos).
- [ ] **T6** — Commit e PR; `db push` da 0026 com autorização do Pedro; deploy; CA1 e CA5 em produção. Feitos em 2026-12-11: commits c79f73a e 74baf3b, PR #61 (10 checks verdes) e o `db push` da 0026 (conferido só lendo: colunas, função só para `velos_jobs`, grant só em `spending_enabled`). O Pedro aceitou o risco do horário (ADR 0025). Merge (b8431c9) e deploy feitos em 2026-12-11; o interruptor conferido no iPhone (CA5). O CA1 só se prova quando o mês passar da média.

## Parte (b) — metas

> Plano na seção "Parte (b)" do [plan.md](plan.md), aprovado (2026-12-11).

- [x] **T7** — `0027_aviso_de_metas.sql` (colunas, `goal_notices`, `claim_due_goal_alerts`, grants) + `GoalAlertSqlTests`
- [x] **T8** — Domínio: `GoalNotice`, `ReminderKind.Goal`, `IsLunchWindow`, os textos e o título "Metas" + testes (sem valor nem nome de meta)
- [x] **T9** — Aplicação e Infra: o claim com o tipo do aviso, o `Goal` no job, `GoalEnabled` nas preferências + testes
- [x] **T10** — Front: o interruptor "Avisos de metas" + teste e mock do e2e
- [x] **T11** — Checks completos com o banco local, revisões `qa` e `security`, docs. API: 933 testes com o banco local; front: 108. Revisões sem crítico nem alto; corrigidos o custo do "parada" (L69), a `goal_notices` na exportação e na política v4 (L68), textos e testes de desempate e de duas pessoas
- [ ] **T12** — Commit e PR (com autorização); `db push` da 0027 (com autorização); merge e deploy; CA2 e CA5 no iPhone. Feitos em 2026-12-11: commit 35636ff, PR #64 (10 checks verdes), `db push` da 0027 (conferido só lendo), merge (f8c6e67) e deploy. Falta o CA2 (o primeiro aviso, de meta parada, deve sair em 2026-12-12 às 12:00) e o CA5 no iPhone.

## Parte (c) — resumos

> Plano na seção "Parte (c)" do [plan.md](plan.md), aprovado em 2026-12-11 ("Aprovo").

- [x] **T13** — `0028_resumos.sql` (colunas, `claim_due_week_summaries`, `claim_due_month_summaries`, grants) + `SummarySqlTests` (7 testes)
- [x] **T14** — Domínio: `ReminderKind.WeekSummary` e `MonthSummary`, a janela da manhã, os textos e os títulos + testes (sem valor)
- [x] **T15** — Aplicação e Infra: os dois claims, os dois avisos no job, `WeekSummaryEnabled` e `MonthSummaryEnabled` nas preferências + testes
- [x] **T16** — API do resumo da semana (`GET /api/dashboard/week`) e a comparação do mês no `GET /api/dashboard` + testes (store com o banco local, a parcela na semana da data dela, handler, 400 e 403 na API)
- [x] **T17** — Front: a tela "Resumo da semana", a linha da comparação no Início, o link e os dois interruptores + testes e mocks do e2e; a política de privacidade passa à versão 5. Sem teste de componente da tela (o projeto não tem Testing Library); o e2e de layout não rodou (falta o Chromium do Playwright nesta máquina)
- [x] **T18** — Checks completos com o banco local, revisões `qa` e `security`, docs. API: 982 testes com o banco local; front: 116, typecheck, lint e build. Revisões sem crítico, alto nem médio; corrigidos: a semana atual soma só até hoje, o teste do insert nas datas de envio, a política v5 e o teste da parcela e do 400
- [ ] **T19** — Commit e PR; `db push` da 0028; merge e deploy; CA3, CA4 e CA5 no iPhone (cada passo com autorização). Feitos em 2026-12-11: commit 12512fa, PR #65 (10 checks verdes), `db push` da 0028 (conferido só lendo), merge (441eef2) e deploy. Falta: CA3 (o primeiro resumo da semana sai na segunda, 2026-12-14, entre 8:00 e 10:00), CA4 (dia 1º/01/2027) e CA5 no iPhone
