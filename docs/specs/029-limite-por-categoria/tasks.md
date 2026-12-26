# Tasks — Spec 029: Limite de gasto por categoria

> Derivadas do [plan.md](plan.md). **Branch:** `devpedro`

## Parte (a): limites na tela
- [x] **T0** — Spec e três decisões aprovadas (2026-12-23)
- [x] **T1** — Migration `0030_limite_por_categoria.sql`, com testes no Postgres local
- [x] **T2** — `LimitRules`, `GET /api/limits`, `PUT` e `DELETE /api/categories/{id}/limit`, exportação
- [x] **T3** — Tela Limites, diálogo, bloco no Início, link em Categorias, token `--warning`
- [x] **T4** — Política de privacidade, versão 7
- [x] **T5** — (`208d12e`, PR #78) Commit e PR, `db push` da `0030`, merge e deploy, nesta ordem e cada um com autorização
- [ ] **T6** — O Pedro confere CA1 a CA5, CA8 e CA9 no navegador

## Parte (b): avisos, com a (a) no ar
- [x] **T7** — `ReminderKind.Limit` no agendador (a função do banco já existe e está testada)
- [x] **T8** — Interruptor "Limites de gasto" na página Notificações; lugar próprio para o aviso no `sw.js`
- [x] **T9** — Política de privacidade, versão 8
- [x] **T10** — Migration `0031`: a meta excluída no minuto do aviso (L81)
- [x] **T10b** — Migration `0032`: o aviso de limite prende a categoria antes de marcar a pessoa (L84)
- [ ] **T11** — Commit e PR, `db push` da `0031` e da `0032`, merge e deploy, nesta ordem e cada um com autorização
- [ ] **T12** — Conferir CA6 e CA7 no iPhone
