# Tarefas — Spec 026, fatura que fecha N dias antes do vencimento

- [x] **T1** — Domínio: `IInvoiceCalendar`, `DaysBeforeDueCalendar`, `CardCalendar.Of`, `AccountRules`, com os testes antes. 16 testes (CA1 da Cresol, dia 31, bissexto, N = 25 dois meses à frente, `InvoiceFor` == `ForMonth` em dois anos); a mutação `while` → `if` é pega.
- [x] **T2** — Migration `0029` e testes de integração (checks, `AccountStore`, colunas exportadas).
- [x] **T3** — Aplicação e API: modelos, validador, handlers da fatura; testes. 9 testes; as mutações "filtro antigo na lista do Início" e "sem a regra dos dois modos" são pegas.
- [x] **T4** — Front: tipos, Zod, `ClosingModePicker`, `CardFields` (recebe o form), `card-payload.ts`; 14 testes. Conferência visual feita depois com o Edge (L75), em 375 e 320 px: os dois campos de dia ficaram alinhados.
- [x] **T5** — Checks e revisões. `qa`: nenhum crítico nem alto; corrigidos trocar de modo apagando o digitado (L73), a mensagem do front sem par na API ("Informe também o fechamento da fatura"), o parâmetro opcional em `AccountRules`, teste do `ClampedDay`. `security`: aprovado com 3 baixos, todos feitos (fábrica falha fechada, CA-seg na spec, SQL de volta no plano, L74). Fica: teste de componente (sem Testing Library).
- [x] **T6** — Docs: CHANGELOG, ROADMAP, LICOES L73 e L74.
- [ ] **T7** — Commit, PR #67, `db push` da `0029`, merge (`dce8046`) e deploy feitos em 2026-12-12, nesta ordem, cada um autorizado. Falta: CA1 a CA4 no navegador.
