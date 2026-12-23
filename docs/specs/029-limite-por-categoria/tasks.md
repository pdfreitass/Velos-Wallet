# Tasks — Spec 029: Limite de gasto por categoria

> Derivadas do [plan.md](plan.md). **Branch:** `devpedro`

## Parte (a): limites na tela
- [x] **T0** — Spec e três decisões aprovadas (2026-12-23)
- [x] **T1** — Migration `0030_limite_por_categoria.sql`, com testes no Postgres local
- [x] **T2** — `LimitRules`, `GET /api/limits`, `PUT` e `DELETE /api/categories/{id}/limit`, exportação
- [x] **T3** — Tela Limites, diálogo, bloco no Início, link em Categorias, token `--warning`
- [x] **T4** — Política de privacidade, versão 7
- [ ] **T5** — Commit e PR, `db push` da `0030`, merge e deploy, nesta ordem e cada um com autorização
- [ ] **T6** — O Pedro confere CA1 a CA5, CA8 e CA9 no navegador

## Parte (b): avisos, com a (a) no ar
- [ ] **T7** — `ReminderKind.Limit` no agendador (a função do banco já existe e está testada)
- [ ] **T8** — Interruptor "Limites de gasto" na página Notificações
- [ ] **T9** — Política de privacidade, versão 8
- [ ] **T10** — Conferir CA6 e CA7 no iPhone
