# Plano — Spec 029, limite de gasto por categoria

> **COMO** implementar a [spec.md](spec.md). **Status:** Aprovado em 2026-12-23. Decisão técnica no [ADR 0032](../../adr/0032-limite-como-campo-da-categoria.md).

## Visão geral

O limite é **um campo da categoria**, e não uma tabela à parte. Há no máximo um por categoria e não há
histórico, então uma tabela só traria junções. No campo, a RLS, a exportação (`to_jsonb` da categoria) e a
exclusão em cascata já valem. Se um dia existir limite por mês, aí nasce a tabela. Sem biblioteca nova.

## Banco — migration `0030_limite_por_categoria.sql`

- `categories.monthly_limit_cents bigint` (nulo = sem limite), com `check`: maior que zero, até o teto das
  transações, e nulo quando `type <> 'expense'`.
- `category_limit_notices (category_id, user_id, month, kind)`, `kind` em `near` ou `over`, chave primária
  nas quatro colunas e FK composta para `categories (id, user_id)` com `on delete cascade`. RLS com
  `select` só das próprias linhas; só a função escreve (o desenho da `goal_notices`, 0027).
- `reminder_settings`: `limit_enabled boolean not null default true` e `limit_last_sent_on date`; `grant`
  de escrita só no interruptor.
- `claim_due_limit_alerts(p_now, p_user_id default null)`: `security definer`, `search_path = ''`, execução
  só para `velos_jobs`. Candidatos `materialized` antes de somar (0026, L78); soma o mês, decide a situação,
  grava os avisos de **todas** as categorias que mudaram e devolve uma linha por pessoa, com o caso mais grave.
- Só acrescenta: a versão atual do app continua a funcionar com a migration aplicada. Ordem: migration, depois deploy.

## API

- Domínio `Categories/LimitRules.cs`: 80%, a situação e o teto. A conta é em inteiros
  (`gasto * 100 >= limite * 80`), sem arredondar. O SQL da função repete a regra, e um teste compara os dois
  nas bordas (79,99%, 80%, 100% e um centavo a mais).
- `GET /api/limits`: as categorias de despesa com limite, gasto, resto e situação, ordenadas (RN4), e a
  sugestão. O gasto vem da view `category_spending`, a mesma do Início. A sugestão reaproveita o `ISimulationStore`.
- `PUT /api/categories/{id}/limit` e `DELETE /api/categories/{id}/limit`. Rotas próprias: se o limite fosse
  no `PUT` da categoria, um app antigo ainda aberto, que não conhece o campo, o apagaria (CA9).
- Nenhuma das três rotas aceita chave de acesso.
- Aviso novo `Limit` em `ReminderKind`, `ReminderRules` (18h às 20h), `ReminderMessages` e `DailyReminderJob`.
- `MyAccountStore`: a exportação ganha os avisos de limite enviados.

## Front

- `features/limits/`: tipos, `api.ts`, `limit-text.ts` (com teste), `LimitBar`, `LimitList`, `LimitDialog`,
  `LimitsHomeBlock`; página `LimitsPage` e rota `/limites`.
- Entradas: o bloco no Início e um link na tela Categorias. O menu principal não muda.
- `["limits"]` entra em `invalidateMoney`, para um lançamento novo atualizar o resto.
- `public/sw.js`: o aviso de limite com etiqueta (`tag`) própria.
- Interruptor novo na página Notificações; política de privacidade, versão 7 (os limites) na parte (a) e 8 (os avisos) na (b): o texto só diz o que já acontece.

## Testes

- **Domínio:** as situações e as bordas; os textos sem valor nem categoria (o teste que varre `AllTemplates`).
- **Integração** (Postgres local): o gasto igual ao do Início; RLS entre duas pessoas; os `check`; a função
  (janela, um por dia, um por mês e tipo, "passou" sem "perto", duas categorias, interruptor, virada do mês);
  duas execuções ao mesmo tempo não enviam duas vezes.
- **API:** login, CSRF, 403 com chave de acesso, 404 em categoria de outra pessoa.
- **Front:** os textos; e2e de layout em 320 e 375 px, nos dois temas.

## Riscos

- **Aviso que cansa:** no máximo um por dia e dois por categoria no mês, com interruptor.
- **Despesa fixa** com limite igual ao valor (aluguel) dá "perto" todo mês. A tela sugere limites para o que varia; não há regra especial.
- **Custo da função:** roda a cada minuto na janela. Só soma para quem tem aparelho, limite, interruptor ligado e nenhum aviso hoje.

## Entrega em duas partes

1. **(a) Limites na tela:** migration inteira, API, tela Limites, bloco no Início e política de privacidade.
2. **(b) Avisos:** o tipo novo no agendador e o interruptor, com a parte (a) já no ar.

A migration dos limites é uma só e entra na parte (a). A parte (b) traz a `0031`, que corrige nos avisos de
metas o risco que a revisão da parte (a) encontrou (L81), e a `0032`, que faz o aviso de limite prender a
categoria antes de marcar a pessoa (L84). `db push`, commit, PR e deploy só com autorização do Pedro.
